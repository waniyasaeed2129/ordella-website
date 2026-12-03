using Microsoft.AspNetCore.Mvc;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

public class HomeController(IShopCacheService cache) : Controller
{
    public async Task<IActionResult> Index() => View(await cache.GetShowcaseAsync());

    public IActionResult Privacy() => View();

    /// <summary>Legacy D2–D4 storefront URL (/Home/Store?slug=...) — permanently redirects to /shop/{slug}.</summary>
    public IActionResult Store(string slug) =>
        string.IsNullOrWhiteSpace(slug) ? NotFound() : RedirectToActionPermanent("Index", "Storefront", new { slug });

    [Route("Home/Error")]
    public IActionResult Error(int? statusCode = null)
    {
        ViewBag.StatusCode = statusCode;
        return View();
    }
}
