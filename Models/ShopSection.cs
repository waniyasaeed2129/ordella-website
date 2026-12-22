using System.ComponentModel.DataAnnotations;

namespace Ordella_deliverable2.Models;

/// <summary>A seller-defined storefront section (e.g. "Cupcakes"). Always belongs to exactly one shop.</summary>
public class ShopSection
{
    public int Id { get; set; }
    public int ShopId { get; set; }
    public Shop? Shop { get; set; }
    [Required, StringLength(60)] public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsVisible { get; set; } = true;
    /// <summary>Optional font colour (#RRGGBB) for this section's heading on the storefront. Null = template default.</summary>
    [StringLength(7)] public string? TitleColor { get; set; }
    /// <summary>Optional font colour (#RRGGBB) for the product names, descriptions and prices inside this section.</summary>
    [StringLength(7)] public string? TextColor { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<Product> Products { get; set; } = new();
}
