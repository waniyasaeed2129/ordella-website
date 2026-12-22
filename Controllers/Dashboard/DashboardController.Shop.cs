using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Controllers;

public partial class DashboardController
{
    private const long UploadRequestLimit = 12 * 1024 * 1024;

    // ---------- Onboarding: "What type of business are you creating?" ----------
    [HttpGet]
    public async Task<IActionResult> Onboarding(BusinessCategory? category = null)
    {
        if (await MyShopAsync() is not null) return RedirectToAction(nameof(Index));
        var model = new OnboardingViewModel { Category = category };
        if (category is not null) model.SelectedSections = NicheCatalog.For(category.Value).SuggestedSections.ToList();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadRequestLimit)]
    public async Task<IActionResult> Onboarding(OnboardingViewModel model)
    {
        if (await MyShopAsync() is not null) return RedirectToAction(nameof(Index));
        if (!ModelState.IsValid) return View(model);

        var shop = new Shop
        {
            OwnerId = Owner,
            Name = model.Name.Trim(),
            Tagline = model.Tagline?.Trim(),
            Description = model.Description?.Trim(),
            ContactEmail = model.ContactEmail?.Trim(),
            BusinessCategory = model.Category!.Value,
            Theme = NicheCatalog.For(model.Category.Value).DefaultTheme,
            Slug = await UniqueSlugAsync(model.Name)
        };
        if (!await ApplyUploadAsync(model.BannerFile, "shops", nameof(model.BannerFile), url => shop.BannerUrl = url)
            | !await ApplyUploadAsync(model.LogoFile, "shops", nameof(model.LogoFile), url => shop.LogoUrl = url))
        {
            await images.DeleteIfUnusedAsync(shop.BannerUrl); await images.DeleteIfUnusedAsync(shop.LogoUrl);
            return View(model);
        }

        var names = model.SelectedSections.Select(n => n?.Trim() ?? "").Where(n => n.Length is > 0 and <= 60)
            .Distinct(StringComparer.OrdinalIgnoreCase).Take(12).ToList();
        for (var i = 0; i < names.Count; i++) shop.Sections.Add(new ShopSection { Name = names[i], SortOrder = i });

        await shops.AddAsync(shop);
        await shops.SaveChangesAsync();
        TempData["Success"] = $"Welcome to Ordella! {shop.Name} is ready. Add your first product, then publish your shop.";
        return RedirectToAction(nameof(Index));
    }

    // ---------- My Shop overview ----------
    public async Task<IActionResult> MyShop()
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        ViewBag.ProductCount = await products.CountAsync(p => p.ShopId == shop.Id);
        ViewBag.AvailableCount = await products.CountAsync(p => p.ShopId == shop.Id && p.IsAvailable);
        ViewBag.SectionCount = await sections.CountAsync(s => s.ShopId == shop.Id);
        return View(shop);
    }

    // Kept for backwards compatibility with D2–D4 links (/Dashboard/Shop).
    [HttpGet] public IActionResult Shop() => RedirectToAction(nameof(Settings));

    // ---------- Shop Settings ----------
    [HttpGet]
    public async Task<IActionResult> Settings()
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var model = ToSettings(shop);
        model.SectionColors = await SectionColorsAsync(shop.Id);
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(UploadRequestLimit)]
    public async Task<IActionResult> Settings(ShopSettingsViewModel model)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        model.CurrentBannerUrl = shop.BannerUrl; model.CurrentLogoUrl = shop.LogoUrl;
        // Section names always come from the database (only the colours are posted back).
        var mySections = await sections.Query().Where(s => s.ShopId == shop.Id).OrderBy(s => s.SortOrder).ThenBy(s => s.Name).ToListAsync();
        var posted = model.SectionColors.GroupBy(c => c.Id).ToDictionary(g => g.Key, g => g.First());
        model.SectionColors = mySections.Select(s => new SectionColorInput
        {
            Id = s.Id, Name = s.Name,
            TitleColor = posted.TryGetValue(s.Id, out var c) ? c.TitleColor : s.TitleColor,
            TextColor = posted.TryGetValue(s.Id, out var c2) ? c2.TextColor : s.TextColor
        }).ToList();
        if (ModelState.IsValid && await shops.AnyAsync(s => s.Slug == model.Slug && s.Id != shop.Id))
            ModelState.AddModelError(nameof(model.Slug), "This store link is already taken. Try another one.");
        if (!ModelState.IsValid) return View(model);

        string? newBanner = null, newLogo = null;
        var ok = await ApplyUploadAsync(model.BannerFile, "shops", nameof(model.BannerFile), url => newBanner = url)
               & await ApplyUploadAsync(model.LogoFile, "shops", nameof(model.LogoFile), url => newLogo = url);
        if (!ok)
        {
            await images.DeleteIfUnusedAsync(newBanner); await images.DeleteIfUnusedAsync(newLogo);
            return View(model);
        }

        var oldBanner = shop.BannerUrl; var oldLogo = shop.LogoUrl;
        if (newBanner is not null) shop.BannerUrl = newBanner; else if (model.RemoveBanner) shop.BannerUrl = null;
        if (newLogo is not null) shop.LogoUrl = newLogo; else if (model.RemoveLogo) shop.LogoUrl = null;
        shop.Name = model.Name.Trim();
        shop.Slug = model.Slug;
        shop.Tagline = model.Tagline?.Trim();
        shop.Description = model.Description?.Trim();
        shop.ContactEmail = model.ContactEmail?.Trim();
        shop.BusinessCategory = model.BusinessCategory;
        shop.Theme = model.Theme;
        shop.AccentColor = string.IsNullOrWhiteSpace(model.AccentColor) ? null : model.AccentColor.ToLowerInvariant();
        // Section font colours: only this shop's sections are touched (ids of other shops are ignored).
        foreach (var sec in mySections)
        {
            var input = model.SectionColors.First(c => c.Id == sec.Id);
            sec.TitleColor = NormaliseColor(input.TitleColor);
            sec.TextColor = NormaliseColor(input.TextColor);
        }
        await shops.SaveChangesAsync();   // one shared DbContext: saves the shop and its sections together

        if (oldBanner != shop.BannerUrl) await images.DeleteIfUnusedAsync(oldBanner);
        if (oldLogo != shop.LogoUrl) await images.DeleteIfUnusedAsync(oldLogo);
        cache.InvalidateStorefront(shop.Id);
        TempData["Success"] = "Shop settings saved.";
        return RedirectToAction(nameof(Settings));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TogglePublish(string? returnUrl = null)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        shop.IsPublished = !shop.IsPublished;
        await shops.SaveChangesAsync();
        cache.InvalidateStorefront(shop.Id);
        TempData["Success"] = shop.IsPublished ? "Your shop is live. Share your store link with customers." : "Your shop is now hidden from customers.";
        return LocalRedirectOr(returnUrl, nameof(MyShop));
    }

    private static ShopSettingsViewModel ToSettings(Shop s) => new()
    {
        Name = s.Name, Slug = s.Slug, Tagline = s.Tagline, Description = s.Description, ContactEmail = s.ContactEmail,
        BusinessCategory = s.BusinessCategory, Theme = s.Theme, AccentColor = s.AccentColor,
        CurrentBannerUrl = s.BannerUrl, CurrentLogoUrl = s.LogoUrl
    };

    private async Task<List<SectionColorInput>> SectionColorsAsync(int shopId) =>
        await sections.Query().AsNoTracking().Where(s => s.ShopId == shopId)
            .OrderBy(s => s.SortOrder).ThenBy(s => s.Name)
            .Select(s => new SectionColorInput { Id = s.Id, Name = s.Name, TitleColor = s.TitleColor, TextColor = s.TextColor })
            .ToListAsync();

    private static string? NormaliseColor(string? c) => string.IsNullOrWhiteSpace(c) ? null : c.Trim().ToLowerInvariant();

    /// <summary>Validates and stores an optional upload. Returns false (and adds a model error) if it is invalid.</summary>
    private async Task<bool> ApplyUploadAsync(IFormFile? file, string folder, string field, Action<string> onSaved)
    {
        if (file is null || file.Length == 0) return true;
        var result = await images.SaveAsync(file, folder);
        if (!result.Success) { ModelState.AddModelError(field, result.Error!); return false; }
        onSaved(result.Url!);
        return true;
    }
}
