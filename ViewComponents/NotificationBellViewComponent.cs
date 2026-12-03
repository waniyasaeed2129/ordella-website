using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.ViewComponents;

/// <summary>
/// Seller-only notification bell (rendered by _SellerLayout). Shows the cached number of new
/// ("Received") orders for the seller's own shop; ordella-notifications.js increments it live via SignalR.
/// </summary>
public class NotificationBellViewComponent(UserManager<IdentityUser> users, IRepository<Shop> shops, IShopCacheService cache) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        if (!UserClaimsPrincipal.IsInRole("Seller")) return Content(string.Empty);
        var ownerId = users.GetUserId(UserClaimsPrincipal);
        var shop = await shops.FirstOrDefaultAsync(s => s.OwnerId == ownerId);
        return View(shop is null ? 0 : await cache.GetNewOrderCountAsync(shop.Id));
    }
}
