using System.ComponentModel.DataAnnotations;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Entities.Constants;

namespace VeterinerKlinigi.Business.Dtos;

/// <summary>
/// Sitede gösterilen yorum. Yorum sahibinin adı gizlilik için "Elif Ş." biçiminde kısaltılır.
/// </summary>
public record ReviewDto(
    int Id,
    string AuthorName,
    int Rating,
    string Comment,
    DateTime CreatedAt,
    int? VeterinarianId,
    string? VeterinarianName,
    bool IsPublished,
    bool IsMine);

/// <summary>Yönetim paneli için yorum: sahibinin tam adı ve e-postası da görünür.</summary>
public record ReviewAdminDto(
    int Id,
    string AuthorFullName,
    string AuthorEmail,
    int Rating,
    string Comment,
    DateTime CreatedAt,
    string? VeterinarianName,
    bool IsPublished);

/// <summary>
/// Puan özeti: ortalama, toplam yorum ve her yıldız için yorum sayısı.
/// Distribution[0] = 5 yıldızlı yorum sayısı ... Distribution[4] = 1 yıldızlı yorum sayısı.
/// </summary>
public record ReviewSummaryDto(double Average, int Count, IReadOnlyList<int> Distribution)
{
    public static ReviewSummaryDto Empty { get; } = new(0, 0, [0, 0, 0, 0, 0]);

    /// <summary>Belirli bir yıldız sayısının toplam içindeki yüzdesi (çubuk grafik için).</summary>
    public int Percent(int stars) => Count == 0 ? 0 : (int)Math.Round(Distribution[5 - stars] * 100.0 / Count);
}

/// <summary>Hekim kartlarında gösterilen kısa puan bilgisi.</summary>
public record RatingBriefDto(double Average, int Count);

/// <summary>Yorum yazarken seçilebilecek hekim (üyenin muayene olduğu hekimler).</summary>
public record ReviewableVeterinarianDto(int Id, string FullName);

/// <summary>Yorum listesini filtrelemek için.</summary>
public class ReviewFilter
{
    /// <summary>Sadece bu puandaki yorumlar (1-5). Boşsa hepsi.</summary>
    public int? Rating { get; set; }

    public int? VeterinarianId { get; set; }

    /// <summary>"yeni" (varsayılan), "yuksek" veya "dusuk".</summary>
    public string? Sort { get; set; }
}

/// <summary>Yorum formu.</summary>
public class ReviewSaveDto
{
    [Display(Name = "Puanınız")]
    [Required(ErrorMessage = "Lütfen 1 ile 5 arasında bir puan seçin.")]
    [Range(1, 5, ErrorMessage = "Lütfen 1 ile 5 arasında bir puan seçin.")]
    public int Rating { get; set; }

    [Display(Name = "Yorumunuz")]
    [Required(ErrorMessage = ValidationMessages.Required)]
    [StringLength(FieldLengths.ReviewComment, MinimumLength = FieldLengths.ReviewCommentMin, ErrorMessage = ValidationMessages.LengthRange)]
    public string Comment { get; set; } = string.Empty;

    /// <summary>Boşsa klinik hakkında genel yorum.</summary>
    [Display(Name = "Hekim (isteğe bağlı)")]
    public int? VeterinarianId { get; set; }
}
