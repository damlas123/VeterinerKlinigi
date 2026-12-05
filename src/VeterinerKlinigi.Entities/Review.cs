namespace VeterinerKlinigi.Entities;

/// <summary>
/// Müşteri yorumu ve yıldız puanı (1-5). Sadece üyeler (hayvan sahipleri) yazabilir;
/// yorumun sahibi gerçek bir kullanıcı hesabıdır, sitede adı "Elif Ş." biçiminde görünür.
/// Bir üye klinik hakkında bir genel yorum ve muayene olduğu her hekim için bir yorum yazabilir;
/// tekrar gönderdiğinde eski yorumu güncellenir.
/// </summary>
public class Review
{
    public int Id { get; set; }

    /// <summary>Yorumu yazan üye (AspNetUsers.Id).</summary>
    public string UserId { get; set; } = string.Empty;

    /// <summary>Yorum belirli bir hekim hakkındaysa hekim; genel (klinik) yorumda null.</summary>
    public int? VeterinarianId { get; set; }

    /// <summary>1 ile 5 arasında yıldız puanı.</summary>
    public int Rating { get; set; }

    public string Comment { get; set; } = string.Empty;

    public DateTime CreatedAt { get; set; }

    /// <summary>Yönetici uygunsuz bulduğu yorumu yayından kaldırabilir (silmeden gizler).</summary>
    public bool IsPublished { get; set; } = true;

    public ApplicationUser User { get; set; } = null!;

    public Veterinarian? Veterinarian { get; set; }
}
