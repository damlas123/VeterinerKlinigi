namespace VeterinerKlinigi.Web.Models;

/// <summary>Sitede kullanılan bir fotoğraf ve lisans bilgisi.</summary>
/// <param name="Url">wwwroot altındaki yol (ör. /img/pets/pamuk.jpg).</param>
/// <param name="Alt">Ekran okuyucular için açıklayıcı metin.</param>
/// <param name="Caption">Galeride görünen kısa bilgi notu.</param>
public record SitePhoto(string Url, string Alt, string Caption, string Author, string License, string LicenseUrl, string SourceUrl);

/// <summary>
/// Sitedeki gerçek hayvan fotoğraflarının listesi. Tüm fotoğraflar Wikimedia Commons'tan,
/// Creative Commons (CC BY / CC BY-SA) veya kamu malı (CC0) lisansıyla alınmıştır.
/// CC BY ve CC BY-SA lisansları fotoğrafçının adının ve lisansın belirtilmesini şart koşar;
/// bu bilgiler /gorsel-kaynaklari sayfasında ve wwwroot/img/KAYNAKLAR.md dosyasında gösterilir.
/// </summary>
public static class PhotoCatalog
{
    private const string BySa4 = "https://creativecommons.org/licenses/by-sa/4.0/";
    private const string BySa3 = "https://creativecommons.org/licenses/by-sa/3.0/";
    private const string BySa2 = "https://creativecommons.org/licenses/by-sa/2.0/";
    private const string By4 = "https://creativecommons.org/licenses/by/4.0/";
    private const string By2 = "https://creativecommons.org/licenses/by/2.0/";
    private const string Cc0 = "https://creativecommons.org/publicdomain/zero/1.0/";
    private const string Commons = "https://commons.wikimedia.org/wiki/";

    public static SitePhoto Hero { get; } = new("/img/photos/hero-muayene.jpg",
        "Mavi önlüklü veteriner hekim, muayene masasındaki beyaz Malta köpeğini stetoskopla dinliyor",
        "Her muayenede kalp ve akciğer sesleri dinlenir.",
        "Nenad Stojkovic", "CC BY 2.0", By2,
        Commons + "File:Close-up_of_a_veterinarian_examining_a_maltese_dog_with_a_stethoscope._(51687314898).jpg");

    public static SitePhoto CatExam { get; } = new("/img/photos/kedi-muayene.jpg",
        "Turuncu tekir kedi, veteriner tarafından stetoskopla muayene ediliyor",
        "Kediler için sakin, ayrı muayene saatleri",
        "Veterinarian Pet Alliance", "CC BY 4.0", By4,
        Commons + "File:Stethoscope_examination_of_an_orange_cat_in_Newark,_New_Jersey.jpg");

    public static SitePhoto KittenExam { get; } = new("/img/photos/yavru-kedi-muayene.jpg",
        "Yavru kedi, havluyla kaplı muayene masasında nazikçe tutuluyor",
        "Yavru kontrolü: ilk aşılar 8. haftada başlar",
        "Veterinarian Pet Alliance", "CC BY 4.0", By4,
        Commons + "File:Kitten_supported_on_a_towel-covered_examination_table_in_Newark,_New_Jersey.jpg");

    public static SitePhoto GoldenPortrait { get; } = new("/img/photos/golden-portre.jpg",
        "Kameraya bakan Golden Retriever köpeğin portresi",
        "Büyük ırklarda yıllık eklem kontrolü önerilir",
        "Dietmar Rabich", "CC BY-SA 4.0", BySa4,
        Commons + "File:D%C3%BClmen,_Hausd%C3%BClmen,_Golden_Retriever_--_2022_--_5530.jpg");

    public static SitePhoto Kittens { get; } = new("/img/photos/yavru-kediler.jpg",
        "Bir aylık iki yavru kedi yan yana",
        "1 aylık yavrular: parazit uygulaması zamanı",
        "0x010C", "CC BY-SA 2.0", BySa2,
        Commons + "File:1-month-old_kittens_32.jpg");

    /// <summary>Örnek üyelerin evcil hayvan fotoğrafları (DbSeeder bu yolları kullanır).</summary>
    public static IReadOnlyList<SitePhoto> Pets { get; } =
    [
        new("/img/pets/pamuk.jpg", "Beyaz tüylü Van kedisi Pamuk", "Pamuk · Van kedisi", "Yusuf Bayezit", "CC BY-SA 4.0", BySa4,
            Commons + "File:Van_Kedisi_01.jpg"),
        new("/img/pets/karabas.jpg", "Kangal köpeği Karabaş çimenlerin üzerinde", "Karabaş · Kangal", "Zeynel Cebeci (kırpıldı)", "CC BY-SA 4.0", BySa4,
            Commons + "File:Anatolian_Shepherd_Dog_-_Kangal_k%C3%B6pe%C4%9Fi_01.jpg"),
        new("/img/pets/mavis.jpg", "Mavi-beyaz muhabbet kuşu Maviş dalda", "Maviş · Muhabbet kuşu", "H. Zell", "CC BY-SA 3.0", BySa3,
            Commons + "File:Melopsittacus_undulatus_-_Vogelpark_Steinen_01.jpg"),
        new("/img/pets/tarcin.jpg", "Sarkık kulaklı Hollanda Lop tavşanı Tarçın", "Tarçın · Hollanda Lop", "Harold Cecchetti", "CC BY-SA 4.0", BySa4,
            Commons + "File:Holland_lop_rabbit.jpg"),
        new("/img/pets/bal.jpg", "Golden Retriever Bal", "Bal · Golden Retriever", "Dietmar Rabich", "CC BY-SA 4.0", BySa4,
            Commons + "File:D%C3%BClmen,_Hausd%C3%BClmen,_Golden_Retriever_--_2022_--_5945.jpg"),
        new("/img/pets/duman.jpg", "Gri British Shorthair kedi Duman oturuyor", "Duman · British Shorthair", "PantheraLeo1359531", "CC BY 4.0", By4,
            Commons + "File:Sitzende_graue_Mieze_20201026_DSC5103.jpg"),
        new("/img/pets/fistik.jpg", "Beagle köpeği Fıstık", "Fıstık · Beagle", "Trougnouf (Benoit Brummer)", "CC BY 4.0", By4,
            Commons + "File:Beagle_in_Viroinval_(DSC04556).jpg"),
        new("/img/pets/limon.jpg", "Etrafı izleyen genç tekir kedi Limon", "Limon · Tekir", "W.carter", "CC0 (kamu malı)", Cc0,
            Commons + "File:Young_tabby_cat_keeping_watch.jpg"),
        new("/img/pets/sans.jpg", "Labrador Retriever Şans'ın portresi", "Şans · Labrador Retriever", "Dktue", "CC0 (kamu malı)", Cc0,
            Commons + "File:Portrait_of_a_labrador_retriever.jpg")
    ];

    /// <summary>Galeri sayfasının sırası ve yerleşimi (tall: iki satır yüksek, wide: iki sütun geniş).</summary>
    public static IReadOnlyList<(SitePhoto Photo, string Layout)> Gallery { get; } =
    [
        (Hero, "is-wide"),
        (Pets[0], "is-tall"),
        (CatExam, ""),
        (Pets[2], ""),
        (Pets[1], "is-wide"),
        (KittenExam, "is-tall"),
        (Pets[3], ""),
        (GoldenPortrait, ""),
        (Pets[5], ""),
        (Kittens, "is-wide"),
        (Pets[6], ""),
        (Pets[7], "")
    ];

    /// <summary>Kaynaklar sayfası için tüm fotoğraflar (tekrarsız).</summary>
    public static IReadOnlyList<SitePhoto> All { get; } =
        new[] { Hero, CatExam, KittenExam, GoldenPortrait, Kittens }.Concat(Pets).DistinctBy(p => p.Url).ToList();
}
