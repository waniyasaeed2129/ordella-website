using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

/// <summary>Deliverable 3 AJAX endpoints (Dapper repositories). Public responses no longer expose seller ids.</summary>
[Route("ajax")]
public class AjaxController(
    IShopRepository shops,
    IProductRepository products,
    IRepository<Shop> shopRepository,
    IShopCacheService cache,
    UserManager<IdentityUser> users) : Controller
{
    [HttpGet("shops")]
    public async Task<IActionResult> Shops() =>
        Json((await shops.GetPublishedAsync()).Select(s => new { s.Name, s.Slug, s.Description, url = $"/shop/{s.Slug}" }));

    [HttpGet("shops/{slug}/products")]
    public async Task<IActionResult> Products(string slug)
    {
        var shop = await shops.GetPublishedBySlugAsync(slug);
        if (shop is null) return NotFound();
        return Json((await products.GetAvailableByShopAsync(shop.Id)).Select(p => new { p.Id, p.Name, p.Description, p.Price, p.ImageUrl }));
    }

    [Authorize(Roles = "Seller"), ValidateAntiForgeryToken, HttpPost("products/{id:int}/availability")]
    public async Task<IActionResult> SetAvailability(int id, [FromBody] AvailabilityRequest request)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);
        var ownerId = users.GetUserId(User)!;
        var updated = await products.SetAvailabilityAsync(id, ownerId, request.IsAvailable); // SQL checks ownership
        if (!updated) return NotFound();
        var shop = await shopRepository.FirstOrDefaultAsync(s => s.OwnerId == ownerId);
        if (shop is not null) cache.InvalidateStorefront(shop.Id);
        return Ok(new { success = true, isAvailable = request.IsAvailable });
    }

    public sealed record AvailabilityRequest(bool IsAvailable);
}
