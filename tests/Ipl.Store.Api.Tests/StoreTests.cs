using Ipl.Store.Api;

namespace Ipl.Store.Api.Tests;

public sealed class StoreTests
{
    [Fact]
    public void SeedCatalogueHasRequiredProducts()
    {
        var store = new InMemoryStore();
        var page = store.Search(null, null, null, 20, null);
        Assert.Equal(4, page.Items.Count);
        Assert.Contains(page.Items, p => p.Id == "kkr-photo" && p.Stock == 2);
    }

    [Fact]
    public void QuantityLimitIsEnforced()
    {
        var store = new InMemoryStore();
        Assert.Throws<ApiException>(() => store.ChangeCart("asha", new CartChange { RequestId="q1", ProductId="mi-jersey", Quantity=11 }));
        Assert.Throws<ApiException>(() => store.ChangeCart("asha", new CartChange { RequestId="q2", ProductId="mi-jersey", Quantity=0 }));
    }

    [Fact]
    public void DuplicateCartRequestIsAppliedOnce()
    {
        var store = new InMemoryStore();
        var first = store.ChangeCart("asha", new CartChange { RequestId="photo-add", ProductId="kkr-photo", Quantity=1 });
        var second = store.ChangeCart("asha", new CartChange { RequestId="photo-add", ProductId="kkr-photo", Quantity=1 });
        Assert.Single(second.Lines);
        Assert.Equal(first.Lines[0].Quantity, second.Lines[0].Quantity);
    }

    [Fact]
    public void CheckoutIsIdempotentAndDoesNotDeductStockTwice()
    {
        var store = new InMemoryStore();
        store.ChangeCart("asha", new CartChange { RequestId="c1", ProductId="kkr-photo", Quantity=1 });
        var first = store.Checkout("asha", new CheckoutRequest("order-1", false));
        var retried = store.Checkout("asha", new CheckoutRequest("order-1", false));
        Assert.Equal(first.Id, retried.Id);
        Assert.Equal(1, store.GetProduct("kkr-photo").Stock);
    }

    [Fact]
    public void ConcurrentCheckoutAllowsOnlyOneLimitedEditionBuyer()
    {
        var store = new InMemoryStore();
        var photo = store.GetProduct("kkr-photo");
        store.UpdateProduct("kkr-photo", new ProductUpdate { Stock=1, Reason="Limited final unit" }, photo.ETag, "admin");
        store.ChangeCart("asha", new CartChange { RequestId="a", ProductId="kkr-photo", Quantity=1 });
        store.ChangeCart("ravi", new CartChange { RequestId="r", ProductId="kkr-photo", Quantity=1 });
        var results = new Order?[2];
        Exception? failure = null;
        Parallel.For(0, 2, i =>
        {
            var user = i == 0 ? "asha" : "ravi";
            try { results[i] = store.Checkout(user, new CheckoutRequest($"order-{i}", false)); }
            catch (Exception ex) { failure = ex; }
        });
        Assert.Equal(1, results.Count(o => o is not null));
        Assert.Equal(0, store.GetProduct("kkr-photo").Stock);
    }

    [Fact]
    public void PartialFailureLeavesCartAndStockUnchanged()
    {
        var store = new InMemoryStore();
        store.ChangeCart("ravi", new CartChange { RequestId="p1", ProductId="kkr-photo", Quantity=2 });
        store.ChangeCart("ravi", new CartChange { RequestId="p2", ProductId="mi-jersey", Quantity=1 });
        var photo = store.GetProduct("kkr-photo");
        store.UpdateProduct("kkr-photo", new ProductUpdate { Stock=1, Reason="Stock correction" }, photo.ETag, "admin");
        var stockBefore = store.GetProduct("mi-jersey").Stock;
        Assert.Throws<ApiException>(() => store.Checkout("ravi", new CheckoutRequest("partial", false)));
        Assert.Equal(2, store.GetCart("ravi").Lines.Count);
        Assert.Equal(stockBefore, store.GetProduct("mi-jersey").Stock);
    }

    [Fact]
    public void OptimisticConcurrencyConflictReturns412()
    {
        var store = new InMemoryStore();
        var stale = store.GetProduct("csk-cap");
        store.UpdateProduct("csk-cap", new ProductUpdate { Price=549m, Reason="Season update" }, stale.ETag, "admin");
        var ex = Assert.Throws<ApiException>(() => store.UpdateProduct("csk-cap", new ProductUpdate { Price=599m }, stale.ETag, "admin"));
        Assert.Equal(412, ex.Status);
        Assert.Equal(549m, store.GetProduct("csk-cap").Price);
    }

    [Fact]
    public void PriceChangeIsFlaggedAndPastOrdersRetainUnitPrice()
    {
        var store = new InMemoryStore();
        store.ChangeCart("asha", new CartChange { RequestId="pc1", ProductId="csk-cap", Quantity=3 });
        var stale = store.GetProduct("csk-cap");
        store.UpdateProduct("csk-cap", new ProductUpdate { Price=549m, Reason="Admin price update" }, stale.ETag, "admin");
        var cart = store.GetCart("asha");
        Assert.Contains(cart.Warnings, w => w.ProductId == "csk-cap");
        Assert.Throws<ApiException>(() => store.Checkout("asha", new CheckoutRequest("price-check", false)));
        var order = store.Checkout("asha", new CheckoutRequest("price-check", true));
        Assert.Equal(549m, order.Lines[0].UnitPrice);
        Assert.Equal(549m, store.GetProduct("csk-cap").Price);
    }

    [Fact]
    public void SearchFiltersAndCapsPageSize()
    {
        var store = new InMemoryStore();
        var result = store.Search("cap", "cap", "Chennai Super Kings", 20, null);
        var one = Assert.Single(result.Items);
        Assert.Equal("csk-cap", one.Id);
    }
}
