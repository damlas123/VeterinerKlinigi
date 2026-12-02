namespace VeterinerKlinigi.Business.Common;

/// <summary>
/// Data Annotation doğrulama mesajlarının Türkçe kalıpları.
/// {0} alanın görünen adı, {1} ve {2} sınır değerleridir.
/// Aynı mesajlar hem sunucu tarafında hem de istemci tarafında (jQuery Validation) gösterilir.
/// </summary>
public static class ValidationMessages
{
    public const string Required = "{0} alanı zorunludur.";
    public const string MaxLength = "{0} en fazla {1} karakter olabilir.";
    public const string LengthRange = "{0} en az {2}, en fazla {1} karakter olmalıdır.";
    public const string Range = "{0} {1} ile {2} arasında olmalıdır.";
    public const string Email = "Geçerli bir e-posta adresi girin (ör. ad@ornek.com).";
    public const string Phone = "Telefon numarasını 05XX XXX XX XX biçiminde girin.";
    public const string Compare = "{0} ile {1} aynı olmalıdır.";
}

/// <summary>
/// [RegularExpression] ile kullanılan desenler. RegularExpression özniteliği istemci tarafında da
/// (jQuery Validation) otomatik çalıştığı için aynı kural tarayıcıda ve sunucuda uygulanır.
/// </summary>
public static class ValidationPatterns
{
    /// <summary>
    /// Türkiye telefon numarası: isteğe bağlı +90 veya 0, ardından 2-5 ile başlayan alan/operatör kodu ve 7 hane.
    /// Boşluk, tire ve parantez serbesttir: 0555 123 45 67 · +90 (555) 123-45-67 · 02641234567
    /// </summary>
    public const string Phone = @"^(\+90|0)?[\s-]*\(?[2-5]\d{2}\)?[\s-]*\d{3}[\s-]*\d{2}[\s-]*\d{2}$";

    /// <summary>
    /// E-posta: [EmailAddress] "ad@ornek" gibi uzantısız adresleri de kabul ettiği için ek olarak
    /// @ işaretinden sonra noktalı bir alan adı (ornek.com) istenir.
    /// </summary>
    public const string Email = @"^[^@\s]+@[^@\s]+\.[^@\s.]{2,}$";
}
