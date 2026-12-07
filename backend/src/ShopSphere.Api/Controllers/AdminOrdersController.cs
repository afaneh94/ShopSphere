using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.Core.Common;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Api.Controllers;

[ApiController]
[Authorize(Roles = Roles.Admin)]
[ApiVersion(1.0)]
[Route("api/v{version:apiVersion}/admin/orders")]
[Produces("application/json")]
public class AdminOrdersController(IOrderService orderService) : ControllerBase
{
    /// <summary>All orders, optionally filtered by status or order number / customer email.</summary>
    [HttpGet]
    public async Task<ActionResult<PagedResult<OrderDto>>> GetAll([FromQuery] OrderQueryParameters query, CancellationToken ct) =>
        Ok(await orderService.GetOrdersAsync(query, userId: null, ct));

    /// <summary>Moves an order through its lifecycle. Cancelling restores stock.</summary>
    [HttpPatch("{id:int}/status")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<OrderDto>> UpdateStatus(int id, UpdateOrderStatusRequest request, CancellationToken ct) =>
        Ok(await orderService.UpdateStatusAsync(id, request, ct));
}
