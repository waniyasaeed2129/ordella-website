using Ordella_deliverable2.Models;

namespace Ordella_deliverable2.Services;

public sealed record NicheInfo(BusinessCategory Category, string Title, string Description, string Image, StorefrontTheme DefaultTheme, string[] SuggestedSections);

public sealed record ThemeInfo(StorefrontTheme Theme, string Name, string Description, string Partial, string CssClass);

/// <summary>Seller business categories, their suggested sections and the storefront templates.</summary>
public static class NicheCatalog
{
    public static readonly IReadOnlyList<NicheInfo> Niches = new[]
    {
        new NicheInfo(BusinessCategory.CookingBaking, "Cooking & Baking",
            "Home bakers, cake studios, home chefs and dessert makers.",
            "/images/niche-baking.svg", StorefrontTheme.Bakery,
            new[] { "Cakes", "Cupcakes", "Cookies", "Brownies", "Desserts", "Custom Orders" }),
        new NicheInfo(BusinessCategory.CraftsPainting, "Crafts & Painting",
            "Painters, crochet artists, gift makers and decor studios.",
            "/images/niche-crafts.svg", StorefrontTheme.Atelier,
            new[] { "Paintings", "Crochet", "Handmade Gifts", "Decorations", "Custom Artwork" }),
        new NicheInfo(BusinessCategory.ClothingShoes, "Clothing & Shoes",
            "Clothing labels, boutiques, shoe and accessory sellers.",
            "/images/niche-clothing.svg", StorefrontTheme.Editorial,
            new[] { "Men's Clothing", "Women's Clothing", "Shoes", "Accessories", "Collections" }),
        new NicheInfo(BusinessCategory.Other, "Other",
            "Anything else you make or sell — a clean, configurable storefront.",
            "/images/niche-other.svg", StorefrontTheme.Classic,
            new[] { "Featured", "Best Sellers", "New Arrivals" })
    };

    public static readonly IReadOnlyList<ThemeInfo> Themes = new[]
    {
        new ThemeInfo(StorefrontTheme.Bakery, "Patisserie", "Warm cream, caramel and blush with large food photography and section pills.", "Themes/_Bakery", "theme-bakery"),
        new ThemeInfo(StorefrontTheme.Atelier, "Atelier", "Earthy sage and beige gallery with framed artworks and a section index.", "Themes/_Atelier", "theme-atelier"),
        new ThemeInfo(StorefrontTheme.Editorial, "Editorial", "Black-and-white fashion lookbook with tall product photography.", "Themes/_Editorial", "theme-editorial"),
        new ThemeInfo(StorefrontTheme.Classic, "Classic", "Neutral, minimal layout with a configurable accent colour.", "Themes/_Classic", "theme-classic")
    };

    public static NicheInfo For(BusinessCategory c) => Niches.First(n => n.Category == c);
    public static ThemeInfo For(StorefrontTheme t) => Themes.First(x => x.Theme == t);
}
