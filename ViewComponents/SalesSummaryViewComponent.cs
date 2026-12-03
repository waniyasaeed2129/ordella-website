using Microsoft.AspNetCore.Mvc;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.ViewComponents;

/// <summary>Dashboard statistics for one shop, from the in-memory cache.
/// Usage: @await Component.InvokeAsync("SalesSummary", new { shopId })</summary>
public class SalesSummaryViewComponent(IShopCacheService cache) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync(int shopId) => View(await cache.GetSalesSummaryAsync(shopId));
}
