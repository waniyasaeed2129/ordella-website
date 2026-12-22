namespace Ordella_deliverable2.Models;

// Read-only snapshots used by the public storefront. These (not EF entities) are what the
// in-memory cache holds, so cached data can never be accidentally modified or tracked.

public sealed record StoreProduct(int Id, string Name, string? Description, decimal Price, string? ImageUrl, int? SectionId, string? SectionName);

public sealed record StoreSection(int Id, string Name, IReadOnlyList<StoreProduct> Products, string? TitleColor = null, string? TextColor = null)
{
    /// <summary>CSS classes that switch on the seller's own section font colours (see storefront.css).</summary>
    public string ColorClasses => (TitleColor is null ? "" : " has-title-color") + (TextColor is null ? "" : " has-text-color");

    /// <summary>Inline CSS variables with the colours. Values are validated #RRGGBB strings, so they are safe in a style attribute.</summary>
    public string? ColorStyle => TitleColor is null && TextColor is null ? null
        : (TitleColor is null ? "" : $"--sec-title:{TitleColor};") + (TextColor is null ? "" : $"--sec-text:{TextColor};");
}

public sealed class Storefront
{
    public int Id { get; init; }
    public string Name { get; init; } = "";
    public string Slug { get; init; } = "";
    public string? Tagline { get; init; }
    public string? Description { get; init; }
    public string? ContactEmail { get; init; }
    public string? BannerUrl { get; init; }
    public string? LogoUrl { get; init; }
    public string? AccentColor { get; init; }
    public BusinessCategory Category { get; init; }
    public StorefrontTheme Theme { get; init; }
    public string OwnerId { get; init; } = "";
    public bool IsPublished { get; init; }
    /// <summary>Visible sections that contain at least one available product, in seller-defined order.</summary>
    public IReadOnlyList<StoreSection> Sections { get; init; } = Array.Empty<StoreSection>();
    /// <summary>Available products that are not assigned to a section.</summary>
    public IReadOnlyList<StoreProduct> Unsectioned { get; init; } = Array.Empty<StoreProduct>();

    public IEnumerable<StoreProduct> AllProducts => Sections.SelectMany(s => s.Products).Concat(Unsectioned);
    public int ProductCount => AllProducts.Count();
    public StoreProduct? FindProduct(int id) => AllProducts.FirstOrDefault(p => p.Id == id);
}

/// <summary>Shared view model for storefront pages (layout branding + page content).</summary>
public sealed class StorefrontPageViewModel
{
    public required Storefront Store { get; init; }
    public int? ActiveSectionId { get; init; }
    public bool IsOwnerPreview { get; init; }
    public IEnumerable<StoreSection> FilteredSections =>
        ActiveSectionId is null ? Store.Sections : Store.Sections.Where(s => s.Id == ActiveSectionId);
    public bool ShowUnsectioned => ActiveSectionId is null && Store.Unsectioned.Count > 0;

    /// <summary>Product groups to render: the (filtered) sections, then unsectioned products under a template-specific title.</summary>
    public IEnumerable<StoreSection> Groups(string moreTitle, string onlyTitle)
    {
        foreach (var s in FilteredSections) yield return s;
        if (ShowUnsectioned) yield return new StoreSection(0, Store.Sections.Count > 0 ? moreTitle : onlyTitle, Store.Unsectioned);
    }
}

public sealed record ShowcaseShop(string Name, string Slug, string? Tagline, string? BannerUrl, string? CoverImage, BusinessCategory Category, int ProductCount);

public sealed record TopProduct(string Name, int Quantity);
