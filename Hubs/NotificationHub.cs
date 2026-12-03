using Microsoft.AspNetCore.SignalR;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;
using Ordella_deliverable2.Services;

namespace Ordella_deliverable2.Hubs;

/// <summary>
/// SignalR hub mapped at /hubs/notifications.
/// * Sellers: addressed with Clients.User(ownerId) (Identity NameIdentifier claim) — each seller only
///   receives notifications for their own shop.
/// * Guest customers: call TrackOrder(token) with their secret order token. The hub verifies the token
///   hash against the database and only then adds the connection to that order's private group
///   "order-{id}". Order numbers alone can no longer be used to subscribe.
/// </summary>
public class NotificationHub(IRepository<CustomerOrder> orders) : Hub
{
    public static string OrderGroup(int orderId) => $"order-{orderId}";

    public async Task<string> TrackOrder(string token)
    {
        if (!GuestOrderAccessService.IsWellFormed(token)) throw new HubException("Order not found.");
        var hash = GuestOrderAccessService.Hash(token);
        var now = DateTime.UtcNow;
        var order = await orders.FirstOrDefaultAsync(o => o.GuestAccessTokenHash == hash && o.GuestAccessExpiresAt > now);
        if (order is null) throw new HubException("Order not found.");
        await Groups.AddToGroupAsync(Context.ConnectionId, OrderGroup(order.Id));
        return order.Status;
    }
}
