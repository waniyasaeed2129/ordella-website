using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;

namespace Ordella_deliverable2.Models;

public class CustomerOrder
{
    public int Id { get; set; }
    /// <summary>Human-friendly reference. NOT an authorisation secret.</summary>
    [Required] public string OrderNumber { get; set; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(4));
    [Required, StringLength(100)] public string CustomerName { get; set; } = "";
    [Required, EmailAddress] public string CustomerEmail { get; set; } = "";
    [Required, StringLength(30)] public string CustomerPhone { get; set; } = "";
    /// <summary>Nullable so historical orders (placed before delivery details existed) stay valid.</summary>
    [StringLength(300)] public string? DeliveryAddress { get; set; }
    [StringLength(500)] public string? Notes { get; set; }
    [Required] public string Status { get; set; } = OrderStatus.Received;
    public decimal Total { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    /// <summary>SHA-256 (hex) of the guest access token. The raw token is never stored.</summary>
    [StringLength(64)] public string? GuestAccessTokenHash { get; set; }
    public DateTime? GuestAccessExpiresAt { get; set; }

    public int ShopId { get; set; }
    public Shop? Shop { get; set; }
    public List<OrderItem> Items { get; set; } = new();
    public List<OrderStatusEvent> StatusEvents { get; set; } = new();
}

/// <summary>Status history for the tracking timeline and seller notifications feed.</summary>
public class OrderStatusEvent
{
    public int Id { get; set; }
    public int OrderId { get; set; }
    public CustomerOrder? Order { get; set; }
    [Required, StringLength(30)] public string Status { get; set; } = OrderStatus.Received;
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;
}

/// <summary>All order statuses. "Delivered" added in this release; older values are kept for historical orders.</summary>
public static class OrderStatus
{
    public const string Received = "Received";
    public const string Confirmed = "Confirmed";
    public const string InProgress = "In Progress";
    public const string Ready = "Ready";
    public const string Delivered = "Delivered";
    public const string Completed = "Completed";
    public const string Cancelled = "Cancelled";

    public static readonly string[] All = { Received, Confirmed, InProgress, Ready, Delivered, Completed, Cancelled };
    /// <summary>Normal progression shown on the customer timeline.</summary>
    public static readonly string[] Timeline = { Received, Confirmed, InProgress, Ready, Delivered, Completed };
    public static readonly string[] Pending = { Received, Confirmed, InProgress, Ready };
    public static readonly string[] Fulfilled = { Delivered, Completed };
    /// <summary>Once an order reaches one of these it can no longer change.</summary>
    public static readonly string[] Final = { Completed, Cancelled };

    public static bool IsValid(string? status) => status is not null && All.Contains(status);

    public static string BadgeClass(string status) => status switch
    {
        Received => "status-received",
        Confirmed or InProgress or Ready => "status-progress",
        Delivered => "status-delivered",
        Completed => "status-completed",
        Cancelled => "status-cancelled",
        _ => "status-progress"
    };
}
