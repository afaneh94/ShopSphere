using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.Api.Extensions;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Api.Controllers;

[ApiController]
[Authorize]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/orders")]
[Produces("application/json")]
public class OrdersController(IOrderService orderService) : ControllerBase
{
    public const string IdempotencyKeyHeader = "Idempotency-Key";
    private const int MaxIdempotencyKeyLength = 100;

    /// <summary>
    /// Places an order from the current cart (payment is simulated). Requires an <c>Idempotency-Key</c> header
    /// (e.g. a UUID per checkout attempt): retrying with the same key returns the original order with
    /// <c>Idempotent-Replayed: true</c>; the same key with a different body is rejected with 422.
    /// </summary>
    [HttpPost("checkout")]
    [ProducesResponseType<OrderDto>(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesResponseType(StatusCodes.Status422UnprocessableEntity)]
    public async Task<ActionResult<OrderDto>> Checkout(
        CheckoutRequest request,
        [FromHeader(Name = IdempotencyKeyHeader)] string? idempotencyKey,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > MaxIdempotencyKeyLength)
        {
            return Problem(
                statusCode: StatusCodes.Status400BadRequest,
                title: "Idempotency-Key required",
                detail: $"Send a unique {IdempotencyKeyHeader} header (1-{MaxIdempotencyKeyLength} characters) with each checkout attempt.");
        }

        var result = await orderService.CheckoutAsync(User.GetUserId(), idempotencyKey, request, ct);
        if (result.Replayed) Response.Headers["Idempotent-Replayed"] = "true";
        return CreatedAtAction(nameof(GetById), new { id = result.Order.Id }, result.Order);
    }

    /// <summary>Order history of the current user.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetMine([FromQuery] OrderQueryParameters query, CancellationToken ct) =>
        Ok(await orderService.GetOrdersAsync(query, User.GetUserId(), ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<OrderDto>> GetById(int id, CancellationToken ct) =>
        Ok(await orderService.GetByIdAsync(id, User.GetUserId(), User.IsAdmin(), ct));
}
