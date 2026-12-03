using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;

namespace Ordella_deliverable2.Controllers;

public partial class DashboardController
{
    public static readonly string[] Statuses = OrderStatus.All;

    public async Task<IActionResult> Orders(string? status = null)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var mine = orders.Query().AsNoTracking().Where(o => o.ShopId == shop.Id);
        var counts = await mine.GroupBy(o => o.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        if (status == "pending") mine = mine.Where(o => OrderStatus.Pending.Contains(o.Status));
        else if (OrderStatus.IsValid(status)) mine = mine.Where(o => o.Status == status);
        else status = null;
        return View(new OrderListViewModel
        {
            Orders = await mine.Include(o => o.Items).OrderByDescending(o => o.CreatedAt).Take(200).ToListAsync(),
            StatusFilter = status,
            Counts = counts
        });
    }

    public async Task<IActionResult> OrderDetails(int id)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var order = await orders.Query().AsNoTracking().Include(o => o.Items).Include(o => o.StatusEvents)
            .FirstOrDefaultAsync(o => o.Id == id && o.ShopId == shop.Id);
        return order is null ? NotFound() : View(order);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(int id, string status, string? returnUrl = null)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var order = await orders.FirstOrDefaultAsync(o => o.Id == id && o.ShopId == shop.Id);
        if (order is null) return NotFound();

        if (!OrderStatus.IsValid(status))
            TempData["Error"] = "That is not a valid order status.";
        else if (OrderStatus.Final.Contains(order.Status))
            TempData["Error"] = $"Order #{order.OrderNumber} is already {order.Status.ToLowerInvariant()} and can no longer be changed.";
        else if (order.Status == status)
            TempData["Info"] = $"Order #{order.OrderNumber} is already {status}.";
        else
        {
            order.Status = status;
            order.UpdatedAt = DateTime.UtcNow;
            await statusEvents.AddAsync(new OrderStatusEvent { OrderId = order.Id, Status = status, ChangedAt = order.UpdatedAt.Value });
            await orders.SaveChangesAsync();   // shared DbContext: saves the order and its new status event
            cache.InvalidateOrders(shop.Id);
            await notifications.OrderStatusChangedAsync(Owner, order);
            TempData["Success"] = $"Order #{order.OrderNumber} marked as {status}.";
        }
        return LocalRedirectOr(returnUrl, nameof(Orders));
    }

    /// <summary>Calendar of orders grouped by their CreatedAt day in the business time zone.</summary>
    public async Task<IActionResult> Calendar(int? year = null, int? month = null, string? date = null)
    {
        var shop = await MyShopAsync();
        if (shop is null) return RedirectToAction(nameof(Onboarding));
        var today = DateOnly.FromDateTime(clock.LocalNow);
        DateOnly? selected = DateOnly.TryParseExact(date, "yyyy-MM-dd", out var d) ? d : null;
        var y = selected?.Year ?? year ?? today.Year;
        var m = selected?.Month ?? month ?? today.Month;
        if (y is < 2000 or > 2100 || m is < 1 or > 12) { y = today.Year; m = today.Month; }

        var monthStartLocal = new DateTime(y, m, 1);
        var fromUtc = clock.ToUtc(monthStartLocal);
        var toUtc = clock.ToUtc(monthStartLocal.AddMonths(1));
        var monthOrders = await orders.Query().AsNoTracking()
            .Where(o => o.ShopId == shop.Id && o.CreatedAt >= fromUtc && o.CreatedAt < toUtc)
            .Select(o => new { o.CreatedAt, o.Total, o.Status }).ToListAsync();
        var perDay = monthOrders.GroupBy(o => DateOnly.FromDateTime(clock.ToLocal(o.CreatedAt))).ToDictionary(g => g.Key, g => g.Count());

        if (selected is null || selected.Value.Year != y || selected.Value.Month != m)
            selected = (today.Year == y && today.Month == m) ? today : perDay.Count > 0 ? perDay.Keys.Max() : null;

        var model = new CalendarViewModel
        {
            Year = y, Month = m, SelectedDate = selected,
            MonthOrderCount = monthOrders.Count,
            MonthRevenue = monthOrders.Where(o => o.Status != OrderStatus.Cancelled).Sum(o => o.Total),
            TimeZoneName = clock.Zone.Id
        };
        var first = DateOnly.FromDateTime(monthStartLocal);
        var gridStart = first.AddDays(-(((int)first.DayOfWeek + 6) % 7)); // weeks start on Monday
        var gridEnd = first.AddMonths(1).AddDays(-1);
        gridEnd = gridEnd.AddDays((7 - ((int)gridEnd.DayOfWeek + 6) % 7 - 1) % 7);
        for (var day = gridStart; day <= gridEnd; day = day.AddDays(1))
            model.Days.Add(new CalendarDay
            {
                Date = day, InMonth = day.Month == m, IsToday = day == today, IsSelected = day == selected,
                OrderCount = day.Month == m && perDay.TryGetValue(day, out var c) ? c : 0
            });

        if (selected is not null)
        {
            var dayStart = clock.ToUtc(selected.Value.ToDateTime(TimeOnly.MinValue));
            var dayEnd = clock.ToUtc(selected.Value.AddDays(1).ToDateTime(TimeOnly.MinValue));
            model.SelectedOrders = await orders.Query().AsNoTracking().Include(o => o.Items)
                .Where(o => o.ShopId == shop.Id && o.CreatedAt >= dayStart && o.CreatedAt < dayEnd)
                .OrderByDescending(o => o.CreatedAt).ToListAsync();
        }
        return View(model);
    }
}
