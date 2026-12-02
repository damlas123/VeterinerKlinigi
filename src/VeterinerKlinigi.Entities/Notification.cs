namespace VeterinerKlinigi.Entities;

/// <summary>
/// Site içi bildirim (e-posta gönderilmez). Kullanıcı üst menüdeki zil simgesinden görür.
/// Örnek: randevusuna gelmeyen hayvan sahibine, ilgili hekime ve yöneticilere "Tamamlanmadı" bildirimi.
/// </summary>
public class Notification
{
    public int Id { get; set; }

    /// <summary>Bildirimi alan kullanıcı (AspNetUsers.Id).</summary>
    public string UserId { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;

    public string Message { get; set; } = string.Empty;

    /// <summary>Tıklanınca gidilecek sayfa (ör. /Member/Appointments/Details/5). İsteğe bağlı.</summary>
    public string? Url { get; set; }

    public DateTime CreatedAt { get; set; }

    public bool IsRead { get; set; }

    public ApplicationUser User { get; set; } = null!;
}
