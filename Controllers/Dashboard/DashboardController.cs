using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

/// <summary>
/// Seller management area (/Dashboard/*). Split into partial files: shop, products, sections, orders/calendar.
/// Multi-tenant rule: every query is filtered by the signed-in seller's own shop (MyShopAsync), so a seller
/// can never read or change another seller's shop, products, sections or orders by editing ids in the URL.
/// </summary>
[Authorize(Roles = AccountController.SellerRole)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public partial class DashboardController(
    IRepository<Shop> shops,
    IRepository<Product> products,
    IRepository<ShopSection> sections,
    IRepository<CustomerOrder> orders,
    IRepository<OrderItem> orderItems,
    IRepository<OrderStatusEvent> statusEvents,
    UserManager<IdentityUser> users,
    IShopCacheService cache,
    IImageStorageService images,
    INotificationService notifications,
    IStoreClock clock) : Controller
{
    private string Owner => users.GetUserId(User)!;
    private Task<Shop?> MyShopAsync() => shops.FirstOrDefaultAsync(s => s.OwnerId == Owner);

    public async Task<IActionResult> Index()
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        ViewBag.Shop = shop;
        ViewBag.RecentOrders = await orders.Query().AsNoTracking().Include(o => o.Items)
            .Where(o => o.ShopId == shop.Id).OrderByDescending(o => o.CreatedAt).Take(6).ToListAsync();
        ViewBag.ProductCount = await products.CountAsync(p => p.ShopId == shop.Id);
        ViewBag.SectionCount = await sections.CountAsync(s => s.ShopId == shop.Id);
        return View();
    }

    public async Task<IActionResult> Notifications()
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var items = await statusEvents.Query().AsNoTracking()
            .Where(e => e.Order!.ShopId == shop.Id)
            .OrderByDescending(e => e.ChangedAt).ThenByDescending(e => e.Id).Take(60)
            .Select(e => new NotificationItem
            {
                OrderId = e.OrderId, OrderNumber = e.Order!.OrderNumber, CustomerName = e.Order.CustomerName,
                Status = e.Status, CurrentStatus = e.Order.Status, Total = e.Order.Total, ChangedAt = e.ChangedAt
            }).ToListAsync();
        return View(items);
    }

    private static string Slugify(string s)
    {
        var slug = Regex.Replace(s.Trim().ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
        if (slug.Length > 60) slug = slug[..60].Trim('-');
        return string.IsNullOrEmpty(slug) ? "shop" : slug;
    }

    /// <summary>Generates a unique storefront slug (name, name-2, name-3, …).</summary>
    private async Task<string> UniqueSlugAsync(string name, int excludeShopId = 0)
    {
        var baseSlug = Slugify(name);
        var slug = baseSlug;
        for (var i = 2; await shops.AnyAsync(s => s.Slug == slug && s.Id != excludeShopId); i++) slug = $"{baseSlug}-{i}";
        return slug;
    }

    private IActionResult LocalRedirectOr(string? returnUrl, string action) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(action);
}
