using Microsoft.AspNetCore.Mvc;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

/// <summary>Public, account-free storefront: /shop/{slug}. Rendered with the seller's chosen template.</summary>
[Route("shop/{slug}")]
public class StorefrontController : StorefrontControllerBase
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string slug, int? section = null)
    {
        var (store, preview) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        if (section is not null && store.Sections.All(s => s.Id != section)) section = null;
        return View(new StorefrontPageViewModel { Store = store, ActiveSectionId = section, IsOwnerPreview = preview });
    }

    [HttpGet("product/{id:int}")]
    public async Task<IActionResult> Product(string slug, int id)
    {
        var (store, preview) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        var product = store.FindProduct(id);
        if (product is null) return StoreNotFound();
        ViewBag.Product = product;
        ViewBag.Related = store.AllProducts.Where(p => p.Id != id && p.SectionId == product.SectionId).Take(4).ToList();
        return View(new StorefrontPageViewModel { Store = store, IsOwnerPreview = preview });
    }
}
