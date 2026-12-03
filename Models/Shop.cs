using System.ComponentModel.DataAnnotations;

namespace Ordella_deliverable2.Models;

public class Shop
{
    public int Id { get; set; }
    [Required, StringLength(80)] public string Name { get; set; } = "";
    [Required, StringLength(80)] public string Slug { get; set; } = "";
    [StringLength(500)] public string? Description { get; set; }
    [StringLength(120)] public string? Tagline { get; set; }
    [StringLength(120), EmailAddress] public string? ContactEmail { get; set; }

    /// <summary>Relative path of an uploaded banner (e.g. /uploads/shops/abc.jpg). Older rows may hold an absolute URL.</summary>
    [StringLength(300)] public string? BannerUrl { get; set; }
    [StringLength(300)] public string? LogoUrl { get; set; }

    /// <summary>Chosen during seller onboarding.</summary>
    public BusinessCategory BusinessCategory { get; set; } = BusinessCategory.Other;
    /// <summary>Storefront template; defaults from the category, can be changed later in Shop Settings.</summary>
    public StorefrontTheme Theme { get; set; } = StorefrontTheme.Classic;
    /// <summary>Optional accent colour (#RRGGBB) used by the configurable Classic template.</summary>
    [StringLength(7)] public string? AccentColor { get; set; }

    [Required] public string OwnerId { get; set; } = "";
    public bool IsPublished { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Product> Products { get; set; } = new();
    public List<ShopSection> Sections { get; set; } = new();
}

public enum BusinessCategory { Other = 0, CookingBaking = 1, CraftsPainting = 2, ClothingShoes = 3 }

public enum StorefrontTheme { Classic = 0, Bakery = 1, Atelier = 2, Editorial = 3 }
