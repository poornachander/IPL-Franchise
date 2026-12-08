namespace Ipl.Store.Api;

public sealed class Product
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Type { get; set; } = "";
    public string Franchise { get; set; } = "";
    public string Description { get; set; } = "";
    public decimal Price { get; set; }
    public int Stock { get; set; }
    public string ETag { get; set; } = "\"1\"";
    public DateTimeOffset UpdatedAtUtc { get; set; }
    public bool InStock => Stock > 0;
}

public sealed class ProductUpdate
{
    public decimal? Price { get; init; }
    public int? Stock { get; init; }
    public string Reason { get; init; } = "Manual adjustment";
}

public sealed class CartLine
{
    public string ProductId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public decimal UnitPrice { get; set; }
}

public sealed class Cart
{
    public string UserId { get; set; } = "";
    public List<CartLine> Lines { get; set; } = [];
    public List<CartWarning> Warnings { get; set; } = [];
}

public sealed record CartWarning(string ProductId, string Message, decimal? PreviousPrice, decimal? NewPrice);

public sealed class CartChange
{
    public string RequestId { get; init; } = "";
    public string ProductId { get; init; } = "";
    public int Quantity { get; init; } = 1;
}

public sealed class Order
{
    public string Id { get; set; } = "";
    public string UserId { get; set; } = "";
    public List<OrderLine> Lines { get; set; } = [];
    public decimal Total { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; }
}

public sealed class OrderLine
{
    public string ProductId { get; init; } = "";
    public string ProductName { get; init; } = "";
    public int Quantity { get; init; }
    public decimal UnitPrice { get; init; }
}

public sealed record AuditEntry(string Id, string ProductId, string Field, string OldValue, string NewValue,
    string ChangedBy, DateTimeOffset ChangedAtUtc, string Reason);

public sealed record PagedResult<T>(IReadOnlyList<T> Items, string? ContinuationToken);
public sealed record CheckoutRequest(string OrderId, bool AcceptPriceAndStockChanges);
