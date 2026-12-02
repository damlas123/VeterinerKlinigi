using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Business.Abstract;
using VeterinerKlinigi.Business.Abstractions;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Dtos;
using VeterinerKlinigi.Data.Repositories;
using VeterinerKlinigi.Entities;

namespace VeterinerKlinigi.Business.Concrete;

public class NotificationManager : ManagerBase, INotificationService
{
    public NotificationManager(IUnitOfWork unitOfWork, ICurrentUserService currentUser, TimeProvider timeProvider)
        : base(unitOfWork, currentUser, timeProvider)
    {
    }

    /// <summary>Sahiplik filtresi: kullanıcı sadece kendi bildirimlerini görür ve değiştirir.</summary>
    private IQueryable<Notification> Mine(bool tracking = false)
    {
        var query = tracking ? Repo<Notification>().Query() : Repo<Notification>().QueryNoTracking();
        return CurrentUser.UserId is string userId ? query.Where(n => n.UserId == userId) : query.Where(_ => false);
    }

    public Task<List<NotificationDto>> GetMineAsync(int take = 50, CancellationToken cancellationToken = default)
        => Mine()
            .OrderBy(n => n.IsRead)
            .ThenByDescending(n => n.CreatedAt)
            .ThenByDescending(n => n.Id)
            .Take(take)
            .Select(n => new NotificationDto(n.Id, n.Title, n.Message, n.Url, n.CreatedAt, n.IsRead))
            .ToListAsync(cancellationToken);

    public Task<int> GetUnreadCountAsync(CancellationToken cancellationToken = default)
        => Mine().CountAsync(n => !n.IsRead, cancellationToken);

    public async Task<ServiceResult<string?>> MarkReadAsync(int id, CancellationToken cancellationToken = default)
    {
        var notification = await Mine(tracking: true).FirstOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (notification is null)
        {
            return ServiceResult<string?>.NotFound("Bildirim bulunamadı.");
        }

        notification.IsRead = true;
        await UnitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult<string?>.Success(notification.Url);
    }

    public async Task<ServiceResult> MarkAllReadAsync(CancellationToken cancellationToken = default)
    {
        var unread = await Mine(tracking: true).Where(n => !n.IsRead).ToListAsync(cancellationToken);
        unread.ForEach(n => n.IsRead = true);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult.Success(unread.Count == 0 ? "Okunmamış bildirim yok." : "Tüm bildirimler okundu olarak işaretlendi.");
    }
}
