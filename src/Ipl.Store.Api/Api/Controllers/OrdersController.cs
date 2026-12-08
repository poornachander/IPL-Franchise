using Microsoft.AspNetCore.Mvc;

namespace Ipl.Store.Api.Controllers;

[ApiController]
[Route("api/v1/users/{userId}/orders")]
public sealed class OrdersController(IStore store) : ControllerBase
{
    [HttpGet]
    public ActionResult<PagedResult<Order>> Get(
        string userId,
        [FromQuery] DateTimeOffset? from,
        [FromQuery] DateTimeOffset? to,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? continuationToken = null)
    {
        if (pageSize is < 1 or > 100) throw new ApiException(400, "Invalid page size", "pageSize must be between 1 and 100.");
        if (from.HasValue && to.HasValue && from > to) throw new ApiException(400, "Invalid date range", "from must not be later than to.");
        return Ok(store.GetOrders(userId, from, to, pageSize, continuationToken));
    }
}
