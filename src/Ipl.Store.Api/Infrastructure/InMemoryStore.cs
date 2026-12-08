using System.Collections.Concurrent;

namespace Ipl.Store.Api;

public sealed class InMemoryStore : IStore
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Product> _products = new();
    private readonly Dictionary<string, Cart> _carts = new();
    private readonly Dictionary<string, Order> _orders = new();
    private readonly Dictionary<(string UserId, string RequestId), Cart> _cartIdempotency = new();
    private readonly Dictionary<(string UserId, string OrderId), Order> _checkoutIdempotency = new();
    private readonly List<AuditEntry> _audit = new();
    private static readonly string IstZoneId = OperatingSystem.IsWindows() ? "India Standard Time" : "Asia/Kolkata";

    public InMemoryStore()
    {
        var seed = new[]
        {
            new Product { Id="mi-jersey", Name="MI Jersey", Type="jersey", Franchise="Mumbai Indians", Description="Official Mumbai Indians jersey", Price=1999m, Stock=50, ETag="\"1\"", UpdatedAtUtc=DateTimeOffset.UtcNow },
            new Product { Id="csk-cap", Name="CSK Cap", Type="cap", Franchise="Chennai Super Kings", Description="Official Chennai Super Kings cap", Price=499m, Stock=100, ETag="\"1\"", UpdatedAtUtc=DateTimeOffset.UtcNow },
            new Product { Id="rcb-flag", Name="RCB Flag", Type="flag", Franchise="Royal Challengers Bengaluru", Description="Official RCB supporter flag", Price=799m, Stock=200, ETag="\"1\"", UpdatedAtUtc=DateTimeOffset.UtcNow },
            new Product { Id="kkr-photo", Name="KKR Signed Photograph", Type="signed photograph", Franchise="Kolkata Knight Riders", Description="Limited-edition signed KKR photograph", Price=4999m, Stock=2, ETag="\"1\"", UpdatedAtUtc=DateTimeOffset.UtcNow }
        };
        foreach (var product in seed) _products[product.Id] = product;
    }

    public PagedResult<Product> Search(string? name, string? type, string? franchise, int pageSize, string? continuationToken)
    {
        lock (_gate)
        {
            var items = _products.Values
                .Where(p => string.IsNullOrWhiteSpace(name) || p.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
                .Where(p => string.IsNullOrWhiteSpace(type) || p.Type.Equals(type, StringComparison.OrdinalIgnoreCase))
                .Where(p => string.IsNullOrWhiteSpace(franchise) || p.Franchise.Equals(franchise, StringComparison.OrdinalIgnoreCase))
                .OrderBy(p => p.Name, StringComparer.Ordinal)
                .ThenBy(p => p.Id, StringComparer.Ordinal)
                .ToList();
            var start = 0;
            if (!string.IsNullOrEmpty(continuationToken) && int.TryParse(continuationToken, out var offset)) start = offset;
            var page = items.Skip(start).Take(pageSize).ToList();
            var next = start + page.Count < items.Count ? (start + page.Count).ToString() : null;
            return new PagedResult<Product>(page, next);
        }
    }

    public Product GetProduct(string id)
    {
        lock (_gate)
        {
            if (!_products.TryGetValue(id, out var p)) throw new ApiException(404, "Product not found", $"Product '{id}' was not found.");
            return Clone(p);
        }
    }

    public Product UpdateProduct(string id, ProductUpdate update, string ifMatch, string changedBy)
    {
        lock (_gate)
        {
            if (!_products.TryGetValue(id, out var p)) throw new ApiException(404, "Product not found", $"Product '{id}' was not found.");
            if (!string.Equals(p.ETag, ifMatch, StringComparison.Ordinal)) throw new ApiException(412, "Precondition failed", "The product changed since it was read.", new Dictionary<string, object?> { ["currentETag"] = p.ETag });
            if (update.Price is not null)
            {
                if (update.Price < 0 || decimal.Round(update.Price.Value, 2) != update.Price) throw new ApiException(400, "Invalid price", "Price must be non-negative and have at most two decimal places.");
                AddAudit(p, "Price", p.Price.ToString("0.00"), update.Price.Value.ToString("0.00"), changedBy, update.Reason);
                p.Price = update.Price.Value;
            }
            if (update.Stock is not null)
            {
                if (update.Stock < 0) throw new ApiException(400, "Invalid stock", "Stock cannot be negative.");
                AddAudit(p, "Stock", p.Stock.ToString(), update.Stock.Value.ToString(), changedBy, update.Reason);
                p.Stock = update.Stock.Value;
            }
            p.ETag = $"\"{Guid.NewGuid():N}\"";
            p.UpdatedAtUtc = DateTimeOffset.UtcNow;
            return Clone(p);
        }
    }

    public Cart GetCart(string userId)
    {
        lock (_gate)
        {
            return CloneCart(RefreshCart(userId));
        }
    }

    public Cart ChangeCart(string userId, CartChange change)
    {
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(change.RequestId)) throw new ApiException(400, "Invalid request", "RequestId is required.");
            if (change.Quantity is < 1 or > 10) throw new ApiException(400, "Invalid quantity", "Quantity must be between 1 and 10.");
            var key = (userId, change.RequestId);
            if (_cartIdempotency.TryGetValue(key, out var original)) return CloneCart(original);
            if (!_products.TryGetValue(change.ProductId, out var product)) throw new ApiException(404, "Product not found", $"Product '{change.ProductId}' was not found.");
            if (change.Quantity > product.Stock) throw new ApiException(409, "Stock conflict", $"Only {product.Stock} units are available.", new Dictionary<string, object?> { ["productId"] = product.Id, ["availableStock"] = product.Stock });
            var cart = RefreshCart(userId);
            var line = cart.Lines.SingleOrNull(l => l.ProductId == product.Id);
            if (line is null) cart.Lines.Add(new CartLine { ProductId=product.Id, ProductName=product.Name, Quantity=change.Quantity, UnitPrice=product.Price });
            else
            {
                line.Quantity = change.Quantity;
                line.ProductName = product.Name;
            }
            RebuildWarnings(cart);
            _cartIdempotency[key] = CloneCart(cart);
            return CloneCart(cart);
        }
    }

    public Cart RemoveCartLine(string userId, string productId, string requestId)
    {
        lock (_gate)
        {
            var key = (userId, requestId);
            if (_cartIdempotency.TryGetValue(key, out var original)) return CloneCart(original);
            var cart = RefreshCart(userId);
            cart.Lines.RemoveAll(l => l.ProductId == productId);
            RebuildWarnings(cart);
            _cartIdempotency[key] = CloneCart(cart);
            return CloneCart(cart);
        }
    }

    public Order Checkout(string userId, CheckoutRequest request)
    {
        lock (_gate)
        {
            var checkoutKey = (userId, request.OrderId);
            if (_checkoutIdempotency.TryGetValue(checkoutKey, out var previous)) return CloneOrder(previous);
            if (string.IsNullOrWhiteSpace(request.OrderId)) throw new ApiException(400, "Invalid order", "OrderId is required.");
            var cart = RefreshCart(userId);
            if (cart.Lines.Count == 0) throw new ApiException(409, "Empty cart", "Add at least one product before checkout.");

            var failures = cart.Lines.Where(l => !_products.TryGetValue(l.ProductId, out var p) || l.Quantity > p.Stock)
                .Select(l => new { productId=l.ProductId, available=_products.TryGetValue(l.ProductId, out var p) ? p.Stock : 0 })
                .ToList();
            if (failures.Count > 0) throw new ApiException(409, "Checkout conflict", "One or more cart lines cannot be fulfilled.", new Dictionary<string, object?> { ["failedLines"] = failures });

            var changed = cart.Lines.Any(l => _products[l.ProductId].Price != l.UnitPrice);
            if (changed && !request.AcceptPriceAndStockChanges)
                throw new ApiException(409, "Price or stock changed", "Review the new cart total before checkout.");

            var orderLines = new List<OrderLine>();
            foreach (var line in cart.Lines)
            {
                var product = _products[line.ProductId];
                product.Stock -= line.Quantity;
                product.ETag = $"\"{Guid.NewGuid():N}\"";
                product.UpdatedAtUtc = DateTimeOffset.UtcNow;
                AddAudit(product, "Stock", (product.Stock + line.Quantity).ToString(), product.Stock.ToString(), userId, $"Order {request.OrderId}");
                orderLines.Add(new OrderLine { ProductId=line.ProductId, ProductName=product.Name, Quantity=line.Quantity, UnitPrice=product.Price });
            }
            var order = new Order { Id=request.OrderId, UserId=userId, Lines=orderLines, Total=orderLines.Sum(l => l.UnitPrice*l.Quantity), CreatedAtUtc=DateTimeOffset.UtcNow };
            _orders[$"{userId}:{order.Id}"] = order;
            _checkoutIdempotency[checkoutKey] = CloneOrder(order);
            cart.Lines.Clear();
            cart.Warnings.Clear();
            return CloneOrder(order);
        }
    }

    public PagedResult<Order> GetOrders(string userId, DateTimeOffset? from, DateTimeOffset? to, int pageSize, string? continuationToken)
    {
        lock (_gate)
        {
            var items = _orders.Values
                .Where(o => o.UserId == userId)
                .Where(o => !from.HasValue || o.CreatedAtUtc >= from.Value)
                .Where(o => !to.HasValue || o.CreatedAtUtc <= to.Value)
                .OrderByDescending(o => o.CreatedAtUtc)
                .ThenByDescending(o => o.Id, StringComparer.Ordinal)
                .ToList();
            var start = 0;
            if (!string.IsNullOrEmpty(continuationToken) && int.TryParse(continuationToken, out var offset)) start = offset;
            var page = items.Skip(start).Take(pageSize).ToList();
            var next = start + page.Count < items.Count ? (start + page.Count).ToString() : null;
            return new PagedResult<Order>(page.Select(CloneOrder).ToList(), next);
        }
    }

    private Cart RefreshCart(string userId)
    {
        if (!_carts.TryGetValue(userId, out var cart)) { cart = new Cart { UserId=userId }; _carts[userId] = cart; }
        foreach (var line in cart.Lines)
        {
            if (_products.TryGetValue(line.ProductId, out var product))
            {
                line.ProductName = product.Name;
            }
        }
        RebuildWarnings(cart);
        return cart;
    }

    private void RebuildWarnings(Cart cart)
    {
        cart.Warnings.Clear();
        foreach (var line in cart.Lines)
        {
            if (_products.TryGetValue(line.ProductId, out var product))
            {
                if (line.UnitPrice != product.Price)
                    cart.Warnings.Add(new CartWarning(product.Id, "Price changed", line.UnitPrice, product.Price));
                if (line.Quantity > product.Stock)
                    cart.Warnings.Add(new CartWarning(product.Id, $"Only {product.Stock} units are available", null, null));
            }
        }
    }

    private void AddAudit(Product p, string field, string oldValue, string newValue, string changedBy, string reason)
        => _audit.Add(new AuditEntry(Guid.NewGuid().ToString(), p.Id, field, oldValue, newValue, changedBy, DateTimeOffset.UtcNow, reason));

    private static Product Clone(Product p) => new() { Id=p.Id, Name=p.Name, Type=p.Type, Franchise=p.Franchise, Description=p.Description, Price=p.Price, Stock=p.Stock, ETag=p.ETag, UpdatedAtUtc=p.UpdatedAtUtc };
    private static CartLine Clone(CartLine l) => new() { ProductId=l.ProductId, ProductName=l.ProductName, Quantity=l.Quantity, UnitPrice=l.UnitPrice };
    private static Cart CloneCart(Cart c) => new() { UserId=c.UserId, Lines=c.Lines.Select(Clone).ToList(), Warnings=c.Warnings.Select(w => w with { }).ToList() };
    private static OrderLine Clone(OrderLine l) => new() { ProductId=l.ProductId, ProductName=l.ProductName, Quantity=l.Quantity, UnitPrice=l.UnitPrice };
    private static Order CloneOrder(Order o) => new() { Id=o.Id, UserId=o.UserId, Lines=o.Lines.Select(Clone).ToList(), Total=o.Total, CreatedAtUtc=o.CreatedAtUtc };
}

internal static class EnumerableExtensions
{
    public static T? SingleOrNull<T>(this IEnumerable<T> source, Func<T, bool> predicate) => source.Where(predicate).Cast<T?>().SingleOrDefault();
}
