using Microsoft.AspNetCore.Mvc;

namespace Ipl.Store.Api.Controllers;

[ApiController]
[Route("api/v1/carts/{userId}")]
public sealed class CartController(IStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<Cart> Get(string userId) => Ok(store.GetCart(userId));

    [HttpPut("lines")]
    public ActionResult<Cart> AddOrChange(string userId, [FromBody] CartChange change) => Ok(store.ChangeCart(userId, change));

    [HttpDelete("lines/{productId}")]
    public ActionResult<Cart> Remove(string userId, string productId, [FromHeader(Name="X-Request-ID")] string? requestId)
    {
        if (string.IsNullOrWhiteSpace(requestId)) throw new ApiException(400, "Invalid request", "X-Request-ID is required.");
        return Ok(store.RemoveCartLine(userId, productId, requestId));
    }

    [HttpPost("checkout")]
    public ActionResult<Order> Checkout(string userId, [FromBody] CheckoutRequest request) => Ok(store.Checkout(userId, request));
}
