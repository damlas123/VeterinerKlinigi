using System.Globalization;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Business.Abstract;
using VeterinerKlinigi.Business.Abstractions;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Dtos;
using VeterinerKlinigi.Data.Repositories;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Constants;
using VeterinerKlinigi.Entities.Enums;

namespace VeterinerKlinigi.Business.Concrete;

public class ReviewManager : ManagerBase, IReviewService
{
    private static readonly CultureInfo Turkish = new("tr-TR");

    public ReviewManager(IUnitOfWork unitOfWork, ICurrentUserService currentUser, TimeProvider timeProvider)
        : base(unitOfWork, currentUser, timeProvider)
    {
    }

    private IRepository<Review> Reviews => Repo<Review>();

    /// <summary>Gizlilik: "Elif Şahin" → "Elif Ş.". Soyadın sadece baş harfi gösterilir.</summary>
    public static string ShortName(string firstName, string lastName)
    {
        var first = firstName.Trim();
        var last = lastName.Trim();
        if (first.Length == 0)
        {
            return "PatiVet üyesi";
        }

        return last.Length == 0 ? first : $"{first} {last[..1].ToUpper(Turkish)}.";
    }

    public async Task<List<ReviewDto>> GetPublishedAsync(ReviewFilter? filter = null, int take = 50, CancellationToken cancellationToken = default)
    {
        filter ??= new ReviewFilter();
        var query = Reviews.QueryNoTracking().Where(r => r.IsPublished);

        if (filter.Rating is int rating and >= 1 and <= 5)
        {
            query = query.Where(r => r.Rating == rating);
        }

        if (filter.VeterinarianId is int veterinarianId)
        {
            query = query.Where(r => r.VeterinarianId == veterinarianId);
        }

        query = filter.Sort switch
        {
            "yuksek" => query.OrderByDescending(r => r.Rating).ThenByDescending(r => r.CreatedAt),
            "dusuk" => query.OrderBy(r => r.Rating).ThenByDescending(r => r.CreatedAt),
            _ => query.OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
        };

        return await ProjectAsync(query.Take(take), cancellationToken);
    }

    public async Task<ReviewSummaryDto> GetSummaryAsync(int? veterinarianId = null, CancellationToken cancellationToken = default)
    {
        var query = Reviews.QueryNoTracking().Where(r => r.IsPublished);
        if (veterinarianId is int id)
        {
            query = query.Where(r => r.VeterinarianId == id);
        }

        // Tek sorgu: her puan için yorum sayısı. Ortalama bu sayılardan hesaplanır.
        var counts = await query
            .GroupBy(r => r.Rating)
            .Select(g => new { Rating = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var total = counts.Sum(c => c.Count);
        if (total == 0)
        {
            return ReviewSummaryDto.Empty;
        }

        var distribution = Enumerable.Range(1, 5).Reverse()
            .Select(stars => counts.FirstOrDefault(c => c.Rating == stars)?.Count ?? 0)
            .ToList();
        var average = Math.Round(counts.Sum(c => c.Rating * c.Count) / (double)total, 1);
        return new ReviewSummaryDto(average, total, distribution);
    }

    public async Task<Dictionary<int, RatingBriefDto>> GetVeterinarianRatingsAsync(CancellationToken cancellationToken = default)
    {
        var rows = await Reviews.QueryNoTracking()
            .Where(r => r.IsPublished && r.VeterinarianId != null)
            .GroupBy(r => r.VeterinarianId!.Value)
            .Select(g => new { VeterinarianId = g.Key, Count = g.Count(), Sum = g.Sum(r => r.Rating) })
            .ToListAsync(cancellationToken);

        return rows.ToDictionary(r => r.VeterinarianId, r => new RatingBriefDto(Math.Round(r.Sum / (double)r.Count, 1), r.Count));
    }

    public async Task<List<ReviewableVeterinarianDto>> GetReviewableVeterinariansAsync(CancellationToken cancellationToken = default)
    {
        if (!CurrentUser.IsMember || CurrentUser.UserId is not string userId)
        {
            return [];
        }

        return await Repo<Appointment>().QueryNoTracking()
            .Where(a => a.OwnerId == userId && a.Status == AppointmentStatus.Completed)
            .Select(a => new { a.VeterinarianId, a.Veterinarian.FullName })
            .Distinct()
            .OrderBy(v => v.FullName)
            .Select(v => new ReviewableVeterinarianDto(v.VeterinarianId, v.FullName))
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ReviewDto>> GetMineAsync(CancellationToken cancellationToken = default)
    {
        if (CurrentUser.UserId is not string userId)
        {
            return [];
        }

        var query = Reviews.QueryNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.CreatedAt);
        return await ProjectAsync(query, cancellationToken);
    }

    public async Task<ServiceResult> SaveAsync(ReviewSaveDto dto, CancellationToken cancellationToken = default)
    {
        // Yorumu sadece hayvan sahipleri (üyeler) yazar; hekim, sekreter ve yönetici kendi kliniğini puanlayamaz.
        if (!CurrentUser.IsMember || CurrentUser.UserId is not string userId)
        {
            return ServiceResult.Forbidden("Yorum yazmak için üye olarak giriş yapmalısınız.");
        }

        if (dto.Rating is < 1 or > 5)
        {
            return ServiceResult.Invalid("Lütfen 1 ile 5 arasında bir puan seçin.", nameof(ReviewSaveDto.Rating));
        }

        var comment = (dto.Comment ?? string.Empty).Trim();
        if (comment.Length < FieldLengths.ReviewCommentMin || comment.Length > FieldLengths.ReviewComment)
        {
            return ServiceResult.Invalid(
                $"Yorumunuz en az {FieldLengths.ReviewCommentMin}, en fazla {FieldLengths.ReviewComment} karakter olmalıdır.",
                nameof(ReviewSaveDto.Comment));
        }

        if (dto.VeterinarianId is int veterinarianId)
        {
            // Gerçek deneyim: sadece tamamlanmış bir randevusunun olduğu hekimi puanlayabilir.
            var hasVisit = await Repo<Appointment>().QueryNoTracking()
                .AnyAsync(a => a.OwnerId == userId && a.VeterinarianId == veterinarianId && a.Status == AppointmentStatus.Completed,
                    cancellationToken);
            if (!hasVisit)
            {
                return ServiceResult.Invalid("Sadece muayene olduğunuz hekimler hakkında yorum yazabilirsiniz.",
                    nameof(ReviewSaveDto.VeterinarianId));
            }
        }

        var existing = await Reviews.Query()
            .FirstOrDefaultAsync(r => r.UserId == userId && r.VeterinarianId == dto.VeterinarianId, cancellationToken);

        if (existing is not null)
        {
            existing.Rating = dto.Rating;
            existing.Comment = comment;
            existing.CreatedAt = Now;
            await UnitOfWork.SaveChangesAsync(cancellationToken);
            return ServiceResult.Success("Yorumunuz güncellendi. Teşekkür ederiz!");
        }

        await Reviews.AddAsync(new Review
        {
            UserId = userId,
            VeterinarianId = dto.VeterinarianId,
            Rating = dto.Rating,
            Comment = comment,
            CreatedAt = Now,
            IsPublished = true
        }, cancellationToken);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult.Success("Yorumunuz yayınlandı. Görüşleriniz için teşekkür ederiz!");
    }

    public async Task<ServiceResult> DeleteAsync(int id, CancellationToken cancellationToken = default)
    {
        var review = await Reviews.Query().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

        // Başkasının yorumu "bulunamadı" olarak görünür (varlığı da sızdırılmaz).
        if (review is null || (!CurrentUser.IsAdmin && review.UserId != CurrentUser.UserId))
        {
            return ServiceResult.NotFound("Yorum bulunamadı.");
        }

        Reviews.Remove(review);
        await UnitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult.Success("Yorum silindi.");
    }

    public async Task<List<ReviewAdminDto>> GetAllForAdminAsync(int? rating = null, CancellationToken cancellationToken = default)
    {
        if (!CurrentUser.IsAdmin)
        {
            return [];
        }

        var query = Reviews.QueryNoTracking();
        if (rating is int stars and >= 1 and <= 5)
        {
            query = query.Where(r => r.Rating == stars);
        }

        var rows = await query
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new
            {
                r.Id, r.User.FirstName, r.User.LastName, r.User.Email, r.Rating, r.Comment, r.CreatedAt,
                VeterinarianName = r.Veterinarian != null ? r.Veterinarian.FullName : null,
                r.IsPublished
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new ReviewAdminDto(r.Id, $"{r.FirstName} {r.LastName}".Trim(), r.Email ?? string.Empty,
            r.Rating, r.Comment, r.CreatedAt, r.VeterinarianName, r.IsPublished)).ToList();
    }

    public async Task<ServiceResult> SetPublishedAsync(int id, bool isPublished, CancellationToken cancellationToken = default)
    {
        if (!CurrentUser.IsAdmin)
        {
            return ServiceResult.Forbidden();
        }

        var review = await Reviews.Query().FirstOrDefaultAsync(r => r.Id == id, cancellationToken);
        if (review is null)
        {
            return ServiceResult.NotFound("Yorum bulunamadı.");
        }

        review.IsPublished = isPublished;
        await UnitOfWork.SaveChangesAsync(cancellationToken);
        return ServiceResult.Success(isPublished ? "Yorum tekrar yayınlandı." : "Yorum yayından kaldırıldı.");
    }

    /// <summary>Sorguyu çalıştırır ve yazar adını kısaltarak DTO'ya çevirir.</summary>
    private async Task<List<ReviewDto>> ProjectAsync(IQueryable<Review> query, CancellationToken cancellationToken)
    {
        var currentUserId = CurrentUser.UserId;
        var rows = await query
            .Select(r => new
            {
                r.Id, r.UserId, r.User.FirstName, r.User.LastName, r.Rating, r.Comment, r.CreatedAt, r.VeterinarianId,
                VeterinarianName = r.Veterinarian != null ? r.Veterinarian.FullName : null,
                r.IsPublished
            })
            .ToListAsync(cancellationToken);

        return rows.Select(r => new ReviewDto(r.Id, ShortName(r.FirstName, r.LastName), r.Rating, r.Comment, r.CreatedAt,
            r.VeterinarianId, r.VeterinarianName, r.IsPublished, currentUserId is not null && r.UserId == currentUserId)).ToList();
    }
}
