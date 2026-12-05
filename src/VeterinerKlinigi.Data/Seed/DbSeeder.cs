using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using VeterinerKlinigi.Data.Context;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Constants;
using VeterinerKlinigi.Entities.Enums;

namespace VeterinerKlinigi.Data.Seed;

/// <summary>
/// Başlangıç verisini (seed) oluşturur: roller, admin hesabı ve örnek veriler.
/// Her adım "yoksa ekle" mantığıyla çalışır; uygulama her açıldığında tekrar çalışsa da
/// aynı kayıtları ikinci kez eklemez.
/// </summary>
public class DbSeeder
{
    private readonly AppDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;
    private readonly TimeProvider _timeProvider;
    private readonly ILogger<DbSeeder> _logger;

    public DbSeeder(
        AppDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager,
        TimeProvider timeProvider,
        ILogger<DbSeeder> logger)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
        _timeProvider = timeProvider;
        _logger = logger;
    }

    private DateTime Now => _timeProvider.GetLocalNow().DateTime;

    public async Task SeedAsync(SeedOptions options)
    {
        await SeedRolesAsync();
        await SeedAdminAsync(options);

        // Örnek veriler sadece veritabanı boşken (hiç klinik yokken) eklenir.
        if (options.CreateDemoData && !await _context.Clinics.AnyAsync())
        {
            await SeedDemoDataAsync(options.DemoPassword);
            _logger.LogInformation("Örnek veriler (klinik, hizmet, veteriner, üye, randevu) eklendi.");
        }

        // Sekreter rolü sonradan eklendi: mevcut veritabanlarında da demo sekreter hesabı oluşsun.
        if (options.CreateDemoData)
        {
            await SeedSecretaryAsync(options.DemoPassword);

            // Yorumlar ve evcil hayvan fotoğrafları da sonradan eklendi; mevcut veritabanlarına da eklenir.
            await SeedReviewsAsync(options.DemoPassword);
            await SeedPetPhotosAsync();
        }
    }

    // ------------------------------------------------------------------
    // MÜŞTERİ YORUMLARI
    // Yorumlar, veritabanındaki gerçek üye hesaplarına bağlıdır. Hekim yorumları sadece o hekimle
    // tamamlanmış randevusu olan üyeler tarafından yazılabildiği için, yeni eklenen üyelerin her biri
    // için bir evcil hayvan, tamamlanmış bir randevu ve muayene notu da oluşturulur.
    // ------------------------------------------------------------------
    private sealed record ReviewSeed(
        string FirstName, string LastName, string Email, string Phone,
        string PetName, PetSpecies Species, string Breed, int PetAgeMonths, decimal Weight,
        string VetEmail, string ServiceName, int DaysAgo, int Hour, string Diagnosis, string Treatment,
        int Rating, string Comment, string? GeneralComment = null, int GeneralRating = 0);

    private static readonly ReviewSeed[] NewCustomers =
    [
        new("Zehra", "Aydın", "zehra.aydin@pativet.test", "0555 000 00 03",
            "Bal", PetSpecies.Dog, "Golden Retriever", 30, 29.5m,
            "ayse.yilmaz@pativet.test", "Genel Muayene", 52, 11, "Kulak kanalında hafif kızarıklık.", "Kulak damlası, 7 gün.",
            5, "Ayşe Hanım Bal'ı çok sakin bir şekilde muayene etti, her adımı tek tek anlattı. Online randevu sayesinde hiç beklemedik."),
        new("Emre", "Çelik", "emre.celik@pativet.test", "0555 000 00 04",
            "Duman", PetSpecies.Cat, "British Shorthair", 42, 5.1m,
            "zeynep.kaya@pativet.test", "Dermatoloji Muayenesi", 37, 14, "Alerjik dermatit.", "Hipoalerjenik mama ve krem.",
            5, "Duman'ın aylardır süren kaşıntısını ilk muayenede çözdüler. Kontrol tarihini panelden takip etmek çok pratik."),
        new("Deniz", "Yıldız", "deniz.yildiz@pativet.test", "0555 000 00 05",
            "Fıstık", PetSpecies.Dog, "Beagle", 60, 12.4m,
            "mehmet.demir@pativet.test", "Diş Taşı Temizliği", 26, 10, "Orta düzey diş taşı.", "Ultrasonik temizlik yapıldı.",
            4, "Diş temizliği sorunsuz geçti, Fıstık aynı gün toparlandı. Ücret biraz yüksek ama işlem çok özenliydi."),
        new("Ceren", "Aksoy", "ceren.aksoy@pativet.test", "0555 000 00 06",
            "Limon", PetSpecies.Cat, "Tekir", 8, 3.2m,
            "can.ozturk@pativet.test", "Karma Aşı", 17, 15, "Aşı öncesi muayene normal.", "Karma aşı uygulandı.",
            4, "Can Bey yavru kedimiz Limon'a çok nazik davrandı. Aşı takvimini sistemden görebilmek büyük kolaylık.",
            "Şube merkezi bir yerde ama otopark bulmak zor. Bunun dışında personel çok ilgili.", 3),
        new("Oğuz", "Kurt", "oguz.kurt@pativet.test", "0555 000 00 07",
            "Şans", PetSpecies.Dog, "Labrador Retriever", 20, 31.0m,
            "mehmet.demir@pativet.test", "Kısırlaştırma", 9, 9, "Operasyon sorunsuz.", "Ağrı kesici 5 gün, dikiş kontrolü 10 gün sonra.",
            5, "Operasyon öncesi ve sonrası her şey net anlatıldı, dikiş kontrolüne kadar telefonla bile bilgi verdiler.")
    ];

    private async Task SeedReviewsAsync(string demoPassword)
    {
        if (await _context.Reviews.AnyAsync())
        {
            return;
        }

        var today = DateOnly.FromDateTime(Now);
        var vets = await _context.Veterinarians.Include(v => v.User).ToListAsync();
        Veterinarian? Vet(string email) => vets.FirstOrDefault(v => v.User.Email == email);

        async Task<Service?> ServiceOf(Veterinarian vet, string name) => await _context.Services
            .FirstOrDefaultAsync(s => s.Name == name && s.VeterinarianServices.Any(vs => vs.VeterinarianId == vet.Id));

        void AddReview(ApplicationUser user, Veterinarian? vet, int rating, string comment, DateTime createdAt)
            => _context.Reviews.Add(new Review
            {
                UserId = user.Id, Veterinarian = vet, Rating = rating, Comment = comment, CreatedAt = createdAt, IsPublished = true
            });

        // ---------- Yeni üyeler: evcil hayvan + tamamlanmış randevu + yorum ----------
        foreach (var item in NewCustomers)
        {
            var vet = Vet(item.VetEmail);
            var service = vet is null ? null : await ServiceOf(vet, item.ServiceName);
            if (vet is null || service is null)
            {
                continue; // Örnek hekimler silinmiş/değiştirilmişse bu yorumu atla.
            }

            var user = await _userManager.FindByEmailAsync(item.Email)
                ?? await NewUserAsync(item.FirstName, item.LastName, item.Email, item.Phone, demoPassword, RoleNames.Member);

            var pet = NewPet(user, item.PetName, item.Species, item.Breed, today.AddMonths(-item.PetAgeMonths), item.Weight);
            var start = today.AddDays(-item.DaysAgo).ToDateTime(new TimeOnly(item.Hour, 0));
            var appointment = NewAppointment(pet, vet, service, start, AppointmentStatus.Completed);
            appointment.CheckedInAt = start.AddMinutes(-10);
            appointment.ExaminationNote = new ExaminationNote
            {
                Veterinarian = vet,
                Diagnosis = item.Diagnosis,
                Treatment = item.Treatment,
                CreatedAt = start.AddMinutes(service.Duration)
            };

            AddReview(user, vet, item.Rating, item.Comment, start.AddDays(1).AddHours(3));
            if (item.GeneralComment is not null)
            {
                AddReview(user, null, item.GeneralRating, item.GeneralComment, start.AddDays(2).AddHours(1));
            }
        }

        // ---------- İlk örnek üyeler (Elif ve Burak): mevcut randevularına göre yorumlar ----------
        var elif = await _userManager.FindByEmailAsync("uye@pativet.test");
        var burak = await _userManager.FindByEmailAsync("uye2@pativet.test");

        if (elif is not null)
        {
            AddReview(elif, null, 5,
                "Pamuk ve Karabaş'ın bütün aşılarını ve muayene notlarını tek ekrandan görebiliyorum. Hatırlatmalar sayesinde hiçbir aşıyı kaçırmadık.",
                Now.AddDays(-10));
            if (Vet("ayse.yilmaz@pativet.test") is { } ayse)
            {
                AddReview(elif, ayse, 5,
                    "Karabaş'ın topallığını hemen fark edip tedavi planını sade bir dille anlattı. Yıllardır güvenle gittiğimiz hekimimiz.",
                    Now.AddDays(-11));
            }
        }

        if (burak is not null)
        {
            if (Vet("zeynep.kaya@pativet.test") is { } zeynep)
            {
                AddReview(burak, zeynep, 5,
                    "Egzotik hayvan bakan hekim bulmak zor; Zeynep Hanım hem Maviş'i hem Tarçın'ı çok iyi tanıyor. Kesinlikle tavsiye ederim.",
                    Now.AddDays(-5));
            }

            if (Vet("can.ozturk@pativet.test") is { } can)
            {
                AddReview(burak, can, 4,
                    "Maviş'in kontrolünü hızlıca yaptı, sorularımızı sabırla yanıtladı. Şubede biraz beklememiz dışında her şey iyiydi.",
                    Now.AddDays(-20));
            }
        }

        await _context.SaveChangesAsync();
        _logger.LogInformation("Örnek müşteri yorumları eklendi.");
    }

    // ------------------------------------------------------------------
    // ÖRNEK EVCİL HAYVAN FOTOĞRAFLARI
    // Fotoğrafı olmayan örnek hayvanlara wwwroot/img/pets altındaki gerçek fotoğraflar atanır.
    // (Lisans bilgileri: wwwroot/img/KAYNAKLAR.md ve /gorsel-kaynaklari sayfası.)
    // ------------------------------------------------------------------
    private static readonly Dictionary<(string OwnerEmail, string PetName), string> SamplePetPhotos = new()
    {
        [("uye@pativet.test", "Pamuk")] = "/img/pets/pamuk.jpg",
        [("uye@pativet.test", "Karabaş")] = "/img/pets/karabas.jpg",
        [("uye2@pativet.test", "Maviş")] = "/img/pets/mavis.jpg",
        [("uye2@pativet.test", "Tarçın")] = "/img/pets/tarcin.jpg",
        [("zehra.aydin@pativet.test", "Bal")] = "/img/pets/bal.jpg",
        [("emre.celik@pativet.test", "Duman")] = "/img/pets/duman.jpg",
        [("deniz.yildiz@pativet.test", "Fıstık")] = "/img/pets/fistik.jpg",
        [("ceren.aksoy@pativet.test", "Limon")] = "/img/pets/limon.jpg",
        [("oguz.kurt@pativet.test", "Şans")] = "/img/pets/sans.jpg"
    };

    private async Task SeedPetPhotosAsync()
    {
        var emails = SamplePetPhotos.Keys.Select(k => k.OwnerEmail).Distinct().ToList();
        var pets = await _context.Pets
            .Where(p => p.PhotoUrl == null && emails.Contains(p.Owner.Email!))
            .Select(p => new { Pet = p, p.Owner.Email })
            .ToListAsync();

        var changed = 0;
        foreach (var row in pets)
        {
            if (SamplePetPhotos.TryGetValue((row.Email!, row.Pet.Name), out var url))
            {
                row.Pet.PhotoUrl = url;
                changed++;
            }
        }

        if (changed > 0)
        {
            await _context.SaveChangesAsync();
        }
    }

    // ------------------------------------------------------------------
    // DEMO SEKRETER HESABI (sekreter@pativet.test)
    // ------------------------------------------------------------------
    public const string DemoSecretaryEmail = "sekreter@pativet.test";

    private async Task SeedSecretaryAsync(string demoPassword)
    {
        if (await _userManager.FindByEmailAsync(DemoSecretaryEmail) is null)
        {
            await NewUserAsync("Selin", "Koç", DemoSecretaryEmail, "0264 000 00 10", demoPassword, RoleNames.Secretary);
            _logger.LogInformation("Demo sekreter hesabı oluşturuldu: {Email}", DemoSecretaryEmail);
        }
    }

    // ------------------------------------------------------------------
    // 1) ROLLER
    // ------------------------------------------------------------------
    private async Task SeedRolesAsync()
    {
        foreach (var roleName in RoleNames.All)
        {
            if (!await _roleManager.RoleExistsAsync(roleName))
            {
                await _roleManager.CreateAsync(new IdentityRole(roleName));
            }
        }
    }

    // ------------------------------------------------------------------
    // 2) ADMIN HESABI  (ödev şartı: ogrencinumarasi@sakarya.edu.tr / sau)
    // ------------------------------------------------------------------
    private async Task SeedAdminAsync(SeedOptions options)
    {
        var admin = await _userManager.FindByEmailAsync(options.AdminEmail);
        if (admin is null)
        {
            admin = new ApplicationUser
            {
                UserName = options.AdminEmail,
                Email = options.AdminEmail,
                EmailConfirmed = true,
                FirstName = "Sistem",
                LastName = "Yöneticisi",
                CreatedAt = Now
            };

            // Ödev, admin parolasının "sau" olmasını istiyor. Bu parola, kayıt olan herkese
            // uyguladığımız güçlü parola politikasına (en az 8 karakter, büyük/küçük harf, rakam)
            // uymaz. Politikayı herkes için gevşetmek yerine SADECE bu hesap için parolayı
            // Identity'nin PasswordHasher'ı ile hash'leyip kaydediyoruz. Parola yine düz metin
            // olarak değil, hash'lenmiş olarak saklanır.
            admin.PasswordHash = _userManager.PasswordHasher.HashPassword(admin, options.AdminPassword);

            var result = await _userManager.CreateAsync(admin);
            EnsureSucceeded(result, "Admin hesabı oluşturulamadı");
            _logger.LogInformation("Admin hesabı oluşturuldu: {Email}", options.AdminEmail);
        }

        if (!await _userManager.IsInRoleAsync(admin, RoleNames.Admin))
        {
            await _userManager.AddToRoleAsync(admin, RoleNames.Admin);
        }
    }

    // ------------------------------------------------------------------
    // 3) ÖRNEK VERİLER
    // Tarihler "bugüne göre" hesaplanır; böylece proje hangi gün açılırsa açılsın
    // yaklaşan aşılar, bekleyen randevular ve geçmiş raporlar anlamlı görünür.
    // ------------------------------------------------------------------
    private async Task SeedDemoDataAsync(string demoPassword)
    {
        var today = DateOnly.FromDateTime(Now);

        // ---------- Klinikler ----------
        var merkez = new Clinic
        {
            Name = "PatiVet Serdivan Veteriner Kliniği",
            Address = "Kemalpaşa Mah. Üniversite Cad. No: 12, Serdivan / Sakarya",
            Phone = "0264 000 00 01",
            Email = "serdivan@pativet.test",
            Description = "Küçük hayvan, egzotik hayvan ve cerrahi hizmetleri sunan, modern ekipmanlarla donatılmış ana kliniğimiz.",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(19, 0)
        };
        var sube = new Clinic
        {
            Name = "PatiVet Adapazarı Şubesi",
            Address = "Çark Cad. No: 45, Adapazarı / Sakarya",
            Phone = "0264 000 00 02",
            Email = "adapazari@pativet.test",
            Description = "Şehir merkezindeki şubemizde muayene, aşı ve bakım hizmetleri verilmektedir.",
            OpeningTime = new TimeOnly(8, 30),
            ClosingTime = new TimeOnly(18, 0)
        };
        _context.Clinics.AddRange(merkez, sube);

        // ---------- Hizmetler ----------
        var genelMuayene = NewService(merkez, "Genel Muayene", "Genel sağlık kontrolü, kilo ve ateş ölçümü, fiziksel muayene.", 30, 750);
        var karmaAsi = NewService(merkez, "Karma Aşı", "Kedi ve köpekler için yıllık karma aşı uygulaması.", 20, 900);
        var kuduzAsi = NewService(merkez, "Kuduz Aşısı", "Yasal zorunlu kuduz aşısı.", 15, 600);
        var kisirlastirma = NewService(merkez, "Kısırlaştırma", "Genel anestezi altında kısırlaştırma operasyonu.", 120, 6500);
        var disTemizligi = NewService(merkez, "Diş Taşı Temizliği", "Ultrasonik diş taşı temizliği ve ağız kontrolü.", 60, 3000);
        var tiras = NewService(merkez, "Tıraş ve Bakım", "Tüy tıraşı, tırnak kesimi, kulak temizliği.", 60, 1200);
        var dermatoloji = NewService(merkez, "Dermatoloji Muayenesi", "Deri ve tüy hastalıklarının muayenesi.", 30, 1000);
        var egzotik = NewService(merkez, "Egzotik Hayvan Muayenesi", "Kuş, tavşan, kemirgen ve sürüngen muayenesi.", 45, 1100);
        var subeMuayene = NewService(sube, "Genel Muayene", "Genel sağlık kontrolü.", 30, 700);
        var subeAsi = NewService(sube, "Karma Aşı", "Kedi ve köpekler için karma aşı.", 20, 850);
        var subeTiras = NewService(sube, "Tıraş ve Bakım", "Tüy tıraşı ve tırnak kesimi.", 45, 1000);

        // ---------- Veterinerler (her biri bir kullanıcı hesabıdır) ----------
        var ayse = await NewVeterinarianAsync(merkez, "Ayşe", "Yılmaz", "ayse.yilmaz@pativet.test",
            "Küçük Hayvan Hekimliği", "Kedi ve köpeklerin koruyucu hekimliği ve aşılama konusunda 10 yıllık deneyim.",
            demoPassword, genelMuayene, karmaAsi, kuduzAsi, dermatoloji);
        var mehmet = await NewVeterinarianAsync(merkez, "Mehmet", "Demir", "mehmet.demir@pativet.test",
            "Cerrahi", "Yumuşak doku cerrahisi ve diş tedavileri.",
            demoPassword, genelMuayene, kisirlastirma, disTemizligi);
        var zeynep = await NewVeterinarianAsync(merkez, "Zeynep", "Kaya", "zeynep.kaya@pativet.test",
            "Dermatoloji ve Egzotik Hayvanlar", "Deri hastalıkları ile kuş, tavşan ve sürüngen hekimliği.",
            demoPassword, dermatoloji, egzotik, genelMuayene, tiras);
        var can = await NewVeterinarianAsync(sube, "Can", "Öztürk", "can.ozturk@pativet.test",
            "Küçük Hayvan Hekimliği", "Şube hekimi; muayene, aşı ve bakım hizmetleri.",
            demoPassword, subeMuayene, subeAsi, subeTiras);

        // ---------- Müsaitlik saatleri ----------
        var weekdays = new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
        foreach (var day in weekdays)
        {
            AddAvailability(ayse, day, 9, 0, 12, 30);
            AddAvailability(ayse, day, 13, 30, 18, 0);
        }
        AddAvailability(mehmet, DayOfWeek.Tuesday, 9, 0, 17, 0);
        AddAvailability(mehmet, DayOfWeek.Thursday, 9, 0, 17, 0);
        AddAvailability(mehmet, DayOfWeek.Saturday, 10, 0, 14, 0);
        foreach (var day in new[] { DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday })
        {
            AddAvailability(zeynep, day, 10, 0, 18, 0);
        }
        foreach (var day in weekdays.Append(DayOfWeek.Saturday))
        {
            AddAvailability(can, day, 8, 30, 12, 0);
            AddAvailability(can, day, 13, 0, 17, 30);
        }

        // ---------- Üyeler ve evcil hayvanlar ----------
        var elif = await NewUserAsync("Elif", "Şahin", "uye@pativet.test", "0555 000 00 01", demoPassword, RoleNames.Member);
        var burak = await NewUserAsync("Burak", "Arslan", "uye2@pativet.test", "0555 000 00 02", demoPassword, RoleNames.Member);

        var pamuk = NewPet(elif, "Pamuk", PetSpecies.Cat, "Van Kedisi", today.AddYears(-3).AddMonths(-2), 4.2m);
        var karabas = NewPet(elif, "Karabaş", PetSpecies.Dog, "Kangal", today.AddYears(-5).AddMonths(-6), 38.5m);
        var mavis = NewPet(burak, "Maviş", PetSpecies.Bird, "Muhabbet Kuşu", today.AddYears(-1).AddMonths(-4), 0.04m);
        var tarcin = NewPet(burak, "Tarçın", PetSpecies.Rabbit, "Hollanda Lop", today.AddYears(-2), 1.8m);

        // ---------- Aşı kayıtları (yaklaşan ve gecikmiş aşılar panelde görünsün) ----------
        AddVaccination(pamuk, ayse, "Karma Aşı (FVRCP)", today.AddDays(-358), today.AddDays(7), "Yıllık tekrar dozu.");
        AddVaccination(pamuk, ayse, "Kuduz Aşısı", today.AddDays(-300), today.AddDays(65), null);
        AddVaccination(pamuk, null, "İç-Dış Parazit Uygulaması", today.AddDays(-80), today.AddDays(10), "Başka bir klinikte yapıldı.");
        AddVaccination(karabas, ayse, "Karma Aşı (DHPPi+L)", today.AddDays(-380), today.AddDays(-15), "Tekrar dozu gecikti.");
        AddVaccination(karabas, ayse, "Kuduz Aşısı", today.AddDays(-200), today.AddDays(165), null);
        AddVaccination(tarcin, zeynep, "RHD Aşısı", today.AddDays(-150), today.AddDays(215), null);

        await _context.SaveChangesAsync();

        // ---------- Randevular ----------
        // Geçmiş, tamamlanmış randevular (raporlar ve muayene geçmişi için).
        var completed = new (int DaysAgo, int Hour, Veterinarian Vet, Service Service, Pet Pet, string Diagnosis, string Treatment)[]
        {
            (150, 10, ayse, genelMuayene, pamuk, "Genel durum iyi.", "Diyet önerisi verildi."),
            (140, 11, mehmet, disTemizligi, karabas, "Diş taşı birikimi.", "Ultrasonik temizlik yapıldı."),
            (120, 14, zeynep, egzotik, mavis, "Gaga uzaması.", "Gaga törpülendi, kalsiyum takviyesi önerildi."),
            (95, 10, ayse, karmaAsi, karabas, "Aşı öncesi muayene normal.", "Karma aşı uygulandı."),
            (80, 15, zeynep, dermatoloji, pamuk, "Hafif mantar enfeksiyonu.", "Antifungal şampuan, 2 hafta."),
            (64, 9, mehmet, kisirlastirma, tarcin, "Operasyon sorunsuz.", "Ağrı kesici 5 gün, dikiş kontrolü 10 gün sonra."),
            (45, 13, zeynep, tiras, karabas, "Tüy keçeleşmesi.", "Tıraş ve bakım yapıldı."),
            (30, 10, ayse, kuduzAsi, pamuk, "Muayene normal.", "Kuduz aşısı uygulandı."),
            (21, 11, can, subeMuayene, mavis, "Rutin kontrol, sağlıklı.", "Öneri yok."),
            (12, 16, ayse, genelMuayene, karabas, "Hafif topallık.", "Antiinflamatuar, 1 hafta istirahat."),
            (6, 10, zeynep, egzotik, tarcin, "Diş kontrolü normal.", "Lifli beslenme önerildi.")
        };

        foreach (var item in completed)
        {
            var start = today.AddDays(-item.DaysAgo).ToDateTime(new TimeOnly(item.Hour, 0));
            var appointment = NewAppointment(item.Pet, item.Vet, item.Service, start, AppointmentStatus.Completed);
            appointment.ExaminationNote = new ExaminationNote
            {
                Veterinarian = item.Vet,
                Diagnosis = item.Diagnosis,
                Treatment = item.Treatment,
                CreatedAt = start.AddMinutes(item.Service.Duration)
            };
        }

        // Geçmişte iptal edilmiş bir randevu.
        var cancelled = NewAppointment(pamuk, zeynep, dermatoloji, today.AddDays(-40).ToDateTime(new TimeOnly(11, 0)), AppointmentStatus.Cancelled);
        cancelled.OwnerNote = "Kaşıntı şikâyeti.";

        // Dün (veya son iş günü) onaylanmış ama henüz tamamlanmamış randevu:
        // Veteriner panelinde "Muayeneyi tamamla" düğmesini denemek için.
        var lastWeekday = LastWeekdayBefore(today);
        NewAppointment(pamuk, ayse, karmaAsi, lastWeekday.ToDateTime(new TimeOnly(15, 0)), AppointmentStatus.Approved);

        // Gelecek randevular (müsaitlik saatlerine uygun günlerde).
        var approved = NewAppointment(pamuk, ayse, genelMuayene, NextDay(today, weekdays).ToDateTime(new TimeOnly(10, 0)), AppointmentStatus.Approved);
        approved.OwnerNote = "Yıllık kontrol.";

        var pending1 = NewAppointment(karabas, mehmet, disTemizligi,
            NextDay(today, DayOfWeek.Tuesday, DayOfWeek.Thursday).ToDateTime(new TimeOnly(14, 0)), AppointmentStatus.Pending);
        pending1.OwnerNote = "Ağız kokusu var.";

        NewAppointment(mavis, zeynep, egzotik,
            NextDay(today, DayOfWeek.Monday, DayOfWeek.Wednesday, DayOfWeek.Friday).ToDateTime(new TimeOnly(11, 0)), AppointmentStatus.Pending);

        var rejected = NewAppointment(karabas, ayse, kuduzAsi,
            NextDay(today, weekdays).AddDays(7).ToDateTime(new TimeOnly(9, 30)), AppointmentStatus.Rejected);
        rejected.RejectionReason = "Kuduz aşısının tekrar zamanı henüz gelmedi.";

        await _context.SaveChangesAsync();
    }

    // ------------------------------------------------------------------
    // Yardımcı metotlar
    // ------------------------------------------------------------------
    private Service NewService(Clinic clinic, string name, string description, int duration, decimal price)
    {
        var service = new Service { Clinic = clinic, Name = name, Description = description, Duration = duration, Price = price };
        _context.Services.Add(service);
        return service;
    }

    private async Task<ApplicationUser> NewUserAsync(string firstName, string lastName, string email, string? phone, string password, string role)
    {
        var user = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            FirstName = firstName,
            LastName = lastName,
            PhoneNumber = phone,
            CreatedAt = Now
        };

        var result = await _userManager.CreateAsync(user, password);
        EnsureSucceeded(result, $"{email} oluşturulamadı");
        await _userManager.AddToRoleAsync(user, role);
        return user;
    }

    private async Task<Veterinarian> NewVeterinarianAsync(Clinic clinic, string firstName, string lastName, string email,
        string specialty, string biography, string password, params Service[] services)
    {
        var user = await NewUserAsync(firstName, lastName, email, null, password, RoleNames.Veterinarian);
        var veterinarian = new Veterinarian
        {
            UserId = user.Id,
            Clinic = clinic,
            FullName = $"Vet. Hek. {firstName} {lastName}",
            Specialty = specialty,
            Biography = biography
        };

        foreach (var service in services)
        {
            veterinarian.VeterinarianServices.Add(new VeterinarianService { Service = service });
        }

        _context.Veterinarians.Add(veterinarian);
        return veterinarian;
    }

    private void AddAvailability(Veterinarian veterinarian, DayOfWeek day, int startHour, int startMinute, int endHour, int endMinute)
    {
        veterinarian.Availabilities.Add(new VeterinarianAvailability
        {
            DayOfWeek = day,
            StartTime = new TimeOnly(startHour, startMinute),
            EndTime = new TimeOnly(endHour, endMinute)
        });
    }

    private Pet NewPet(ApplicationUser owner, string name, PetSpecies species, string breed, DateOnly birthDate, decimal weight)
    {
        var pet = new Pet
        {
            OwnerId = owner.Id,
            Name = name,
            Species = species,
            Breed = breed,
            BirthDate = birthDate,
            Weight = weight,
            CreatedAt = Now
        };
        _context.Pets.Add(pet);
        return pet;
    }

    private void AddVaccination(Pet pet, Veterinarian? veterinarian, string name, DateOnly date, DateOnly? nextDose, string? description)
    {
        pet.Vaccinations.Add(new Vaccination
        {
            Veterinarian = veterinarian,
            VaccineName = name,
            VaccinationDate = date,
            NextDoseDate = nextDose,
            Description = description,
            CreatedAt = Now
        });
    }

    private Appointment NewAppointment(Pet pet, Veterinarian veterinarian, Service service, DateTime start, AppointmentStatus status)
    {
        var appointment = new Appointment
        {
            Pet = pet,
            OwnerId = pet.OwnerId,
            Veterinarian = veterinarian,
            Service = service,
            AppointmentDate = start,
            Duration = service.Duration,
            Price = service.Price,
            Status = status,
            CreatedAt = start < Now ? start.AddDays(-3) : Now
        };
        _context.Appointments.Add(appointment);
        return appointment;
    }

    /// <summary>Yarından itibaren, verilen günlerden birine denk gelen ilk tarih (en az 2 gün sonrası).</summary>
    private static DateOnly NextDay(DateOnly today, params DayOfWeek[] days)
    {
        var date = today.AddDays(2);
        while (!days.Contains(date.DayOfWeek))
        {
            date = date.AddDays(1);
        }
        return date;
    }

    /// <summary>Bugünden önceki son hafta içi günü.</summary>
    private static DateOnly LastWeekdayBefore(DateOnly today)
    {
        var date = today.AddDays(-1);
        while (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
        {
            date = date.AddDays(-1);
        }
        return date;
    }

    private static void EnsureSucceeded(IdentityResult result, string message)
    {
        if (!result.Succeeded)
        {
            var errors = string.Join(", ", result.Errors.Select(e => e.Description));
            throw new InvalidOperationException($"{message}: {errors}");
        }
    }
}
