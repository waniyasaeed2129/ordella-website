namespace Ordella_deliverable2.Services;

/// <summary>Central list of IMemoryCache keys. Every shop-specific key contains the shop's numeric id,
/// so one seller's cached data can never be served for another seller.</summary>
public static class CacheKeys
{
    public static string Storefront(int shopId) => $"storefront:{shopId}";
    public static string SalesSummary(int shopId) => $"sales-summary:{shopId}";
    public static string NewOrderCount(int shopId) => $"new-orders:{shopId}";
    public const string Showcase = "home:showcase";
}
