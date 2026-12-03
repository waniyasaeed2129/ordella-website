using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

/// <summary>
/// Guest checkout, confirmation, tracking and order history — all inside /shop/{slug}.
/// Orders are persisted in SQL Server; guest access uses secure tokens (see GuestOrderAccessService).
/// </summary>
[Route("shop/{slug}")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class OrderController(
    IRepository<Product> products,
    IRepository<ShopSection> sections,
    IRepository<CustomerOrder> orders,
    ICartService cart,
    IGuestOrderAccessService guestAccess,
    IShopCacheService cache,
    INotificationService notifications) : StorefrontControllerBase
{
    [HttpGet("checkout")]
    public async Task<IActionResult> Checkout(string slug)
    {
        var (store, preview) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        var current = cart.Get(store.Id);
        if (preview || current.IsEmpty)
        {
            TempData["Info"] = "Your cart is empty. Looking for an order you placed? Open “My orders”.";
            return RedirectToAction("Index", "Storefront", new { slug });
        }
        ViewBag.Cart = current;
        return View(new CheckoutViewModel());
    }

    [HttpPost("checkout"), ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(string slug, CheckoutViewModel model)
    {
        var (store, preview) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        var current = cart.Get(store.Id);
        ViewBag.Cart = current;
        if (preview || !store.IsPublished || current.IsEmpty)
            return RedirectToAction("Index", "Storefront", new { slug });
        if (!ModelState.IsValid) return View(model);

        // Never trust prices or totals from the browser/session: re-read the live catalogue from the database.
        var ids = current.Items.Select(i => i.ProductId).ToList();
        var hiddenSections = await sections.Query().Where(s => s.ShopId == store.Id && !s.IsVisible).Select(s => s.Id).ToListAsync();
        var live = await products.Query()
            .Where(p => ids.Contains(p.Id) && p.ShopId == store.Id && p.IsAvailable
                        && (p.SectionId == null || !hiddenSections.Contains(p.SectionId.Value)))
            .ToListAsync();
        var missing = current.Items.Where(c => live.All(p => p.Id != c.ProductId)).ToList();
        if (missing.Count > 0)
        {
            foreach (var m in missing) cart.Remove(store.Id, m.ProductId);
            ViewBag.Cart = cart.Get(store.Id);
            ModelState.AddModelError("", $"{string.Join(", ", missing.Select(m => m.Name))} is no longer available and was removed. Please review your order and submit again.");
            if (((Cart)ViewBag.Cart).IsEmpty) return RedirectToAction("Index", "Cart", new { slug });
            return View(model);
        }

        var items = current.Items.Join(live, c => c.ProductId, p => p.Id, (c, p) => new OrderItem
        {
            ProductId = p.Id, ProductName = p.Name, UnitPrice = p.Price, // historical copy of name & price
            Quantity = Math.Clamp(c.Quantity, 1, SessionCartService.MaxQuantityPerItem)
        }).ToList();

        var order = new CustomerOrder
        {
            ShopId = store.Id,
            CustomerName = model.CustomerName.Trim(),
            CustomerEmail = model.CustomerEmail.Trim(),
            CustomerPhone = model.CustomerPhone.Trim(),
            DeliveryAddress = model.DeliveryAddress.Trim(),
            Notes = string.IsNullOrWhiteSpace(model.Notes) ? null : model.Notes.Trim(),
            Items = items,
            Total = items.Sum(i => i.UnitPrice * i.Quantity),
            Status = OrderStatus.Received
        };
        order.StatusEvents.Add(new OrderStatusEvent { Status = OrderStatus.Received, ChangedAt = order.CreatedAt });
        var token = guestAccess.IssueToken(order);
        await orders.AddAsync(order);
        await orders.SaveChangesAsync();

        guestAccess.Remember(store.Id, token);   // persistent guest access for this storefront
        cart.Clear(store.Id);                    // the cart is emptied; the order and its access are not
        cache.InvalidateOrders(store.Id);
        await notifications.OrderPlacedAsync(store.OwnerId, order);
        return RedirectToAction(nameof(Details), new { slug, orderNumber = order.OrderNumber, placed = true });
    }

    /// <summary>My orders — every order this browser is authorised to see for this storefront.</summary>
    [HttpGet("orders")]
    public async Task<IActionResult> History(string slug)
    {
        var (store, _) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        return View(await guestAccess.GetAccessibleOrdersAsync(store.Id));
    }

    /// <summary>Confirmation + live tracking for one order. Authorised by the guest-access cookie.</summary>
    [HttpGet("orders/{orderNumber}")]
    public async Task<IActionResult> Details(string slug, string orderNumber, bool placed = false)
    {
        var (store, _) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        var guest = await guestAccess.FindAccessibleOrderAsync(store.Id, orderNumber);
        if (guest is null) return View("OrderNotFound");
        return View(new GuestOrderViewModel
        {
            Order = guest.Order,
            Token = guest.Token,
            JustPlaced = placed,
            TrackingUrl = Url.Action(nameof(Track), "Order", new { slug, token = guest.Token }, Request.Scheme)!
        });
    }

    /// <summary>Private tracking link. Grants this browser access (adds the token to the cookie) and
    /// redirects to the order page so the token does not stay in the address bar.</summary>
    [HttpGet("track/{token}")]
    public async Task<IActionResult> Track(string slug, string token)
    {
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var (store, _) = await LoadStoreAsync(slug);
        if (store is null) return StoreNotFound();
        var order = await guestAccess.FindByTokenAsync(store.Id, token);
        if (order is null) return View("OrderNotFound");
        guestAccess.Remember(store.Id, token);
        return RedirectToAction(nameof(Details), new { slug, orderNumber = order.OrderNumber });
    }
}
