using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;

namespace Ordella_deliverable2.Services;

public interface IShopCacheService
{
    /// <summary>Published storefront by slug (cached per shop id).</summary>
    Task<Storefront?> GetPublishedStorefrontAsync(string slug);
    /// <summary>Uncached snapshot for an owner previewing their own (possibly unpublished) shop.</summary>
    Task<Storefront?> BuildStorefrontAsync(int shopId);
    Task<SalesSummary> GetSalesSummaryAsync(int shopId);
    Task<int> GetNewOrderCountAsync(int shopId);
    Task<IReadOnlyList<ShowcaseShop>> GetShowcaseAsync();
    void InvalidateStorefront(int shopId);
    void InvalidateOrders(int shopId);
}

/// <summary>
/// In-memory cache (IMemoryCache).
/// * Storefront snapshots: key "storefront:{shopId}", 5 min absolute / 2 min sliding, evicted on any shop,
///   section, product or image change. The slug is resolved with an uncached indexed query, so a renamed
///   or re-used slug can never point at another seller's cached data.
/// * Dashboard figures: per shop id, 60 s, evicted on new orders and status changes.
/// * Homepage showcase: 2 min, evicted when any storefront changes.
/// </summary>
public class ShopCacheService(
    IMemoryCache cache,
    IRepository<Shop> shops,
    IRepository<Product> products,
    IRepository<ShopSection> sections,
    IRepository<CustomerOrder> orders,
    IRepository<OrderItem> orderItems) : IShopCacheService
{
    private static readonly MemoryCacheEntryOptions StoreOptions = new()
    { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(5), SlidingExpiration = TimeSpan.FromMinutes(2) };
    private static readonly MemoryCacheEntryOptions ShortOptions = new()
    { AbsoluteExpirationRelativeToNow = TimeSpan.FromSeconds(60) };

    public async Task<Storefront?> GetPublishedStorefrontAsync(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        var shopId = await shops.Query().Where(s => s.Slug == slug && s.IsPublished).Select(s => (int?)s.Id).FirstOrDefaultAsync();
        if (shopId is null) return null;

        var key = CacheKeys.Storefront(shopId.Value);
        if (cache.TryGetValue(key, out Storefront? cached) && cached is not null
            && cached.Slug == slug && cached.IsPublished)
            return cached;

        var fresh = await BuildStorefrontAsync(shopId.Value);
        if (fresh is not null) cache.Set(key, fresh, StoreOptions);
        return fresh;
    }

    public async Task<Storefront?> BuildStorefrontAsync(int shopId)
    {
        var shop = await shops.Query().AsNoTracking().FirstOrDefaultAsync(s => s.Id == shopId);
        if (shop is null) return null;
        var secs = await sections.Query().AsNoTracking().Where(s => s.ShopId == shopId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToListAsync();
        var prods = await products.Query().AsNoTracking().Where(p => p.ShopId == shopId && p.IsAvailable)
            .OrderBy(p => p.Name).ToListAsync();

        var visible = secs.Where(s => s.IsVisible).ToDictionary(s => s.Id);
        var hiddenIds = secs.Where(s => !s.IsVisible).Select(s => s.Id).ToHashSet();
        StoreProduct Map(Product p) => new(p.Id, p.Name, p.Description, p.Price, p.ImageUrl, p.SectionId,
            p.SectionId is int id && visible.TryGetValue(id, out var sec) ? sec.Name : null);

        return new Storefront
        {
            Id = shop.Id, Name = shop.Name, Slug = shop.Slug, Tagline = shop.Tagline, Description = shop.Description,
            ContactEmail = shop.ContactEmail, BannerUrl = shop.BannerUrl, LogoUrl = shop.LogoUrl, AccentColor = shop.AccentColor,
            Category = shop.BusinessCategory, Theme = shop.Theme, OwnerId = shop.OwnerId, IsPublished = shop.IsPublished,
            Sections = visible.Values.OrderBy(s => s.SortOrder).ThenBy(s => s.Name)
                .Select(s => new StoreSection(s.Id, s.Name, prods.Where(p => p.SectionId == s.Id).Select(Map).ToList(), s.TitleColor, s.TextColor))
                .Where(s => s.Products.Count > 0).ToList(),
            // Products in hidden sections are hidden; products with no (or a deleted) section are shown as unsectioned.
            Unsectioned = prods.Where(p => p.SectionId is null || (!visible.ContainsKey(p.SectionId.Value) && !hiddenIds.Contains(p.SectionId.Value)))
                .Select(Map).ToList()
        };
    }

    public async Task<SalesSummary> GetSalesSummaryAsync(int shopId) =>
        (await cache.GetOrCreateAsync(CacheKeys.SalesSummary(shopId), async entry =>
        {
            entry.SetOptions(ShortOptions);
            var mine = orders.Query().AsNoTracking().Where(o => o.ShopId == shopId);
            var top = await orderItems.Query().AsNoTracking()
                .Where(i => i.Order!.ShopId == shopId && i.Order.Status != OrderStatus.Cancelled)
                .GroupBy(i => i.ProductName)
                .Select(g => new { Name = g.Key, Qty = g.Sum(i => i.Quantity) })
                .OrderByDescending(x => x.Qty).ThenBy(x => x.Name).Take(3).ToListAsync();
            return new SalesSummary
            {
                TotalOrders = await mine.CountAsync(),
                NewOrders = await mine.CountAsync(o => o.Status == OrderStatus.Received),
                PendingOrders = await mine.CountAsync(o => OrderStatus.Pending.Contains(o.Status)),
                FulfilledOrders = await mine.CountAsync(o => OrderStatus.Fulfilled.Contains(o.Status)),
                CancelledOrders = await mine.CountAsync(o => o.Status == OrderStatus.Cancelled),
                Revenue = await mine.Where(o => o.Status != OrderStatus.Cancelled).SumAsync(o => (decimal?)o.Total) ?? 0m,
                TopProducts = top.Select(t => new TopProduct(t.Name, t.Qty)).ToList(),
                GeneratedAt = DateTime.UtcNow
            };
        }))!;

    public async Task<int> GetNewOrderCountAsync(int shopId) =>
        await cache.GetOrCreateAsync(CacheKeys.NewOrderCount(shopId), entry =>
        {
            entry.SetOptions(ShortOptions);
            return orders.CountAsync(o => o.ShopId == shopId && o.Status == OrderStatus.Received);
        });

    public async Task<IReadOnlyList<ShowcaseShop>> GetShowcaseAsync() =>
        (await cache.GetOrCreateAsync(CacheKeys.Showcase, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);
            var list = await shops.Query().AsNoTracking()
                .Where(s => s.IsPublished && s.Products.Any(p => p.IsAvailable))
                .OrderByDescending(s => s.CreatedAt).Take(6)
                .Select(s => new ShowcaseShop(s.Name, s.Slug, s.Tagline, s.BannerUrl,
                    s.Products.Where(p => p.IsAvailable && p.ImageUrl != null).OrderBy(p => p.Id).Select(p => p.ImageUrl).FirstOrDefault(),
                    s.BusinessCategory, s.Products.Count(p => p.IsAvailable)))
                .ToListAsync();
            return (IReadOnlyList<ShowcaseShop>)list;
        }))!;

    public void InvalidateStorefront(int shopId)
    {
        cache.Remove(CacheKeys.Storefront(shopId));
        cache.Remove(CacheKeys.Showcase);
    }

    public void InvalidateOrders(int shopId)
    {
        cache.Remove(CacheKeys.SalesSummary(shopId));
        cache.Remove(CacheKeys.NewOrderCount(shopId));
    }
}
