using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Dtos;

namespace VeterinerKlinigi.Business.Abstract;

/// <summary>Giriş yapan kullanıcının site içi bildirimleri. Her kullanıcı sadece kendi bildirimlerini görür.</summary>
public interface INotificationService
{
    Task<List<NotificationDto>> GetMineAsync(int take = 50, CancellationToken cancellationToken = default);

    Task<int> GetUnreadCountAsync(CancellationToken cancellationToken = default);

    /// <summary>Bildirimi okundu yapar ve gidilecek adresi döndürür.</summary>
    Task<ServiceResult<string?>> MarkReadAsync(int id, CancellationToken cancellationToken = default);

    Task<ServiceResult> MarkAllReadAsync(CancellationToken cancellationToken = default);
}
