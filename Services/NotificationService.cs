using Microsoft.AspNetCore.SignalR;
using Ordella_deliverable2.Hubs;
using Ordella_deliverable2.Models;

namespace Ordella_deliverable2.Services;

public interface INotificationService
{
    Task OrderPlacedAsync(string sellerId, CustomerOrder order);
    Task OrderStatusChangedAsync(string sellerId, CustomerOrder order);
}

/// <summary>Sends real-time messages through IHubContext. Payloads only go to the owning seller
/// or to the verified order group, never to all clients.</summary>
public class SignalRNotificationService(IHubContext<NotificationHub> hub, IStoreClock clock, ILogger<SignalRNotificationService> logger) : INotificationService
{
    public async Task OrderPlacedAsync(string sellerId, CustomerOrder order)
    {
        try
        {
            await hub.Clients.User(sellerId).SendAsync("orderPlaced", new
            {
                order.Id,
                order.OrderNumber,
                order.CustomerName,
                order.Total,
                ItemCount = order.Items.Sum(i => i.Quantity),
                CreatedAt = clock.ToLocal(order.CreatedAt).ToString("dd MMM yyyy, h:mm tt")
            });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not send orderPlaced notification for order {OrderId}", order.Id);
        }
    }

    public async Task OrderStatusChangedAsync(string sellerId, CustomerOrder order)
    {
        try
        {
            var changedAt = clock.ToLocal(order.UpdatedAt ?? DateTime.UtcNow).ToString("dd MMM yyyy, h:mm tt");
            // Customer's private group: only status information, no personal data.
            await hub.Clients.Group(NotificationHub.OrderGroup(order.Id))
                .SendAsync("orderStatusChanged", new { order.OrderNumber, order.Status, ChangedAt = changedAt });
            // The seller's other open tabs.
            await hub.Clients.User(sellerId).SendAsync("sellerOrderUpdated", new { order.Id, order.OrderNumber, order.Status });
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Could not send status notification for order {OrderId}", order.Id);
        }
    }
}
