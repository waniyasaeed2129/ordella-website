using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

/// <summary>Shop-specific storefront sections: create, rename, reorder, show/hide, delete.</summary>
public partial class DashboardController
{
    public async Task<IActionResult> Sections()
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var list = await sections.Query().AsNoTracking().Where(s => s.ShopId == shop.Id)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Name)
            .Select(s => new SectionListItem { Id = s.Id, Name = s.Name, IsVisible = s.IsVisible, SortOrder = s.SortOrder, ProductCount = s.Products.Count })
            .ToListAsync();
        var existing = list.Select(s => s.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return View(new SectionsPageViewModel
        {
            Sections = list,
            Category = shop.BusinessCategory,
            MissingSuggestions = NicheCatalog.For(shop.BusinessCategory).SuggestedSections.Where(n => !existing.Contains(n)).ToList(),
            UnsectionedProducts = await products.CountAsync(p => p.ShopId == shop.Id && p.SectionId == null)
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AddSection(SectionFormViewModel model)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var name = model.Name?.Trim() ?? "";
        if (!ModelState.IsValid || name.Length == 0) TempData["Error"] = "Enter a section name (up to 60 characters).";
        else if (await sections.AnyAsync(s => s.ShopId == shop.Id && s.Name == name)) TempData["Error"] = $"You already have a section called “{name}”.";
        else
        {
            var max = await sections.Query().Where(s => s.ShopId == shop.Id).MaxAsync(s => (int?)s.SortOrder) ?? -1;
            await sections.AddAsync(new ShopSection { ShopId = shop.Id, Name = name, SortOrder = max + 1 });
            await sections.SaveChangesAsync();
            cache.InvalidateStorefront(shop.Id);
            TempData["Success"] = $"Section “{name}” added.";
        }
        return RedirectToAction(nameof(Sections));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RenameSection(int id, SectionFormViewModel model)
    {
        var (shop, section) = await MySectionAsync(id);
        if (section is null) return NotFound();
        var name = model.Name?.Trim() ?? "";
        if (!ModelState.IsValid || name.Length == 0) TempData["Error"] = "Enter a section name (up to 60 characters).";
        else if (await sections.AnyAsync(s => s.ShopId == shop!.Id && s.Name == name && s.Id != id)) TempData["Error"] = $"You already have a section called “{name}”.";
        else
        {
            section.Name = name;
            await sections.SaveChangesAsync();
            cache.InvalidateStorefront(shop!.Id);
            TempData["Success"] = "Section renamed.";
        }
        return RedirectToAction(nameof(Sections));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleSection(int id)
    {
        var (shop, section) = await MySectionAsync(id);
        if (section is null) return NotFound();
        section.IsVisible = !section.IsVisible;
        await sections.SaveChangesAsync();
        cache.InvalidateStorefront(shop!.Id);
        TempData["Success"] = $"“{section.Name}” is now {(section.IsVisible ? "visible on" : "hidden from")} your storefront.";
        return RedirectToAction(nameof(Sections));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MoveSection(int id, string direction)
    {
        var (shop, section) = await MySectionAsync(id);
        if (section is null) return NotFound();
        var all = await sections.Query().Where(s => s.ShopId == shop!.Id).OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToListAsync();
        var index = all.FindIndex(s => s.Id == id);
        var target = direction == "up" ? index - 1 : index + 1;
        if (target >= 0 && target < all.Count) (all[index], all[target]) = (all[target], all[index]);
        for (var i = 0; i < all.Count; i++) all[i].SortOrder = i;
        await sections.SaveChangesAsync();
        cache.InvalidateStorefront(shop!.Id);
        return RedirectToAction(nameof(Sections));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSection(int id)
    {
        var (shop, section) = await MySectionAsync(id);
        if (section is null) return NotFound();
        // Products are kept and simply become "unsectioned".
        var inSection = await products.Query().Where(p => p.SectionId == id && p.ShopId == shop!.Id).ToListAsync();
        foreach (var p in inSection) p.SectionId = null;
        sections.Remove(section);
        await sections.SaveChangesAsync();
        cache.InvalidateStorefront(shop!.Id);
        TempData["Success"] = $"Section “{section.Name}” deleted. {inSection.Count} product(s) moved to “No section”.";
        return RedirectToAction(nameof(Sections));
    }

    private async Task<(Shop? Shop, ShopSection? Section)> MySectionAsync(int id)
    {
        var shop = await MyShopAsync();
        if (shop is null) return (null, null);
        return (shop, await sections.FirstOrDefaultAsync(s => s.Id == id && s.ShopId == shop.Id));
    }
}
