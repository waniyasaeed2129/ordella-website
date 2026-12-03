using Microsoft.AspNetCore.Mvc;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

/// <summary>Session-based cart, scoped to one storefront: /shop/{slug}/cart.</summary>
[Route("shop/{slug}/cart")]
public class CartController(ICartService cart) : StorefrontControllerBase
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string slug)
    {
        var (store, _) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        var current = cart.Get(store.Id);
        // Drop lines for products that are no longer on sale and refresh names/prices from the live catalogue.
        foreach (var line in current.Items.ToList())
        {
            var p = store.FindProduct(line.ProductId);
            if (p is null) { cart.Remove(store.Id, line.ProductId); TempData["Info"] = $"{line.Name} is no longer available and was removed from your cart."; }
        }
        current = cart.Get(store.Id);
        foreach (var line in current.Items) { var p = store.FindProduct(line.ProductId)!; line.UnitPrice = p.Price; line.Name = p.Name; }
        return View(current);
    }

    [HttpPost("add"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Add(string slug, int productId, int quantity = 1, string? returnTo = null)
    {
        var (store, preview) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        var product = store.FindProduct(productId);
        if (preview || !store.IsPublished)
            TempData["Error"] = "This shop is not published yet, so it can't take orders.";
        else if (product is null)
            TempData["Error"] = "Sorry, that product is not available right now.";
        else
        {
            cart.Add(product, store, Math.Clamp(quantity, 1, SessionCartService.MaxQuantityPerItem));
            TempData["Success"] = $"{product.Name} was added to your cart.";
        }
        return returnTo == "product" && product is not null
            ? RedirectToAction("Product", "Storefront", new { slug, id = productId })
            : RedirectToAction("Index", "Storefront", new { slug });
    }

    [HttpPost("update"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(string slug, int productId, int quantity)
    {
        var (store, _) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        cart.SetQuantity(store.Id, productId, Math.Clamp(quantity, 0, SessionCartService.MaxQuantityPerItem));
        TempData["Success"] = quantity < 1 ? "Item removed from your cart." : "Cart updated.";
        return RedirectToAction(nameof(Index), new { slug });
    }

    [HttpPost("remove"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(string slug, int productId)
    {
        var (store, _) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        cart.Remove(store.Id, productId);
        TempData["Success"] = "Item removed from your cart.";
        return RedirectToAction(nameof(Index), new { slug });
    }

    [HttpPost("clear"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Clear(string slug)
    {
        var (store, _) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        cart.Clear(store.Id);
        TempData["Success"] = "Your cart is now empty.";
        return RedirectToAction(nameof(Index), new { slug });
    }
}
