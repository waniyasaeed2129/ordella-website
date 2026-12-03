using Ordella_deliverable2.Models;

namespace Ordella_deliverable2.Services;

public interface ICartService
{
    Cart Get(int shopId);
    bool Add(StoreProduct product, Storefront store, int quantity);
    void SetQuantity(int shopId, int productId, int quantity);
    void Remove(int shopId, int productId);
    void Clear(int shopId);
}

/// <summary>
/// Sessions. Each storefront has its own cart in the server-side session (key "Ordella.Cart.{shopId}").
/// The cart is temporary shopping state only — placed orders are stored in SQL Server, never in the session.
/// </summary>
public class SessionCartService(IHttpContextAccessor accessor) : ICartService
{
    public const int MaxQuantityPerItem = 50;
    public static string SessionKey(int shopId) => $"Ordella.Cart.{shopId}";

    private ISession Session => accessor.HttpContext?.Session
        ?? throw new InvalidOperationException("Session is not available.");

    public Cart Get(int shopId) => Session.GetObject<Cart>(SessionKey(shopId)) ?? new Cart { ShopId = shopId };

    public bool Add(StoreProduct product, Storefront store, int quantity)
    {
        if (quantity < 1) return false;
        var cart = Get(store.Id);
        cart.ShopId = store.Id; cart.ShopSlug = store.Slug; cart.ShopName = store.Name;
        var line = cart.Items.FirstOrDefault(i => i.ProductId == product.Id);
        if (line is null)
            cart.Items.Add(new CartItem { ProductId = product.Id, Name = product.Name, UnitPrice = product.Price, Quantity = Math.Min(quantity, MaxQuantityPerItem) });
        else
        {
            line.Quantity = Math.Min(line.Quantity + quantity, MaxQuantityPerItem);
            line.UnitPrice = product.Price; line.Name = product.Name;
        }
        Save(cart);
        return true;
    }

    public void SetQuantity(int shopId, int productId, int quantity)
    {
        var cart = Get(shopId);
        var line = cart.Items.FirstOrDefault(i => i.ProductId == productId);
        if (line is null) return;
        if (quantity < 1) cart.Items.Remove(line);
        else line.Quantity = Math.Min(quantity, MaxQuantityPerItem);
        Save(cart);
    }

    public void Remove(int shopId, int productId) => SetQuantity(shopId, productId, 0);

    public void Clear(int shopId) => Session.Remove(SessionKey(shopId));

    private void Save(Cart cart)
    {
        if (cart.IsEmpty) Session.Remove(SessionKey(cart.ShopId));
        else Session.SetObject(SessionKey(cart.ShopId), cart);
    }
}
