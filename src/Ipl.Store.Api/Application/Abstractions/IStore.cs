namespace Ipl.Store.Api;

public interface IStore
{
    PagedResult<Product> Search(string? name, string? type, string? franchise, int pageSize, string? continuationToken);
    Product GetProduct(string id);
    Product UpdateProduct(string id, ProductUpdate update, string ifMatch, string changedBy);
    Cart GetCart(string userId);
    Cart ChangeCart(string userId, CartChange change);
    Cart RemoveCartLine(string userId, string productId, string requestId);
    Order Checkout(string userId, CheckoutRequest request);
    PagedResult<Order> GetOrders(string userId, DateTimeOffset? from, DateTimeOffset? to, int pageSize, string? continuationToken);
}
