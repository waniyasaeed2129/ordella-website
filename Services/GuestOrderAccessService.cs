using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Ordella_deliverable2.Models;
using Ordella_deliverable2.Repositories.Interfaces;

namespace Ordella_deliverable2.Services;

public sealed record GuestOrder(CustomerOrder Order, string Token);

public interface IGuestOrderAccessService
{
    /// <summary>Creates a new random token, stores its hash + expiry on the order and returns the raw token.</summary>
    string IssueToken(CustomerOrder order);
    void Remember(int shopId, string token);
    Task<IReadOnlyList<GuestOrder>> GetAccessibleOrdersAsync(int shopId);
    Task<GuestOrder?> FindAccessibleOrderAsync(int shopId, string orderNumber);
    Task<CustomerOrder?> FindByTokenAsync(int shopId, string token);
    TimeSpan Lifetime { get; }
}

/// <summary>
/// Account-free, secure guest access to orders.
/// * Each order gets a 256-bit random token (RandomNumberGenerator). Only its SHA-256 hash is stored.
/// * The browser keeps the raw tokens for one storefront in a persistent HttpOnly cookie
///   ".Ordella.Orders.{shopId}" (Path=/shop, SameSite=Lax, Secure on HTTPS), so history survives
///   refresh, Back and closing the browser. The cookie and the DB expiry slide forward on use.
/// * Order numbers and database ids are never used for authorisation.
/// * Tokens are never logged.
/// </summary>
public sealed partial class GuestOrderAccessService(
    IHttpContextAccessor accessor,
    IRepository<CustomerOrder> orders,
    IConfiguration config) : IGuestOrderAccessService
{
    private const int MaxTokensPerShop = 40;
    public TimeSpan Lifetime => TimeSpan.FromDays(config.GetValue<int?>("GuestOrders:AccessDays") ?? 180);

    [GeneratedRegex("^[A-Za-z0-9_-]{43}$")] private static partial Regex TokenFormat();

    public static bool IsWellFormed(string? token) => token is not null && TokenFormat().IsMatch(token);

    public static string Hash(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.ASCII.GetBytes(token))).ToLowerInvariant();

    public static string CookieName(int shopId) => $".Ordella.Orders.{shopId}";

    public string IssueToken(CustomerOrder order)
    {
        var token = Base64Url(RandomNumberGenerator.GetBytes(32));
        order.GuestAccessTokenHash = Hash(token);
        order.GuestAccessExpiresAt = DateTime.UtcNow.Add(Lifetime);
        return token;
    }

    public void Remember(int shopId, string token)
    {
        if (!IsWellFormed(token)) return;
        WriteTokens(shopId, new[] { token }.Concat(ReadTokens(shopId)));
    }

    public async Task<IReadOnlyList<GuestOrder>> GetAccessibleOrdersAsync(int shopId)
    {
        var tokens = ReadTokens(shopId);
        if (tokens.Count == 0) return Array.Empty<GuestOrder>();
        var byHash = tokens.ToDictionary(Hash, t => t);
        var hashes = byHash.Keys.ToList();
        var now = DateTime.UtcNow;

        var found = await orders.Query()
            .Include(o => o.Items).Include(o => o.StatusEvents)
            .Where(o => o.ShopId == shopId && o.GuestAccessTokenHash != null && hashes.Contains(o.GuestAccessTokenHash)
                        && o.GuestAccessExpiresAt != null && o.GuestAccessExpiresAt > now)
            .OrderByDescending(o => o.CreatedAt)
            .ToListAsync();

        // Sliding renewal: extend expiry (at most once a week per order) and drop invalid/expired tokens from the cookie.
        var renewTo = now.Add(Lifetime);
        var changed = false;
        foreach (var o in found.Where(o => o.GuestAccessExpiresAt < renewTo.AddDays(-7)))
        {
            o.GuestAccessExpiresAt = renewTo;
            changed = true;
        }
        if (changed) await orders.SaveChangesAsync();
        WriteTokens(shopId, found.Select(o => byHash[o.GuestAccessTokenHash!]));

        return found.Select(o => new GuestOrder(o, byHash[o.GuestAccessTokenHash!])).ToList();
    }

    public async Task<GuestOrder?> FindAccessibleOrderAsync(int shopId, string orderNumber) =>
        (await GetAccessibleOrdersAsync(shopId)).FirstOrDefault(g => string.Equals(g.Order.OrderNumber, orderNumber, StringComparison.OrdinalIgnoreCase));

    public async Task<CustomerOrder?> FindByTokenAsync(int shopId, string token)
    {
        if (!IsWellFormed(token)) return null;
        var hash = Hash(token);
        var now = DateTime.UtcNow;
        return await orders.FirstOrDefaultAsync(o => o.ShopId == shopId && o.GuestAccessTokenHash == hash && o.GuestAccessExpiresAt > now);
    }

    private HttpContext Http => accessor.HttpContext ?? throw new InvalidOperationException("No HTTP context.");

    private List<string> ReadTokens(int shopId)
    {
        var raw = Http.Request.Cookies[CookieName(shopId)];
        if (string.IsNullOrEmpty(raw)) return new();
        return raw.Split('.', StringSplitOptions.RemoveEmptyEntries).Where(IsWellFormed).Distinct().Take(MaxTokensPerShop).ToList();
    }

    private void WriteTokens(int shopId, IEnumerable<string> tokens)
    {
        var list = tokens.Where(IsWellFormed).Distinct().Take(MaxTokensPerShop).ToList();
        var name = CookieName(shopId);
        var options = new CookieOptions
        {
            HttpOnly = true,
            IsEssential = true,
            SameSite = SameSiteMode.Lax,
            Path = "/shop",
            Secure = Http.Request.IsHttps || config.GetValue<bool>("GuestOrders:AlwaysSecureCookie"),
            Expires = DateTimeOffset.UtcNow.Add(Lifetime)
        };
        if (list.Count == 0) { Http.Response.Cookies.Delete(name, options); return; }
        Http.Response.Cookies.Append(name, string.Join('.', list), options);
    }

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
