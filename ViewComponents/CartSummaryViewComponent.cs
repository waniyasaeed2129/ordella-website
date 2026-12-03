using Microsoft.AspNetCore.Mvc;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.ViewComponents;

/// <summary>
/// Customer-only cart link + count for the current storefront. It is rendered exclusively by
/// _StorefrontLayout, so it never appears in seller or public pages.
/// Usage: @await Component.InvokeAsync("CartSummary", new { store })
/// </summary>
public class CartSummaryViewComponent(ICartService cart) : ViewComponent
{
    public IViewComponentResult Invoke(Storefront store)
    {
        ViewBag.Slug = store.Slug;
        return View(cart.Get(store.Id));
    }
}
