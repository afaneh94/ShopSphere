using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.Api.Extensions;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/products")]
[Produces("application/json")]
public class ProductsController(IProductService productService) : ControllerBase
{
    /// <summary>Searches the catalog with filters, sorting and pagination.</summary>
    /// <remarks>Example: <c>GET /api/products?search=wireless&amp;categoryId=1&amp;minPrice=20&amp;maxPrice=200&amp;sortBy=Price&amp;page=1&amp;pageSize=12</c></remarks>
    [HttpGet]
    public async Task<ActionResult<PagedResult<ProductDto>>> Search([FromQuery] ProductQueryParameters query, CancellationToken ct)
    {
        // Only admins may see deactivated products.
        query.IncludeInactive = query.IncludeInactive && User.IsAdmin();
        return Ok(await productService.SearchAsync(query, ct));
    }

    /// <summary>Product details. The <c>ETag</c> header is the product's version; send it back as <c>If-Match</c> to update.</summary>
    [HttpGet("{id:int}")]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ProductDto>> GetById(int id, CancellationToken ct)
    {
        var product = await productService.GetByIdAsync(id, User.IsAdmin(), ct);
        Response.Headers.ETag = ETags.FromRowVersion(product.RowVersion);
        return Ok(product);
    }

    [HttpPost]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<ProductDto>(StatusCodes.Status201Created)]
    public async Task<ActionResult<ProductDto>> Create(ProductUpsertRequest request, CancellationToken ct)
    {
        var created = await productService.CreateAsync(request, ct);
        return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
    }

    /// <summary>
    /// Updates a product. Requires <c>If-Match</c> with the ETag from the last read: a missing header is
    /// 428 Precondition Required, a stale one is 412 Precondition Failed (someone else changed it).
    /// </summary>
    [HttpPut("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType<ProductDto>(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(StatusCodes.Status428PreconditionRequired)]
    public async Task<ActionResult<ProductDto>> Update(
        int id,
        ProductUpsertRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken ct)
    {
        if (!ETags.TryParseIfMatch(ifMatch, out var expectedVersion))
        {
            return Problem(
                statusCode: StatusCodes.Status428PreconditionRequired,
                title: "Precondition required",
                detail: "Send the product's current ETag in an If-Match header to update it.");
        }

        var updated = await productService.UpdateAsync(id, request, expectedVersion, ct);
        Response.Headers.ETag = ETags.FromRowVersion(updated.RowVersion);
        return Ok(updated);
    }

    /// <summary>Soft-deletes (deactivates) a product.</summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = Roles.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await productService.DeleteAsync(id, ct);
        return NoContent();
    }
}
