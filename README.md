# PatiVet — Veteriner Kliniği Randevu ve Hasta Takip Sistemi

| | |
|---|---|
| **Öğrenci Numarası** | b241210351 |
| **Adı Soyadı** | Damla Söylemez |
| **Ders Grubu** | 1B |
| **Ders** | Web Programlama — Sakarya Üniversitesi |
| **GitHub** | https://github.com/damlas123/VeterinerKlinigi |

## Proje hakkında

PatiVet; hayvan sahiplerinin (üyeler) evcil hayvanlarını kaydedip **veteriner, hizmet, tarih ve saat** seçerek randevu aldığı,
**sekreterin** randevu günü gelen hastayı **"Geldi"** olarak işaretlediği, veterinerlerin randevuları onaylayıp **muayene notu ve aşı kaydı**
girdiği, yöneticinin ise **klinik, hizmet, veteriner, kullanıcı ve ciro raporlarını** yönettiği bir ASP.NET Core MVC uygulamasıdır.

Öne çıkanlar:

- **Çakışma kontrollü randevu sistemi:** hizmet süresi, hekimin müsaitliği ve klinik saatleri hesaba katılır; boş saatler canlı listelenir.
- **Uçtan uca randevu akışı:** Bekliyor → Onaylandı → (hasta gelince) Geldi → muayene notuyla Tamamlandı; gelmeyen hasta otomatik **Tamamlanmadı**.
- **Site içi bildirimler:** gelmeyen randevu için hayvan sahibine, hekime ve yöneticiye bildirim (üst menüdeki zil).
- **Dört rol, dört ayrı panel:** Admin, Veteriner, Sekreter, Üye. Admin hariç kimse başka bir panele ya da başkasının kaydına erişemez.
- **REST API** (JWT, DTO, LINQ ile ciro raporu) ve bir yapay zekâ asistanının çağırabileceği **MCP sunucusu** (6 araç).
- **Müşteri yorumları ve yıldız puanı:** üyeler klinik ya da muayene oldukları hekim hakkında 1–5 yıldızlı yorum yazar;
  ortalama puan, yıldız dağılımı ve puana/hekime göre filtreleme vardır. Yönetici uygunsuz yorumu yayından kaldırabilir.
- **Ziyaretçi sayfaları:** gerçek (lisanslı) hayvan fotoğraflarıyla ana sayfa, galeri, sıkça sorulan sorular, iletişim; SEO başlık/açıklamaları,
  Open Graph etiketleri ve erişilebilirlik (klavye, ekran okuyucu etiketleri, "hareketi azalt" desteği).
- **145 otomatik test** (xUnit): randevu kuralları, yetki ve sahiplik kontrolleri, form doğrulamaları, yorum kuralları.

Aynı iş kuralları üç farklı kanaldan kullanılır ve **tek bir yerde (Business katmanı)** yazılmıştır:

```text
  MVC sayfaları (Web)   ─┐
  REST API (/api/...)   ─┼──►  Business katmanı (I*Service → *Manager)  ──►  Data (EF Core)  ──►  SQL Server
  MCP araçları (/mcp)   ─┘     iş kuralları, sahiplik kontrolleri, çakışma kontrolü
```

## Kullanılan teknolojiler

| Alan | Teknoloji |
|---|---|
| Çatı | ASP.NET Core MVC **.NET 10**, C# |
| Veri | Entity Framework Core 10 (Code First, Fluent API, migration), SQL Server / LocalDB, LINQ |
| Kimlik | ASP.NET Core Identity (çerez) + JWT Bearer (API ve MCP) |
| API | REST, DTO, ProblemDetails, OpenAPI dokümanı (`/openapi/v1.json`, geliştirme ortamında) |
| MCP | `ModelContextProtocol.AspNetCore` 2.4.0 (resmî C# SDK), HTTP transport, `/mcp` |
| Arayüz | Bootstrap 5, Bootstrap Icons, jQuery, jQuery Validation (unobtrusive), Chart.js; Young Serif ve IBM Plex Sans yazı tipleri (yerel, OFL) |
| Test | xUnit, EF Core SQLite (in-memory) |
| Mimari | Katmanlı mimari, Dependency Injection, Repository + Unit of Work, Central Package Management |

## Proje yapısı

```text
VeterinerKlinigi.slnx
├── src/VeterinerKlinigi.Entities   → Entity sınıfları, enum'lar, sabitler (RoleNames, FieldLengths)
├── src/VeterinerKlinigi.Data       → AppDbContext, Fluent API ayarları, Migrations, Repository/UnitOfWork, Seed
├── src/VeterinerKlinigi.Business   → Abstract (I*Service), Concrete (*Manager), Dtos, Rules, Security (AccessScopes)
├── src/VeterinerKlinigi.API        → REST controller'ları, JWT üretimi, yetkilendirme politikaları
├── src/VeterinerKlinigi.Web        → Çalışan proje: MVC, Areas (Admin/Veterinarian/Secretary/Member), MCP araçları, Program.cs
├── tests/VeterinerKlinigi.Tests    → xUnit testleri: randevu kuralları, çakışma, geldi/tamamlanmadı akışı, rol ve sahiplik (yetki) kontrolleri
└── docs/                           → Gereksinim analizi, mimari, geliştirme planı, ekran görüntüleri
```

Katman bağımlılıkları tek yönlüdür: `Web → API → Business → Data → Entities`. Ayrıntı: [docs/01](docs/01-gereksinim-analizi-ve-mimari.md), [docs/02](docs/02-solution-ve-proje-yapisi.md), [docs/03](docs/03-entity-ve-dbcontext.md).

### Veritabanı (ER özeti)

```mermaid
erDiagram
    AspNetUsers ||--o{ Pets : "sahibi"
    AspNetUsers ||--o| Veterinarians : "hesabı"
    Clinics ||--o{ Veterinarians : ""
    Clinics ||--o{ Services : ""
    Veterinarians ||--o{ VeterinarianServices : ""
    Services ||--o{ VeterinarianServices : ""
    Veterinarians ||--o{ VeterinarianAvailabilities : "haftalık saatler"
    Pets ||--o{ Appointments : ""
    Veterinarians ||--o{ Appointments : ""
    Services ||--o{ Appointments : ""
    Appointments ||--o| ExaminationNotes : "muayene notu"
    Pets ||--o{ Vaccinations : ""
    Veterinarians |o--o{ Vaccinations : "uygulayan"
    AspNetUsers ||--o{ Notifications : "bildirimleri"
```

Önemli alanlar: `Appointments.Status` (Bekliyor, Onaylandı, Reddedildi, Tamamlandı, İptal Edildi, Tamamlanmadı), `Appointments.CheckedInAt`
(sekreterin "Geldi" işaretlediği an), randevuya hizmetten kopyalanan `Duration` ve `Price` (hizmet sonradan değişse de geçmiş bozulmaz).

## Kurulum

**Gereksinimler:** Visual Studio 2026 (ASP.NET ve web geliştirme iş yükü) veya .NET 10 SDK, SQL Server LocalDB (Visual Studio ile gelir).

1. Depoyu klonlayın ve `VeterinerKlinigi.slnx` dosyasını açın. Başlangıç projesi: **VeterinerKlinigi.Web**.
2. (Önerilir) Kalıcı bir JWT anahtarı tanımlayın. Anahtar **depoya konmaz**, Windows kullanıcı profilindeki user-secrets'ta saklanır:
   ```powershell
   dotnet user-secrets set "Jwt:Key" "en-az-32-karakterlik-gizli-bir-anahtar-yazin-123" --project src/VeterinerKlinigi.Web
   ```
   Tanımlanmazsa uygulama her açılışta geçici bir anahtar üretir (uyarı loglanır; yeniden başlatınca eski token'lar geçersiz olur).
3. **F5** ile çalıştırın. İlk açılışta uygulama kendiliğinden:
   - bekleyen migration'ları uygular (`VeterinerKlinigiDb` veritabanını oluşturur),
   - rolleri (Admin, Veteriner, Sekreter, Uye) ve admin hesabını ekler,
   - örnek verileri (2 klinik, hizmetler, 4 veteriner, 2 üye, 1 sekreter, evcil hayvanlar, randevular, aşılar) ekler.
4. Adres: `https://localhost:7080` (veya `http://localhost:5080`).

Farklı bir SQL Server kullanılacaksa bağlantı dizesi de user-secrets ile verilebilir:
`dotnet user-secrets set "ConnectionStrings:DefaultConnection" "Server=...;Database=VeterinerKlinigiDb;Trusted_Connection=True;TrustServerCertificate=True" --project src/VeterinerKlinigi.Web`

Migration'ı elle uygulamak isterseniz: Package Manager Console → Default project **VeterinerKlinigi.Data** → `Update-Database`.

### Ortam değişkenleri ve ayarlar

Ayarlar `src/VeterinerKlinigi.Web/appsettings.json` dosyasındadır. **Gizli değerler depoya konmaz**; user-secrets veya ortam değişkeni
ile verilir (ortam değişkeninde `:` yerine `__` yazılır, ör. `Jwt__Key`).

| Ayar | Varsayılan | Açıklama |
|---|---|---|
| `ConnectionStrings:DefaultConnection` | LocalDB, `VeterinerKlinigiDb` | SQL Server bağlantı dizesi. Parola içeren dize yalnızca user-secrets / ortam değişkeni ile verilmelidir. |
| `Jwt:Key` | *(yok)* | JWT imzalama anahtarı, en az 32 karakter. Geliştirmede tanımlı değilse geçici anahtar üretilir; üretimde **zorunludur**. |
| `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiryMinutes` | `VeterinerKlinigi`, `VeterinerKlinigi.Clients`, `120` | Token ayarları |
| `Seed:AdminEmail`, `Seed:AdminPassword` | `b241210351@sakarya.edu.tr`, `sau` | İlk açılışta oluşturulan admin hesabı (ödev gereği) |
| `Seed:CreateDemoData`, `Seed:DemoPassword` | `true`, `Demo123!` | Örnek klinik, veteriner, üye ve randevu verileri |
| `Appointment:SlotIntervalMinutes`, `Appointment:MaxDaysAhead` | `15`, `60` | Randevu saat aralığı ve en fazla kaç gün ileriye randevu alınabileceği |
| `ASPNETCORE_ENVIRONMENT` | `Development` (launchSettings) | `Development` dışında hata ayrıntısı gizlenir, HSTS açılır, OpenAPI dokümanı kapanır. |

### Komut satırından çalıştırma

```powershell
git clone https://github.com/damlas123/VeterinerKlinigi.git
cd VeterinerKlinigi
dotnet restore
dotnet build
dotnet test                                                            # 145 test, SQL Server gerekmez
dotnet run --project src/VeterinerKlinigi.Web --launch-profile http   # http://localhost:5080
```

Veritabanı ilk çalıştırmada otomatik oluşturulur. Elle migration uygulamak için (`dotnet tool install --global dotnet-ef` gerekir):
`dotnet ef database update --project src/VeterinerKlinigi.Data --startup-project src/VeterinerKlinigi.Web`

### Sık karşılaşılan sorunlar

| Belirti | Çözüm |
|---|---|
| `Local Database Runtime hatası ... LocalDB instance startup` | LocalDB örneği başka bir oturumda açık kalmış olabilir. `sqllocaldb stop MSSQLLocalDB -k` çalıştırıp uygulamayı yeniden başlatın. |
| Sayfadaki yeni JavaScript/CSS değişikliği görünmüyor | Uygulamayı durdurup yeniden derleyin (sıkıştırılmış statik dosyalar derlemede üretilir), tarayıcıda Ctrl+F5. |
| API'de token'lar uygulama yeniden başlayınca geçersiz oluyor | `Jwt:Key`'i user-secrets ile kalıcı tanımlayın (yukarıda 2. adım). |

## Hazır hesaplar

Uygulama ilk çalıştığında (`Seed:CreateDemoData` açıkken) aşağıdaki hesaplar, hayvanları, geçmiş muayeneleri ve
**müşteri yorumlarıyla** birlikte veritabanına eklenir. Sitedeki yorumların hepsi bu üyelerin hesaplarına bağlıdır.

| Rol | E-posta | Parola |
|---|---|---|
| Admin | `b241210351@sakarya.edu.tr` | `sau` |
| Veteriner | `ayse.yilmaz@pativet.test` · `mehmet.demir@pativet.test` · `zeynep.kaya@pativet.test` · `can.ozturk@pativet.test` | `Demo123!` |
| Üye | `uye@pativet.test` (Pamuk, Karabaş) · `uye2@pativet.test` (Maviş, Tarçın) | `Demo123!` |
| Üye (yorum yazmış) | `zehra.aydin@` (Bal) · `emre.celik@` (Duman) · `deniz.yildiz@` (Fıstık) · `ceren.aksoy@` (Limon) · `oguz.kurt@` (Şans), hepsi `@pativet.test` | `Demo123!` |
| Sekreter | `sekreter@pativet.test` | `Demo123!` |

> Admin parolası ödev gereği `sau`'dur; kayıt formundaki parola kuralları (en az 8 karakter, büyük/küçük harf, rakam) yalnızca yeni kayıtlar için geçerlidir.

## Roller ve ekranlar

| Rol | Yapabildikleri |
|---|---|
| **Ziyaretçi** | Ana sayfa, hizmetler, veteriner listesi/detayı, hakkında, iletişim, kayıt ol, giriş |
| **Üye** | Özet paneli (yaklaşan randevu, aşı hatırlatma), evcil hayvan CRUD (fotoğraf yükleme), randevu sihirbazı (uygun saatler canlı gelir), randevu düzenleme/iptal, aşı takvimi, sağlık geçmişi, bildirimler |
| **Veteriner** | Kişisel **"Bugünüm"** paneli (sıradaki hasta, bekleme salonu, günün programı zaman çizelgesi, aylık istatistikleri), randevu onay/ret, "Geldi" işaretli randevuya muayene notu girip tamamlama, gelmeyen randevuyu "Tamamlanmadı" işaretleme ve yanlışsa düzeltme, hastalar, kendi girdiği aşı kayıtlarını ekle/düzenle/sil, haftalık müsaitlik saatleri |
| **Sekreter** | Bugünün randevu defteri (istatistik kartları), gelen hastayı **"Geldi"** işaretleme, "Tamamlanmadı" kaydını düzeltme (hasta geç geldiyse), tüm randevuları ve hasta kayıtlarını görüntüleme (salt okunur) |
| **Admin** | Genel bakış (istatistik kartları + grafikler), klinik/hizmet/veteriner CRUD, veteriner müsaitlikleri, kullanıcılar (kilitle/aç, hesap silme: geçmişi olan hesap kapatılıp arşivlenir), tüm hayvanlar ve randevular (filtreli, tüm işlemler), aşı kayıtları, ciro raporu |

**Panel erişimi:** Her panel (Area) yalnızca kendi rolüne açıktır (`[Authorize(Roles = ...)]`); örneğin bir üye `/Admin` veya `/Veterinarian`
adresini yazarsa "Erişim reddedildi" sayfasını görür. Bu kural `RoleAuthorizationTests` ile otomatik test edilir.

**Sahiplik kontrolü:** Bir üye başka üyenin hayvanını/randevusunu, bir veteriner başka hekimin randevusunu, hastasını veya aşı kaydını
URL'deki id'yi değiştirerek göremez ve değiştiremez. Bütün sorgular `AccessScopes` filtrelerinden geçer; erişimi olmayan kayıt için
**404** döner (kaydın varlığı bile sızdırılmaz). Aynı kurallar MVC sayfaları, REST API ve MCP araçları için geçerlidir.

## Randevu kuralları (AppointmentManager)

| Kural | Açıklama |
|---|---|
| Geçmiş tarih | Geçmiş bir zamana randevu alınamaz; en fazla 60 gün ileriye alınabilir. |
| Saat aralığı | Başlangıç saatleri 15 dakikalık aralıklara oturur (09:00, 09:15 ...). |
| Bitiş saati | `Bitiş = Başlangıç + hizmet süresi`; süre ve ücret randevuya kopyalanır (hizmet sonradan değişse de geçmiş bozulmaz). |
| Müsaitlik | Randevu, hekimin o günkü müsaitlik aralığının **ve** kliniğin çalışma saatlerinin tamamen içinde olmalıdır. |
| Hizmet–hekim | Hekim seçilen hizmeti verebiliyor olmalıdır; pasif hekim/hizmet/hayvan için randevu alınamaz. |
| **Çakışma** | Aynı hekimin `Bekliyor`/`Onaylandı` randevularıyla **zaman aralığı** kesişemez: `yeniBaşlangıç < mevcutBitiş && mevcutBaşlangıç < yeniBitiş`. Örn. 10:00–10:30 varken 10:15 reddedilir, 10:30 kabul edilir. |
| Hayvan çakışması | Aynı hayvanın aynı saatte iki randevusu olamaz. |
| Eşzamanlılık | Kontrol + kayıt **Serializable** transaction içinde yapılır; iki kişi aynı anda aynı saate basarsa biri reddedilir. |
| Durum akışı | `Bekliyor → Onaylandı / Reddedildi (gerekçe zorunlu) / İptal`, `Onaylandı → Tamamlandı (muayene notuyla) / Tamamlanmadı / İptal`. Saati geçmiş randevu iptal edilemez. |
| Geldi / tamamlama | Hasta gelince sekreter (veya admin) **"Geldi"** işaretler (sadece bugünkü randevular; bekleyen randevu onaylanmış olur). Veteriner muayene notunu **sadece "Geldi" işaretli** randevuya girer ve randevu *Tamamlandı* olur. |
| Gelmeyen hasta | Bitiş saati geçtiği halde "Geldi" işaretlenmeyen randevu, arka plan görevi (5 dakikada bir) tarafından **Tamamlanmadı** yapılır; hayvan sahibine, hekime ve yöneticilere **site içi bildirim** (üst menüdeki zil) gönderilir. Hekim/admin bunu elle de işaretleyebilir. |
| Düzeltme | Hasta geç geldiyse veya kayıt yanlışlıkla kapandıysa hekim, sekreter ya da admin **"Hasta geldi, düzelt"** ile randevuyu tekrar açar; hasta "Geldi" sayılır, hayvan sahibine düzeltme bildirimi gider. |

## REST API

Tüm uçlar JSON döner; hatalar **ProblemDetails** biçimindedir (`400` doğrulama, `401` giriş yok, `403` yetki yok, `404` bulunamadı/erişim yok, `409` çakışma).

| Metot | Uç | Yetki | Açıklama |
|---|---|---|---|
| POST | `/api/auth/token` | Herkes | E-posta + parola → JWT |
| GET | `/api/auth/me` | Giriş | Token sahibinin bilgileri |
| GET | `/api/clinics`, `/api/clinics/{id}` | Herkes | Klinikler |
| GET | `/api/services?clinicId=` , `/api/services/{id}` | Herkes | Hizmetler |
| GET | `/api/veterinarians?clinicId=&serviceId=&specialty=`, `/{id}` | Herkes | Veterinerler (+ müsaitlik) |
| GET | `/api/pets`, `/api/pets/{id}`, `/api/pets/{id}/vaccinations` | Giriş | Rolüne göre görebildiği hayvanlar, aşı takvimi |
| GET | `/api/appointments?search=&status=&from=&to=&veterinarianId=&petId=` | Giriş | Rolüne göre randevular (hayvan/sahip/hizmet/hekim adında arama, durum ve tarih filtresi) |
| GET | `/api/appointments/{id}` | Giriş | Randevu detayı |
| GET | `/api/appointments/available-slots?serviceId=&date=&veterinarianId=` | Giriş | Uygun saatler |
| POST | `/api/appointments` | JWT (Üye/Admin) | Randevu oluştur → `201 Created` |
| POST | `/api/appointments/{id}/approve` · `/reject` · `/cancel` · `/not-completed` · `/reopen` | JWT | Durum değişiklikleri (rol ve sahiplik kontrollü) |
| GET | `/api/reports/revenue?from=&to=&clinicId=` | Admin | **LINQ ile hizmet bazında ciro raporu** |
| GET | `/api/reports/dashboard` | Admin | Dashboard grafik verileri |
| GET | `/api/system/status` | Herkes | Uygulama ve veritabanı durumu |

Okuma uçları tarayıcıdaki oturum çereziyle de çalışır (sayfalardaki grafikler ve randevu sihirbazı bu sayede API'yi kullanır).
**Veri değiştiren uçlar yalnızca JWT kabul eder** — böylece başka bir sitenin, kullanıcının çerezini kullanarak istek atması (CSRF) mümkün olmaz.

**Örnek — token al ve randevu oluştur:**

```http
POST /api/auth/token
Content-Type: application/json

{ "email": "uye@pativet.test", "password": "Demo123!" }
```
```json
{ "accessToken": "eyJhbGciOi...", "tokenType": "Bearer", "expiresAt": "2026-11-25T12:00:00+00:00", "email": "uye@pativet.test", "roles": ["Uye"] }
```
```http
POST /api/appointments
Authorization: Bearer eyJhbGciOi...
Content-Type: application/json

{ "petId": 1, "serviceId": 1, "veterinarianId": 1, "appointmentDate": "2026-11-26T10:00:00", "ownerNote": "İştahsızlık" }
```
Çakışma olursa:
```json
{ "status": 409, "title": "Çakışma", "detail": "Seçilen saat dolu: Vet. Hek. Ayşe Yılmaz hekiminin 10:00-10:30 arasında başka bir randevusu var. 'Genel Muayene' 30 dakika sürdüğü için 10:15-10:45 aralığı bu randevuyla çakışıyor." }
```

Hazır istek örnekleri: [`src/VeterinerKlinigi.Web/VeterinerKlinigi.Web.http`](src/VeterinerKlinigi.Web/VeterinerKlinigi.Web.http) (Visual Studio'da dosyayı açıp "Send request" ile çalıştırılır; Postman ile de aynı istekler atılabilir).

## MCP sunucusu (Model Context Protocol)

Uygulama `/mcp` adresinde bir MCP sunucusu yayınlar. Yapay zekâ asistanları (Claude Desktop, VS Code, MCP Inspector) bu araçları çağırabilir.
Araçlar REST API ile **aynı servisleri** (`IAppointmentService`, `IVaccinationService` ...) kullanır; kural ve sahiplik kontrolleri aynıdır.

| Araç | Açıklama |
|---|---|
| `uygun_saatler` | Hizmet ve tarih için boş hekim/saatleri listeler |
| `asi_takvimi` | Hayvan adı veya id'sine göre aşı geçmişi, yaklaşan ve geciken dozlar |
| `randevu_olustur` | Randevu talebi oluşturur (çakışma kontrolüyle) |
| `hayvanlarim` | Kullanıcının evcil hayvanları |
| `hizmet_listesi` | Hizmetler (id, süre, ücret) |
| `randevularim` | Kullanıcının randevuları (durum filtresiyle) |

**MCP Inspector ile test:**

1. Uygulamayı çalıştırın; giriş yapıp **Profil menüsü → API / MCP** sayfasından token alın (veya `POST /api/auth/token`).
2. Terminal: `npx @modelcontextprotocol/inspector`
3. Inspector'da: Transport **Streamable HTTP**, URL `http://localhost:5080/mcp`,
   Authentication → Header `Authorization`, değer `Bearer <token>` → **Connect**.
4. **Tools → List Tools** ile altı aracı görün; örn. `hizmet_listesi`, ardından `uygun_saatler` (`serviceId=1`, `date=2026-11-26`) ve `randevu_olustur`'u çalıştırın.
   Oluşan randevu, web sitesinde üye panelinde ve veteriner panelinde **Bekliyor** olarak görünür.

Token olmadan `/mcp` çağrılırsa **401** döner. Token'ın sahibi admin tarafından kilitlenirse token süresi dolmadan
REST API ve MCP istekleri de hemen **401** almaya başlar (her istekte hesap durumu kontrol edilir).

> MCP Inspector'ın yeni (2.x) arayüzünde: **Servers → Add Servers** ile `Streamable HTTP` ve `http://localhost:5080/mcp` adresli
> bir sunucu ekleyin, **Settings → Custom Headers** bölümüne `Authorization: Bearer <token>` yazın, ardından sunucunun anahtarını
> açıp **Tools** sekmesine geçin.

**MCP Inspector'dan `asi_takvimi` aracının çağrılması** (üye hesabıyla, `hayvanAdi = Pamuk`):

![MCP Inspector - asi_takvimi](docs/ekran-goruntuleri/12-mcp-inspector-asi-takvimi.png)

## Güvenlik ve doğrulama

- Parolalar Identity ile hash'lenir; 5 hatalı girişte hesap 5 dakika kilitlenir; admin hesapları kilitleyebilir veya silebilir.
- Tüm formlarda **anti-forgery token** (CSRF) otomatik doğrulanır; çerez `HttpOnly` + `SameSite=Lax`.
- Doğrulama hem istemcide (jQuery Validation, Türkçe ondalık desteği) hem sunucuda (DataAnnotations + iş kuralları) yapılır.
- Fotoğraf yükleme: yalnızca JPG/PNG/WEBP, en fazla 2 MB, dosya imzası (magic bytes) kontrolü, rastgele (GUID) dosya adı.
- JWT her istekte doğrulanırken hesabın hâlâ var olduğu ve kilitli olmadığı kontrol edilir (kilitlenen kullanıcının token'ı hemen geçersiz olur).
- Razor çıktıları otomatik HTML-encode edilir (XSS); jQuery ile eklenen metinlerde `.text()` kullanılır.
- Güvenlik başlıkları: `X-Content-Type-Options`, `X-Frame-Options`, `Referrer-Policy`; üretimde HSTS.
- JWT anahtarı ve özel bağlantı dizeleri depoda tutulmaz (user-secrets).

## Testler

Otomatik testler `tests/VeterinerKlinigi.Tests` projesindedir (xUnit). İş servisleri, uygulamanın kendi `AppDbContext`'i ve
Fluent API ayarlarıyla **SQLite in-memory** veritabanı üzerinde çalıştırılır; SQL Server gerekmez.

```powershell
dotnet test
```

| Test sınıfı | Neyi doğrular? |
|---|---|
| `AppointmentRulesTests` | Zaman aralığı çakışması (10:00-10:30 varken 10:15 çakışır, 10:30 çakışmaz), müsaitlik aralığına sığma, 15 dk hizalama, uygun saat üretimi |
| `AppointmentManagerTests` | Randevunun *Bekliyor* olarak oluşması, süre/ücretin hizmetten kopyalanması, hizmet süresiyle çakışma (409), müsaitlik ve klinik saatleri dışı, geçmiş tarih, başka üyenin hayvanı (404), veterinerin randevu açamaması, onay/ret/iptal yetkileri, reddedilen randevunun saati boşaltması, uygun saat listesi |
| `AppointmentFilterTests` | Randevu listesinde hayvan/sahip/hizmet/hekim adında arama, durum ve tarih filtreleri, ters girilen tarihlerin düzeltilmesi, aramanın sahiplik kuralını delmemesi |
| `ExaminationNoteTests` | Muayene notunu sadece randevunun hekiminin, "Geldi" işaretli açık randevuya bir kez girebilmesi; not girilince randevunun *Tamamlandı* olması; notu sadece yazan hekimin düzenleyebilmesi |
| `CheckInAndNoShowTests` | Sekreterin sadece bugünkü randevuda "Geldi" işaretlemesi, gelmeyen randevunun otomatik *Tamamlanmadı* olması ve bildirimlerin doğru kişilere gitmesi, düzeltme ("Hasta geldi, düzelt"), bildirim okundu işaretleme |
| `NotCompletedTests` | "Tamamlanmadı" işaretinin sadece saati geçmiş randevuda ve sadece hekim/admin tarafından yapılabilmesi |
| `FormValidationTests` | Türkçe zorunlu alan mesajları, geçmiş tarihe randevu ve gelecekte doğum tarihi engeli, telefon (05XX XXX XX XX) ve e-posta (alan adı zorunlu) biçimi |
| `AccessScopeTests` | Üyenin sadece kendi hayvanlarını ve aşı takvimini görmesi, id değiştirerek başkasının kaydına erişememesi, veterinerin sadece kendi hastalarını görmesi |
| `ReviewTests` | Sadece üyenin yorum yazabilmesi, 1–5 yıldız ve en az 10 karakter kuralı, hekim yorumu için o hekimle tamamlanmış muayene şartı, aynı hekime ikinci yorumun öncekini güncellemesi, gizlenen yorumun ortalamaya ve listeye girmemesi, silme yetkisi, adın "Elif Ş." biçiminde kısaltılması |
| `RoleAuthorizationTests` | Her panelin sadece kendi rolüne açık olması (hiçbir panel sayfası `[AllowAnonymous]` değil), sekreterin randevu açamaması/onaylayamaması, veterinerin başka hekimin randevusunu ve aşı kaydını değiştirememesi, üyenin başkasının randevusunu görememesi |

### Elle test senaryoları

| # | Senaryo | Beklenen |
|---|---|---|
| 1 | `uye@pativet.test` ile giriş → Yeni randevu → Pamuk, Genel Muayene, yarın | Hekimlerin boş saatleri listelenir |
| 2 | Aynı hekim/saat için ikinci üyeyle (`uye2@`) randevu almayı dene | Saat listede görünmez; API'den denenirse **409** |
| 3 | 10:00–10:30 randevusu varken 10:15'e randevu (API) | **409 Çakışma**; 10:30 başarılı |
| 4 | Üye olarak `/Member/Pets/Details/{başkasının id'si}` | **404** sayfası |
| 5 | Randevu günü sekreter (`sekreter@`) "Geldi" der → veteriner "Muayeneyi tamamla" | Durum **Tamamlandı**, ciro raporuna eklenir |
| 6 | Admin → Raporlar | Hizmet bazında ciro tablosu ve grafik |
| 7 | Token olmadan `POST /api/appointments` | **401** |
| 8 | MCP Inspector → `randevu_olustur` | Randevu oluşur, web panelinde görünür |
| 9 | Kayıt formunda zayıf parola / geçersiz e-posta | Türkçe doğrulama mesajları |
| 10 | Admin → veteriner sil (randevu geçmişi olan) | Silinmez, pasif yapılır |
| 11 | Saati geçmiş, "Geldi" işaretlenmemiş randevu | En geç 5 dk içinde **Tamamlanmadı**; üyenin zilinde "Randevunuza gelmediniz" bildirimi |
| 12 | Üye olarak adres çubuğuna `/Admin` veya `/Secretary` yaz | "Erişim reddedildi" sayfası |
| 13 | `uye@pativet.test` → Yorumlar → 4 yıldız, hekim seç, yorum yaz | Yorum listenin başında "Siz" etiketiyle görünür, ortalama güncellenir |
| 14 | Yorum formundaki hekim listesi | Sadece muayenesi tamamlanmış hekimler çıkar; başka bir hekim gönderilirse "Sadece muayene olduğunuz hekimler hakkında yorum yazabilirsiniz." hatası |
| 15 | Admin → Yorumlar → bir yorumu yayından kaldır | Yorum sitede görünmez, ortalama puan yeniden hesaplanır |

## Ekran görüntüleri

Tüm görüntüler uygulamanın çalışan hâlinden alınmıştır (`docs/ekran-goruntuleri/`).

### Ziyaretçi

| Ana sayfa | Giriş |
|---|---|
| ![Ana sayfa](docs/ekran-goruntuleri/01-ana-sayfa.png) | ![Giriş](docs/ekran-goruntuleri/02-giris.png) |
| **Müşteri yorumları** (puan dağılımı ve filtreler) | **Galeri** |
| ![Müşteri yorumları](docs/ekran-goruntuleri/17-musteri-yorumlari.png) | ![Galeri](docs/ekran-goruntuleri/18-galeri.png) |
| **Sıkça sorulan sorular** | **Veterinerlerimiz** (hekim puanlarıyla) |
| ![SSS](docs/ekran-goruntuleri/19-sss.png) | ![Veterinerlerimiz](docs/ekran-goruntuleri/20-veterinerlerimiz.png) |

### Üye (hayvan sahibi)

| Üye paneli | Evcil hayvanlarım |
|---|---|
| ![Üye paneli](docs/ekran-goruntuleri/03-uye-paneli.png) | ![Evcil hayvanlar](docs/ekran-goruntuleri/04-evcil-hayvanlarim.png) |
| **Randevu sihirbazı** (boş saatler API'den canlı gelir) | **Aşı takvimi** |
| ![Randevu sihirbazı](docs/ekran-goruntuleri/05-randevu-sihirbazi.png) | ![Aşı takvimi](docs/ekran-goruntuleri/06-asi-takvimi.png) |
| **Bildirimler** (zil simgesi) | **Yorum yazma formu** |
| ![Bildirimler](docs/ekran-goruntuleri/15-bildirimler.png) | ![Yorum formu](docs/ekran-goruntuleri/21-yorum-formu.png) |

### Veteriner

| Kişisel panel: sıradaki hasta, bekleme salonu, günün programı | Muayene notu girip tamamlama |
|---|---|
| ![Veteriner paneli](docs/ekran-goruntuleri/07-veteriner-paneli.png) | ![Muayene notu](docs/ekran-goruntuleri/08-muayene-notu.png) |

### Sekreter

| Bugünün randevu defteri ("Geldi" işaretleme) |
|---|
| ![Sekreter paneli](docs/ekran-goruntuleri/13-sekreter-paneli.png) |

### Yönetici (Admin)

| Genel bakış | Ciro raporu (REST API + LINQ) |
|---|---|
| ![Yönetim paneli](docs/ekran-goruntuleri/09-yonetim-paneli.png) | ![Ciro raporu](docs/ekran-goruntuleri/10-ciro-raporu.png) |
| **Randevu listesi** (arama ve filtreler) | **Randevu detayı ve işlemler** |
| ![Randevu listesi](docs/ekran-goruntuleri/16-randevu-listesi.png) | ![Randevu detayı](docs/ekran-goruntuleri/14-randevu-detayi.png) |
| **Yorum denetimi** (yayından kaldır / sil) | |
| ![Yorum denetimi](docs/ekran-goruntuleri/23-yorum-denetimi.png) | |

### Mobil görünüm

Tüm paneller telefon ekranına uyumludur; menü yatay kayar, tablolar kart listesine dönüşür.

<img src="docs/ekran-goruntuleri/22-mobil-ana-sayfa.png" alt="Mobil ana sayfa" width="300" /> <img src="docs/ekran-goruntuleri/11-mobil-veteriner-paneli.png" alt="Mobil veteriner paneli" width="300" />

### Arayüz özellikleri

- Krem, kırık beyaz, antrasit, sıcak bej ve koyu lacivertten oluşan kendi renk paleti; başlıklarda Young Serif, metinlerde IBM Plex Sans yazı tipi; gölgesiz, ince çizgili yüzeyler ve hafif kâğıt dokusu
- Gerçek hayvan fotoğrafları (Wikimedia Commons, Creative Commons lisanslı); her fotoğrafın sahibi ve lisansı sitede
  **Görsel kaynakları** sayfasında ve [`wwwroot/img/KAYNAKLAR.md`](src/VeterinerKlinigi.Web/wwwroot/img/KAYNAKLAR.md) dosyasında yazılıdır
- Her rolün kendi renginde, kenar menülü panel düzeni (mobilde yatay kayan menü), karşılama kartları, istatistik kartları ve Chart.js grafikleri
- Veterinere özel çalışma ekranı: sıradaki hasta, bekleme salonu, zaman çizelgesi şeklinde günün programı
- Üst menüde okunmamış sayısıyla **bildirim zili**
- İşlem sonuçları sağ üstte **toast bildirimi**; silme/iptal/kilitleme gibi geri alınamaz işlemler için **onay penceresi (modal)**
- Listelerde anında **hızlı arama**, randevu listelerinde durum/klinik/hekim/tarih filtreleri
- Form gönderilirken buton kilitlenir ("İşleniyor..."), çift tıklamayla iki kayıt oluşmaz
- Boş durum (kayıt yok), hata (404/403) ve yükleniyor durumları için ayrı tasarımlar
- İstemci tarafı doğrulama mesajları Türkçe; sunucu tarafı kurallarla aynı

## Geliştirme süreci

Proje aşamalar hâlinde geliştirildi; başlangıç planı: [docs/gelistirme-plani.md](docs/gelistirme-plani.md).
Commit geçmişi GitHub'da **10'dan fazla farklı günde** commit içerir (17, 21, 22, 23, 24, 27, 29, 30 Kasım; 2, 3 Aralık 2026 ...).
Kontrol etmek için depo klasöründe:

```bash
git log --date=short --pretty=format:"%ad" | sort -u
```
