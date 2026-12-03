using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Ordella_deliverable2.Data;
using Ordella_deliverable2.Hubs;
using Ordella_deliverable2.Repositories;
using Ordella_deliverable2.Repositories.Interfaces;
using Ordella_deliverable2.Services;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllersWithViews();
builder.Services.AddRazorPages();

// ---------- Data access ----------
// Azure SQL: retry transient faults (connection drops, throttling).
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql.EnableRetryOnFailure(maxRetryCount: 5, maxRetryDelay: TimeSpan.FromSeconds(10), errorNumbersToAdd: null)));

// Deliverable 3: Dapper repositories
builder.Services.AddSingleton<DapperConnectionFactory>();
builder.Services.AddScoped<IShopRepository, DapperShopRepository>();
builder.Services.AddScoped<IProductRepository, DapperProductRepository>();
builder.Services.AddScoped<IOrderRepository, DapperOrderRepository>();

// Deliverable 4: generic repository (open generic registration — works for any entity)
builder.Services.AddScoped(typeof(IRepository<>), typeof(Repository<>));

// ---------- Identity (sellers only — customers shop as guests) ----------
builder.Services.AddIdentity<IdentityUser, IdentityRole>(options =>
    {
        options.SignIn.RequireConfirmedAccount = false;
        options.User.RequireUniqueEmail = true;
        options.Password.RequiredLength = 8;
        options.Password.RequireDigit = true;
        options.Password.RequireUppercase = true;
        options.Password.RequireNonAlphanumeric = false;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// Basic brute-force protection for sign-in / registration.
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("auth", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) }));
});

// ---------- In-memory cache ----------
builder.Services.AddMemoryCache();
builder.Services.AddScoped<IShopCacheService, ShopCacheService>();

// ---------- Sessions (customer carts only — never order storage) ----------
builder.Services.AddDistributedMemoryCache();
builder.Services.AddSession(options =>
{
    options.Cookie.Name = ".Ordella.Session";
    options.IdleTimeout = TimeSpan.FromMinutes(30);
    options.Cookie.HttpOnly = true;
    options.Cookie.IsEssential = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Cookie.SameSite = SameSiteMode.Lax;
});
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<ICartService, SessionCartService>();

// ---------- Guest orders, uploads, time zone ----------
builder.Services.AddScoped<IGuestOrderAccessService, GuestOrderAccessService>();
builder.Services.AddSingleton<IUploadPaths, UploadPaths>();
builder.Services.AddScoped<IImageStorageService, ImageStorageService>();
builder.Services.AddSingleton<IStoreClock, StoreClock>();

// ---------- SignalR (+ Azure SignalR Service when configured) ----------
var signalR = builder.Services.AddSignalR();
var azureSignalR = builder.Configuration["Azure:SignalR:ConnectionString"];
if (!string.IsNullOrWhiteSpace(azureSignalR))
    signalR.AddAzureSignalR(azureSignalR);   // scale-out on Azure; local runs use in-process SignalR
builder.Services.AddScoped<INotificationService, SignalRNotificationService>();

// ---------- Azure readiness ----------
builder.Services.AddHealthChecks().AddDbContextCheck<ApplicationDbContext>("database");

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}
app.UseStatusCodePagesWithReExecute("/Home/Error", "?statusCode={0}");

// Security headers for every response (incl. uploaded images).
app.Use(async (ctx, next) =>
{
    var h = ctx.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "SAMEORIGIN";
    if (!h.ContainsKey("Referrer-Policy")) h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await next();
});

app.UseHttpsRedirection();
app.UseStaticFiles();
// Uploaded images: served from Uploads:PhysicalPath when it is configured outside wwwroot (e.g. on Azure).
var uploadRoot = app.Services.GetRequiredService<IUploadPaths>().Root;
if (!uploadRoot.StartsWith(Path.GetFullPath(app.Environment.WebRootPath), StringComparison.OrdinalIgnoreCase))
    app.UseStaticFiles(new StaticFileOptions { FileProvider = new PhysicalFileProvider(uploadRoot), RequestPath = "/uploads" });

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseSession();

app.MapHealthChecks("/health");                       // Azure App Service health check path
app.MapHub<NotificationHub>("/hubs/notifications");
app.MapControllerRoute(name: "default", pattern: "{controller=Home}/{action=Index}/{id?}");
app.MapRazorPages();

// Optional: apply EF migrations at startup (set Database:MigrateOnStartup=true in Azure App Settings).
if (app.Configuration.GetValue<bool>("Database:MigrateOnStartup"))
{
    using var scope = app.Services.CreateScope();
    await scope.ServiceProvider.GetRequiredService<ApplicationDbContext>().Database.MigrateAsync();
}
await SeedData.InitializeAsync(app.Services);
app.Run();
