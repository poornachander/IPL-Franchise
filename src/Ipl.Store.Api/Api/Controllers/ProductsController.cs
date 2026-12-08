using Microsoft.AspNetCore.Mvc;

namespace Ipl.Store.Api.Controllers;

[ApiController]
[Route("api/v1/products")]
public sealed class ProductsController(IStore store) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<Product>), StatusCodes.Status200OK)]
    public ActionResult<PagedResult<Product>> Search(
        [FromQuery] string? name,
        [FromQuery] string? type,
        [FromQuery] string? franchise,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? continuationToken = null)
    {
        if (pageSize is < 1 or > 100) throw new ApiException(400, "Invalid page size", "pageSize must be between 1 and 100.");
        return Ok(store.Search(name, type, franchise, pageSize, continuationToken));
    }

    [HttpGet("{id}")]
    public ActionResult<Product> Get(string id) => Ok(store.GetProduct(id));

    [HttpPatch("{id}")]
    public ActionResult<Product> Update(string id, [FromBody] ProductUpdate update, [FromHeader(Name="If-Match")] string? ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch)) throw new ApiException(412, "Precondition failed", "If-Match is required.");
        return Ok(store.UpdateProduct(id, update, ifMatch, User?.Identity?.Name ?? "admin"));
    }
}
