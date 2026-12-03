# Ordella — ASP.NET Core MVC (Deliverable 4: 50% milestone)

Ordella is a storefront builder for independent sellers (home bakers, crafters, small clothing labels).
Every seller gets **their own storefront** at `/shop/{slug}` and shares that link directly with customers.
It is intentionally **not** a central marketplace.

> Deliverable 4 adds the generic repository, view components, sessions, SignalR notifications, in-memory
> caching and Azure readiness, plus the complete seller/customer workflow and UX refinement.
> Details: `DELIVERABLE_4_GUIDE.md` · Tests: `TESTING_CHECKLIST.md` · Azure: `DEPLOYMENT_AZURE.md`

## Technology
- ASP.NET Core MVC / .NET 8, C#, Razor views, Bootstrap 5 (custom design system on top)
- ASP.NET Core Identity (Seller role), EF Core 8 + SQL Server / LocalDB, Dapper (Deliverable 3 repositories)
- SignalR (optional Azure SignalR Service), IMemoryCache, ASP.NET Core session, health checks, rate limiting

## Three separate experiences
| Who | Where | Layout | Navigation |
|---|---|---|---|
| Visitors | `/` | `_Layout` (public site) | Home · How it works · Features · Sign in · Create your shop |
| Sellers | `/Dashboard/...` (login, Seller role) | `_SellerLayout` (sidebar) | Dashboard · My Shop · Products · Sections · Orders · Order Calendar · Notifications · Shop Settings · Log out |
| Customers (guests) | `/shop/{slug}/...` | `_StorefrontLayout` (seller's brand + template) | Shop · Cart · My orders |

Customers never register. They never see seller links, notifications, the admin area or the registration pages.

## Main features
- **Seller onboarding.** "What type of business are you creating?" Options: Cooking & Baking, Crafts & Painting, Clothing & Shoes, Other. The choice picks a storefront template and suggested sections.
- **Four storefront templates with different layouts**: Patisserie, Atelier, Editorial, Classic. Sellers can switch templates later and set an accent colour.
- **Shop sections.** Create, rename, reorder, hide and delete sections, and assign products to them. Customers can filter by section.
- **Image uploads** (JPG/PNG/WebP, up to 5 MB) for logos, banners and products. Content is checked by file signature, files get random names, and replaced files are deleted.
- **Guest orders.**
  - Session cart per storefront; checkout re-prices everything from the database.
  - Orders are stored permanently in SQL Server.
  - Each order gets a private tracking link and an HttpOnly cookie, so the customer's order history survives closing the browser.
- **Order statuses.** Received → Confirmed → In Progress → Ready → Delivered → Completed, plus Cancelled. Each change is recorded in a timeline and pushed live to the seller and the customer.
- **Seller tools:**
  - Dashboard with real statistics.
  - Orders list with status filters.
  - Monthly **order calendar**.
  - Notifications page with live toasts and a bell counter.
- **Multi-seller and multi-tenant.** Unlimited sellers. Unique emails and unique shop links. Every query, cache key and SignalR message is scoped to the owning shop.

## Run locally (Visual Studio 2022)
1. Install the .NET 8 SDK and open `Ordellla_deliverable2.csproj`.
2. Make sure SQL Server LocalDB is running: `sqllocaldb start MSSQLLocalDB`.
3. Create or upgrade the database. The project ships its migrations; **do not** run `Add-Migration`.
   - **New database:** run `Update-Database` in the Package Manager Console.
   - **Existing database you created earlier with your own `Add-Migration InitialCreate`:**
     1. Back up the database.
     2. Remove your own locally generated files from `Migrations/`. The project's migrations replace them.
     3. Run `Database/baseline-existing-database.sql` once against your database (SSMS, or *SQL Server Object Explorer → New Query*). It only records the baseline migration; it does not touch your tables or data.
     4. Run `Update-Database`.

     The upgrade migration adds the new columns and tables. It turns your existing product categories into shop sections and keeps every shop, product and order.
4. Press F5. Open **Create your shop**, register, choose a business type, add products, then **Publish**.
   Open the store link in a private window to shop as a guest.

## Configuration (`appsettings.json`)
| Key | Default | Purpose |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | LocalDB | Database |
| `Ordella:TimeZone` | `Asia/Karachi` | Business time zone for the calendar and dates. All data is stored in UTC. |
| `Ordella:ContactEmail` | empty | When set, a *Contact* link appears in the public footer |
| `GuestOrders:AccessDays` | 180 | How long a guest's order cookie and tracking link stay valid. Renewed on each visit. |
| `GuestOrders:AlwaysSecureCookie` | false (true in Production) | Forces the `Secure` flag behind TLS-terminating proxies |
| `Uploads:MaxBytes` | 5242880 | Upload size limit |
| `Uploads:PhysicalPath` | empty (uses `wwwroot/uploads`) | Store uploads outside the app folder (Azure, see `DEPLOYMENT_AZURE.md`) |
| `Database:MigrateOnStartup` | false | Apply EF migrations at start-up |
| `Azure:SignalR:ConnectionString` | empty | Enables Azure SignalR Service when set |

Never commit real connection strings or keys. Use User Secrets locally and App Service settings on Azure.

## Project structure
- `Controllers/`: public (`Home`, `Account`), storefront (`Storefront`, `Cart`, `Order`), seller (`Dashboard/*.cs` partial classes) and `Ajax`.
- `Models/`: entities (`Shop`, `ShopSection`, `Product`, `CustomerOrder`, `OrderItem`, `OrderStatusEvent`) and view models.
- `Services/`: cart, guest order access, image storage, cache, notifications, niche catalog, store clock.
- `Repositories/`: generic `IRepository<T>` plus the Deliverable 3 Dapper repositories.
- `Hubs/`, `ViewComponents/`, `Views/` (Storefront templates live in `Views/Storefront/Themes/`).
- `Migrations/`: `InitialCreate` (baseline) and `StorefrontNichesSectionsGuestOrders` (upgrade with data backfill).
- `Database/baseline-existing-database.sql`: one-time helper for databases created before the shipped migrations.

## Scope notes (academic prototype)
- No online payment gateway, courier integration or email sending. Customers keep a private tracking link instead.
- Uploaded images are stored on the server's disk. For production scale-out, Azure Blob Storage is recommended (`DEPLOYMENT_AZURE.md`).
- Fonts load from Google Fonts. Without internet access the pages fall back to system fonts.
