using System.ComponentModel.DataAnnotations;

namespace Ordella_deliverable2.Models;

public class Product
{
    public int Id { get; set; }
    [Required, StringLength(100)] public string Name { get; set; } = "";
    [StringLength(600)] public string? Description { get; set; }
    [Range(0.01, 10000000)] public decimal Price { get; set; }
    /// <summary>Relative path of the uploaded image (/uploads/products/...). Older rows may hold an absolute URL.</summary>
    [StringLength(300)] public string? ImageUrl { get; set; }
    /// <summary>Legacy free-text category (D2–D4). Kept for compatibility; sections replace it.</summary>
    [StringLength(60)] public string? Category { get; set; }
    public bool IsAvailable { get; set; } = true;
    public int ShopId { get; set; }
    public Shop? Shop { get; set; }
    public int? SectionId { get; set; }
    public ShopSection? Section { get; set; }
}
