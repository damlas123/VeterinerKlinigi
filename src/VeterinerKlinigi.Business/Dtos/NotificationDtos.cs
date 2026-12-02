namespace VeterinerKlinigi.Business.Dtos;

/// <summary>Site içi bildirim (üst menüdeki zil ve Bildirimler sayfası).</summary>
public record NotificationDto(int Id, string Title, string Message, string? Url, DateTime CreatedAt, bool IsRead);
