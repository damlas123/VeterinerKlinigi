namespace VeterinerKlinigi.Web.Models;

/// <summary>Sıkça sorulan sorular. Cevaplar uygulamanın gerçek işleyişini anlatır (randevu kuralları, roller, bildirimler).</summary>
public record FaqItem(string Category, string Question, string Answer);

public static class FaqCatalog
{
    public static IReadOnlyList<FaqItem> Items { get; } =
    [
        new("Randevu", "Online randevuyu nasıl alırım?",
            "Ücretsiz üye olup evcil hayvanınızı ekledikten sonra Panelim → Yeni randevu adımlarını izleyin. Hizmeti ve tarihi seçtiğinizde, " +
            "o hizmeti veren hekimlerin sadece gerçekten boş olan saatleri listelenir. Saati seçip onayladığınızda randevunuz 'Bekliyor' durumunda oluşur."),
        new("Randevu", "Randevum ne zaman kesinleşir?",
            "Hekiminiz randevuyu onayladığında durumu 'Onaylandı' olur ve panelinizde görünür. Hekim uygun değilse randevuyu gerekçesiyle reddeder; " +
            "bu durumda başka bir saat seçebilirsiniz."),
        new("Randevu", "Randevumu iptal edebilir miyim?",
            "Evet. Randevularım sayfasından, randevu saatinden önce iptal edebilirsiniz. Geçmiş veya tamamlanmış randevular iptal edilemez."),
        new("Randevu", "Randevuma gelemezsem ne olur?",
            "Klinikte sekreterimiz gelen hastayı 'Geldi' olarak işaretler. Randevu saati geçtiği halde gelinmezse randevu otomatik olarak " +
            "'Tamamlanmadı' olur ve size site içi bir bildirim gönderilir. Yeni bir randevu almanız yeterlidir."),
        new("Sağlık kayıtları", "Aşı takvimini nereden takip ederim?",
            "Üye panelindeki Aşı takvimi sayfasında her evcil hayvanınızın yapılan aşıları ve bir sonraki doz tarihleri listelenir. " +
            "Yaklaşan ve geciken aşılar özet sayfanızda ayrıca vurgulanır."),
        new("Sağlık kayıtları", "Muayene notlarını görebilir miyim?",
            "Evet. Hekiminizin muayene sonrası girdiği tanı ve tedavi notları, randevu detayında ve evcil hayvanınızın sağlık geçmişinde saklanır."),
        new("Hizmetler", "Hangi hayvanlara bakıyorsunuz?",
            "Kedi ve köpeklerin yanı sıra kuş, tavşan, kemirgen ve sürüngen gibi egzotik hayvanlar için de uzman hekimlerimiz bulunur. " +
            "Hekimlerimizin uzmanlık alanlarını Veterinerler sayfasında filtreleyebilirsiniz."),
        new("Hizmetler", "Ücretleri önceden görebilir miyim?",
            "Tüm hizmetlerin süresi ve ücreti Hizmetler sayfasında yer alır. Randevu oluştururken hizmetin o anki ücreti randevuya kaydedilir; " +
            "sonradan yapılan fiyat değişiklikleri mevcut randevunuzu etkilemez."),
        new("Hesap ve gizlilik", "Kişisel verilerim güvende mi?",
            "Parolanız şifrelenmiş (hash) olarak saklanır, tüm formlar sahte isteklere karşı korunur ve her kullanıcı yalnızca kendi kayıtlarını görebilir. " +
            "Hekimler sadece kendi hastalarının bilgilerine erişir."),
        new("Hesap ve gizlilik", "Yorumlarda adım nasıl görünür?",
            "Gizliliğiniz için adınız ve soyadınızın baş harfi gösterilir (ör. 'Elif Ş.'). Yorumunuzu dilediğiniz zaman Yorumlar sayfasından silebilirsiniz."),
        new("Hesap ve gizlilik", "Hekim hakkında neden her zaman yorum yazamıyorum?",
            "Yorumların gerçek deneyimleri yansıtması için bir hekimi yalnızca o hekimle tamamlanmış bir muayeneniz varsa puanlayabilirsiniz. " +
            "Klinik hakkında genel yorumu ise her üye yazabilir.")
    ];
}
