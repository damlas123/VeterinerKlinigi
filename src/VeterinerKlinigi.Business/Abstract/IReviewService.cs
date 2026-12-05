using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Dtos;

namespace VeterinerKlinigi.Business.Abstract;

/// <summary>
/// Müşteri yorumları ve yıldız puanları.
/// Herkes yayındaki yorumları görür; sadece üyeler yorum yazar; yönetici yorumları gizler veya siler.
/// </summary>
public interface IReviewService
{
    /// <summary>Yayındaki yorumlar (puana / hekime göre filtrelenebilir), en yeni önce.</summary>
    Task<List<ReviewDto>> GetPublishedAsync(ReviewFilter? filter = null, int take = 50, CancellationToken cancellationToken = default);

    /// <summary>Ortalama puan ve yıldız dağılımı. veterinarianId verilirse sadece o hekimin yorumları.</summary>
    Task<ReviewSummaryDto> GetSummaryAsync(int? veterinarianId = null, CancellationToken cancellationToken = default);

    /// <summary>Hekim kartları için: hekim Id → ortalama puan ve yorum sayısı.</summary>
    Task<Dictionary<int, RatingBriefDto>> GetVeterinarianRatingsAsync(CancellationToken cancellationToken = default);

    /// <summary>Giriş yapan üyenin yorum yazabileceği hekimler (tamamlanmış randevusu olanlar).</summary>
    Task<List<ReviewableVeterinarianDto>> GetReviewableVeterinariansAsync(CancellationToken cancellationToken = default);

    /// <summary>Giriş yapan üyenin kendi yorumları (gizlenenler dahil).</summary>
    Task<List<ReviewDto>> GetMineAsync(CancellationToken cancellationToken = default);

    /// <summary>Yorum ekler; üyenin aynı konuda (genel veya aynı hekim) yorumu varsa günceller.</summary>
    Task<ServiceResult> SaveAsync(ReviewSaveDto dto, CancellationToken cancellationToken = default);

    /// <summary>Üye kendi yorumunu, yönetici herhangi bir yorumu siler.</summary>
    Task<ServiceResult> DeleteAsync(int id, CancellationToken cancellationToken = default);

    /// <summary>Yönetici: tüm yorumlar (gizlenenler dahil).</summary>
    Task<List<ReviewAdminDto>> GetAllForAdminAsync(int? rating = null, CancellationToken cancellationToken = default);

    /// <summary>Yönetici: yorumu yayından kaldırır veya tekrar yayınlar.</summary>
    Task<ServiceResult> SetPublishedAsync(int id, bool isPublished, CancellationToken cancellationToken = default);
}
