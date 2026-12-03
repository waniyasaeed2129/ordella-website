using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

/// <summary>
/// Shared logic for every customer page under /shop/{slug}. Loads the (cached) storefront and puts it
/// in ViewData["Store"] so _StorefrontLayout can keep the seller's branding on every page.
/// An unpublished shop is only visible to its own signed-in owner (preview mode).
/// </summary>
public abstract class StorefrontControllerBase : Controller
{
    protected async Task<(Storefront? Store, bool Preview)> LoadStoreAsync(string slug)
    {
        var cache = HttpContext.RequestServices.GetRequiredService<IShopCacheService>();
        var store = await cache.GetPublishedStorefrontAsync(slug);
        var preview = false;
        if (store is null && User.Identity?.IsAuthenticated == true && User.IsInRole(AccountController.SellerRole))
        {
            var ownerId = HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>().GetUserId(User);
            var shops = HttpContext.RequestServices.GetRequiredService<IRepository<Shop>>();
            var ownId = await shops.Query().Where(s => s.Slug == slug && s.OwnerId == ownerId).Select(s => (int?)s.Id).FirstOrDefaultAsync();
            if (ownId is not null) { store = await cache.BuildStorefrontAsync(ownId.Value); preview = true; }
        }
        if (store is not null)
        {
            ViewData["Store"] = store;
            ViewData["OwnerPreview"] = preview || IsOwner(store);
            ViewData["Unpublished"] = !store.IsPublished;
        }
        return (store, preview);
    }

    protected bool IsOwner(Storefront store) =>
        User.Identity?.IsAuthenticated == true &&
        HttpContext.RequestServices.GetRequiredService<UserManager<IdentityUser>>().GetUserId(User) == store.OwnerId;

    protected IActionResult StoreNotFound()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("~/Views/Storefront/NotFound.cshtml");
    }
}
