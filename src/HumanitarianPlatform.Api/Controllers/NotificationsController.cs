using HumanitarianPlatform.Application.Abstractions;
using HumanitarianPlatform.Application.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace HumanitarianPlatform.Api.Controllers;

[ApiController]
[Route("api/notifications")]
[Authorize]
public class NotificationsController : ControllerBase
{
    private readonly NotificationService _notifications;

    public NotificationsController(NotificationService notifications) => _notifications = notifications;

    /// <summary>The signed-in person's messages, newest first.</summary>
    [HttpGet("mine")]
    public async Task<ActionResult<IReadOnlyList<NotificationDto>>> Mine([FromQuery] int take = 30, CancellationToken ct = default)
        => Ok(await _notifications.ListMineAsync(take, ct));
}
