using ShopSphere.Core.DTOs;
using ShopSphere.Core.Interfaces;
using ShopSphere.Core.Interfaces.Services;

namespace ShopSphere.Services.Notifications;

public sealed class NotificationService(IUnitOfWork uow) : INotificationService
{
    private const int MaxItems = 20;

    public async Task<IReadOnlyList<NotificationDto>> GetLatestAsync(int userId, CancellationToken ct = default)
    {
        var items = await uow.Notifications.GetLatestForUserAsync(userId, MaxItems, ct);
        return items.Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.CreatedAt)).ToList();
    }
}
