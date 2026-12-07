using Asp.Versioning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopSphere.Api.Extensions;
using ShopSphere.Core.DTOs;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Api.Controllers;

[ApiController]
[ApiVersion(1.0)]
[Authorize]
[Route("api/v{version:apiVersion}/notifications")]
[Produces("application/json")]
public class NotificationsController(INotificationService notifications) : ControllerBase
{
    /// <summary>The current user's latest in-app notifications (written asynchronously by the outbox dispatcher).</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> GetLatest(CancellationToken ct) =>
        Ok(await notifications.GetLatestAsync(User.GetUserId(), ct));
}
