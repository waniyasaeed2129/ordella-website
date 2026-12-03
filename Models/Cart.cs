namespace Ordella_deliverable2.Models;

/// <summary>Deliverable 4 — shopping cart kept in the user's ASP.NET Core session.</summary>
public class Cart
{
    public int ShopId { get; set; }
    public string? ShopSlug { get; set; }
    public string? ShopName { get; set; }
    public List<CartItem> Items { get; set; } = new();
    public int Count => Items.Sum(i => i.Quantity);
    public decimal Total => Items.Sum(i => i.LineTotal);
    public bool IsEmpty => Items.Count == 0;
}

public class CartItem
{
    public int ProductId { get; set; }
    public string Name { get; set; } = "";
    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal => UnitPrice * Quantity;
}

/// <summary>Figures shown by the SalesSummary view component (cached in memory per shop).</summary>
public class SalesSummary
{
    public int TotalOrders { get; set; }
    public int NewOrders { get; set; }
    public int PendingOrders { get; set; }
    public int FulfilledOrders { get; set; }
    public int CancelledOrders { get; set; }
    public decimal Revenue { get; set; }
    public List<TopProduct> TopProducts { get; set; } = new();
    public DateTime GeneratedAt { get; set; }
}
