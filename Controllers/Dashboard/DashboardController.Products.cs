using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;

namespace Ordella_deliverable2.Controllers;

public partial class DashboardController
{
    public async Task<IActionResult> Products(int? section = null)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var query = products.Query().AsNoTracking().Include(p => p.Section).Where(p => p.ShopId == shop.Id);
        if (section == 0) query = query.Where(p => p.SectionId == null);
        else if (section is not null) query = query.Where(p => p.SectionId == section);
        ViewBag.Sections = await sections.Query().AsNoTracking().Where(s => s.ShopId == shop.Id).OrderBy(s => s.SortOrder).ToListAsync();
        ViewBag.ActiveSection = section;
        ViewBag.Shop = shop;
        return View(await query.OrderBy(p => p.Section == null ? int.MaxValue : p.Section.SortOrder).ThenBy(p => p.Name).ToListAsync());
    }

    [HttpGet]
    public async Task<IActionResult> AddProduct(int? section = null)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        await LoadSectionOptionsAsync(shop.Id);
        return View("ProductForm", new ProductFormViewModel { SectionId = section });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadRequestLimit)]
    public async Task<IActionResult> AddProduct(ProductFormViewModel model)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        model.Id = null;
        await ValidateSectionAsync(shop.Id, model);
        if (!ModelState.IsValid) { await LoadSectionOptionsAsync(shop.Id); return View("ProductForm", model); }

        var product = new Product { ShopId = shop.Id };
        if (!await ApplyUploadAsync(model.ImageFile, "products", nameof(model.ImageFile), url => product.ImageUrl = url))
        { await LoadSectionOptionsAsync(shop.Id); return View("ProductForm", model); }
        MapProduct(model, product);
        await products.AddAsync(product);
        await products.SaveChangesAsync();
        cache.InvalidateStorefront(shop.Id);
        TempData["Success"] = $"{product.Name} was added.";
        return RedirectToAction(nameof(Products));
    }

    [HttpGet]
    public async Task<IActionResult> EditProduct(int id)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var p = await products.FirstOrDefaultAsync(x => x.Id == id && x.ShopId == shop.Id);
        if (p is null) return NotFound();
        await LoadSectionOptionsAsync(shop.Id);
        return View("ProductForm", new ProductFormViewModel
        {
            Id = p.Id, Name = p.Name, Description = p.Description, Price = p.Price, SectionId = p.SectionId,
            IsAvailable = p.IsAvailable, CurrentImageUrl = p.ImageUrl
        });
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadRequestLimit)]
    public async Task<IActionResult> EditProduct(int id, ProductFormViewModel model)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var product = await products.FirstOrDefaultAsync(x => x.Id == id && x.ShopId == shop.Id);
        if (product is null) return NotFound();
        model.Id = id; model.CurrentImageUrl = product.ImageUrl;
        await ValidateSectionAsync(shop.Id, model);
        if (!ModelState.IsValid) { await LoadSectionOptionsAsync(shop.Id); return View("ProductForm", model); }

        string? newImage = null;
        if (!await ApplyUploadAsync(model.ImageFile, "products", nameof(model.ImageFile), url => newImage = url))
        { await LoadSectionOptionsAsync(shop.Id); return View("ProductForm", model); }
        var oldImage = product.ImageUrl;
        if (newImage is not null) product.ImageUrl = newImage; else if (model.RemoveImage) product.ImageUrl = null;
        MapProduct(model, product);
        await products.SaveChangesAsync();
        if (oldImage != product.ImageUrl) await images.DeleteIfUnusedAsync(oldImage);
        cache.InvalidateStorefront(shop.Id);
        TempData["Success"] = $"{product.Name} was updated.";
        return RedirectToAction(nameof(Products));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleAvailability(int id)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var product = await products.FirstOrDefaultAsync(x => x.Id == id && x.ShopId == shop.Id);
        if (product is null) return NotFound();
        product.IsAvailable = !product.IsAvailable;
        await products.SaveChangesAsync();
        cache.InvalidateStorefront(shop.Id);
        TempData["Success"] = $"{product.Name} is now {(product.IsAvailable ? "available" : "hidden from your storefront")}.";
        return RedirectToAction(nameof(Products));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteProduct(int id)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var product = await products.FirstOrDefaultAsync(p => p.Id == id && p.ShopId == shop.Id);
        if (product is null) return NotFound();
        if (await orderItems.AnyAsync(i => i.ProductId == id))
        {
            // Keep order history intact: hide the product instead of deleting it.
            product.IsAvailable = false;
            await products.SaveChangesAsync();
            TempData["Info"] = $"{product.Name} appears in existing orders, so it was hidden instead of deleted.";
        }
        else
        {
            var image = product.ImageUrl;
            products.Remove(product);
            await products.SaveChangesAsync();
            await images.DeleteIfUnusedAsync(image);
            TempData["Success"] = $"{product.Name} was deleted.";
        }
        cache.InvalidateStorefront(shop.Id);
        return RedirectToAction(nameof(Products));
    }

    private static void MapProduct(ProductFormViewModel m, Product p)
    {
        p.Name = m.Name.Trim();
        p.Description = m.Description?.Trim();
        p.Price = m.Price;
        p.SectionId = m.SectionId;
        p.IsAvailable = m.IsAvailable;
    }

    private async Task ValidateSectionAsync(int shopId, ProductFormViewModel model)
    {
        if (model.SectionId is not null && !await sections.AnyAsync(s => s.Id == model.SectionId && s.ShopId == shopId))
            ModelState.AddModelError(nameof(model.SectionId), "Choose one of your own sections.");
    }

    private async Task LoadSectionOptionsAsync(int shopId) =>
        ViewBag.SectionOptions = (await sections.Query().AsNoTracking().Where(s => s.ShopId == shopId).OrderBy(s => s.SortOrder).ToListAsync())
            .Select(s => new SelectListItem(s.IsVisible ? s.Name : $"{s.Name} (hidden)", s.Id.ToString())).ToList();
}
