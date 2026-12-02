using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinigi.Business.Validation;

/// <summary>
/// Tarih "bugün"e göre doğrulanır: geçmiş tarih (randevu) veya gelecek tarih (doğum tarihi) engellenir.
/// Sunucu tarafında bu sınıflar çalışır; istemci tarafındaki karşılıkları Web projesindeki
/// DateValidationAdapterProvider + wwwroot/js/validation-tr.js'tedir (aynı mesaj iki tarafta da görünür).
/// Boş değer kontrolü [Required] ile yapılır; burada boş değer geçerli sayılır.
/// </summary>
public abstract class TodayComparisonAttribute : ValidationAttribute
{
    /// <summary>Test edilebilirlik için "bugün" dışarıdan verilebilir; verilmezse sistem tarihi kullanılır.</summary>
    public static Func<DateOnly> Today { get; set; } = () => DateOnly.FromDateTime(DateTime.Today);

    public override bool IsValid(object? value)
    {
        DateOnly? date = value switch
        {
            DateOnly d => d,
            DateTime dt => DateOnly.FromDateTime(dt),
            DateTimeOffset dto => DateOnly.FromDateTime(dto.LocalDateTime),
            _ => null
        };

        return date is null || IsValidDate(date.Value, Today());
    }

    protected abstract bool IsValidDate(DateOnly date, DateOnly today);
}

/// <summary>Tarih bugünden önce olamaz (ör. randevu tarihi).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NotInPastAttribute : TodayComparisonAttribute
{
    public NotInPastAttribute()
    {
        ErrorMessage = "{0} geçmiş bir tarih olamaz.";
    }

    protected override bool IsValidDate(DateOnly date, DateOnly today) => date >= today;
}

/// <summary>Tarih bugünden sonra olamaz (ör. doğum tarihi, aşının yapıldığı tarih).</summary>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public sealed class NotInFutureAttribute : TodayComparisonAttribute
{
    public NotInFutureAttribute()
    {
        ErrorMessage = "{0} gelecekte bir tarih olamaz.";
    }

    protected override bool IsValidDate(DateOnly date, DateOnly today) => date <= today;
}
