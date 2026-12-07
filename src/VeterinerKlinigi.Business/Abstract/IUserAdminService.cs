using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Dtos;

namespace VeterinerKlinigi.Business.Abstract;

/// <summary>Admin: kullanıcı (hayvan sahibi) yönetimi.</summary>
public interface IUserAdminService
{
    Task<List<UserListItemDto>> GetUsersAsync(string? role = null, string? search = null, CancellationToken cancellationToken = default);

    Task<ServiceResult<UserDetailDto>> GetDetailAsync(string id, CancellationToken cancellationToken = default);

    /// <summary>Hesabı kilitler (giriş yapamaz) veya kilidi açar.</summary>
    Task<ServiceResult> SetLockedAsync(string id, bool locked, CancellationToken cancellationToken = default);

    /// <summary>
    /// Kullanıcı hesabını siler. Randevu veya aşı geçmişi varsa hesap silinmez; kilitlenir,
    /// hayvanları pasif yapılır ve yorumları yayından kaldırılır (arşiv).
    /// </summary>
    Task<ServiceResult<UserDeleteResult>> DeleteAsync(string id, CancellationToken cancellationToken = default);
}
