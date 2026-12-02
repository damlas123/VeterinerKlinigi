using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Text.RegularExpressions;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Dtos;
using VeterinerKlinigi.Business.Validation;
using VeterinerKlinigi.Entities.Enums;

namespace VeterinerKlinigi.Tests;

/// <summary>
/// Form doğrulama kuralları: zorunlu alanlar, tarih kuralları (geçmişe randevu / gelecekte doğum tarihi),
/// telefon ve e-posta biçimi ve Türkçe hata mesajları. MVC, sunucu tarafında aynı DataAnnotations
/// kurallarını çalıştırır; burada Validator ile doğrudan denetlenir.
/// </summary>
[Collection(nameof(FormValidationTests))] // "Bugün" statik olarak değiştirildiği için paralel çalışmasın
public sealed class FormValidationTests : IDisposable
{
    private static readonly DateOnly Today = new(2026, 12, 2);

    public FormValidationTests()
    {
        TodayComparisonAttribute.Today = () => Today;
        // Uygulama tr-TR kültüründe çalışır (ondalık ayırıcı virgül: "0,01").
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = new CultureInfo("tr-TR");
    }

    public void Dispose()
    {
        TodayComparisonAttribute.Today = () => DateOnly.FromDateTime(DateTime.Today);
    }

    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(model, new ValidationContext(model), results, validateAllProperties: true);
        return results;
    }

    private static string? ErrorFor(object model, string member)
        => Validate(model).FirstOrDefault(r => r.MemberNames.Contains(member))?.ErrorMessage;

    private static PetSaveDto ValidPet() => new()
    {
        Name = "Pamuk",
        Species = PetSpecies.Cat,
        BirthDate = new DateOnly(2023, 5, 1),
        Weight = 4.2m
    };

    // ---------------------------------------------------------------
    // Evcil hayvan formu
    // ---------------------------------------------------------------

    [Fact]
    public void Pet_ValidModel_HasNoErrors()
    {
        Assert.Empty(Validate(ValidPet()));
    }

    [Fact]
    public void Pet_EmptyName_ShowsTurkishRequiredMessage()
    {
        var pet = ValidPet();
        pet.Name = "";

        Assert.Equal("Adı alanı zorunludur.", ErrorFor(pet, nameof(PetSaveDto.Name)));
    }

    [Fact]
    public void Pet_BirthDateInFuture_IsRejected_TodayIsAccepted()
    {
        var pet = ValidPet();

        pet.BirthDate = Today.AddDays(1);
        Assert.Equal("Doğum tarihi gelecekte olamaz.", ErrorFor(pet, nameof(PetSaveDto.BirthDate)));

        pet.BirthDate = Today;
        Assert.Null(ErrorFor(pet, nameof(PetSaveDto.BirthDate)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(151)]
    public void Pet_WeightOutOfRange_ShowsRangeMessage(int weight)
    {
        var pet = ValidPet();
        pet.Weight = weight;

        Assert.Equal("Kilo (kg) 0,01 ile 150 arasında olmalıdır.", ErrorFor(pet, nameof(PetSaveDto.Weight)));
    }

    // ---------------------------------------------------------------
    // Tarih öznitelikleri (randevu formunda [NotInPast] kullanılır)
    // ---------------------------------------------------------------

    [Fact]
    public void NotInPast_RejectsYesterday_AcceptsTodayAndFuture()
    {
        var attribute = new NotInPastAttribute();

        Assert.False(attribute.IsValid(Today.AddDays(-1)));
        Assert.True(attribute.IsValid(Today));
        Assert.True(attribute.IsValid(Today.AddDays(30)));
        Assert.True(attribute.IsValid(Today.ToDateTime(new TimeOnly(10, 0)))); // DateTime da desteklenir
        Assert.True(attribute.IsValid(null)); // boşluk kontrolü [Required]'ın işi
    }

    [Fact]
    public void NotInPast_DefaultMessageUsesFieldName()
    {
        var attribute = new NotInPastAttribute();

        Assert.Equal("Tarih geçmiş bir tarih olamaz.", attribute.FormatErrorMessage("Tarih"));
    }

    [Fact]
    public void NotInFuture_RejectsTomorrow()
    {
        var attribute = new NotInFutureAttribute();

        Assert.False(attribute.IsValid(Today.AddDays(1)));
        Assert.True(attribute.IsValid(Today));
    }

    // ---------------------------------------------------------------
    // Telefon ve e-posta biçimi
    // ---------------------------------------------------------------

    [Theory]
    [InlineData("0555 123 45 67")]
    [InlineData("05551234567")]
    [InlineData("555 123 45 67")]
    [InlineData("+90 555 123 45 67")]
    [InlineData("+90 (555) 123-45-67")]
    [InlineData("0264 000 00 01")] // sabit hat (Sakarya)
    public void Phone_ValidTurkishNumbers_Match(string phone)
    {
        Assert.Matches(new Regex(ValidationPatterns.Phone), phone);
    }

    [Theory]
    [InlineData("123")]
    [InlineData("0555 123 45")]          // eksik hane
    [InlineData("0555 123 45 678")]      // fazla hane
    [InlineData("0155 123 45 67")]       // geçersiz alan kodu
    [InlineData("telefon")]
    public void Phone_InvalidNumbers_DoNotMatch(string phone)
    {
        Assert.DoesNotMatch(new Regex(ValidationPatterns.Phone), phone);
    }

    [Theory]
    [InlineData("uye@pativet.test", true)]
    [InlineData("b241210351@sakarya.edu.tr", true)]
    [InlineData("ad@ornek", false)]       // [EmailAddress] bunu kabul ediyordu
    [InlineData("ad ornek@x.com", false)]
    [InlineData("ad@ornek.c", false)]
    public void Email_Pattern(string email, bool expected)
    {
        Assert.Equal(expected, new Regex(ValidationPatterns.Email).IsMatch(email));
    }

    [Fact]
    public void Clinic_InvalidPhoneAndEmail_ShowTurkishMessages()
    {
        var clinic = new ClinicSaveDto
        {
            Name = "Test Kliniği",
            Address = "Serdivan",
            Phone = "12345",
            Email = "klinik@ornek",
            OpeningTime = new TimeOnly(9, 0),
            ClosingTime = new TimeOnly(18, 0)
        };

        Assert.Equal(ValidationMessages.Phone, ErrorFor(clinic, nameof(ClinicSaveDto.Phone)));
        Assert.Equal(ValidationMessages.Email, ErrorFor(clinic, nameof(ClinicSaveDto.Email)));

        clinic.Phone = "0264 000 00 01";
        clinic.Email = "klinik@pativet.test";
        Assert.Empty(Validate(clinic));
    }
}
