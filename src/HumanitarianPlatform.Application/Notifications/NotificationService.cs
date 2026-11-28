using HumanitarianPlatform.Application.Abstractions;

namespace HumanitarianPlatform.Application.Notifications;

public class NotificationService
{
    private readonly INotificationQueries _queries;
    private readonly ICurrentUser _currentUser;

    public NotificationService(INotificationQueries queries, ICurrentUser currentUser)
    {
        _queries = queries;
        _currentUser = currentUser;
    }

    /// <summary>The signed-in person's own messages, newest first.</summary>
    public async Task<IReadOnlyList<NotificationDto>> ListMineAsync(int take, CancellationToken ct = default)
    {
        var userId = _currentUser.UserId ?? throw new UnauthorizedAccessException("Sign in to see your messages.");
        return await _queries.ListInAppAsync(userId, Math.Clamp(take, 1, 100), ct);
    }
}
