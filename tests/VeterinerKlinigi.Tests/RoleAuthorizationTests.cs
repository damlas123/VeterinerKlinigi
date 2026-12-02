using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VeterinerKlinigi.Business.Abstractions;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Concrete;
using VeterinerKlinigi.Business.Dtos;
using VeterinerKlinigi.Business.Options;
using VeterinerKlinigi.Data.Context;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Constants;
using VeterinerKlinigi.Entities.Enums;
using VeterinerKlinigi.Tests.Infrastructure;

namespace VeterinerKlinigi.Tests;

/// <summary>
/// Rol ve sahiplik kuralları: admin hariç hiçbir rol başka bir rolün işini yapamaz,
/// kimse (URL'deki id'yi değiştirerek de) başka bir kullanıcının kaydını değiştiremez.
/// MVC, REST API ve MCP aynı servisleri kullandığı için kurallar burada tek yerde doğrulanır.
/// Panel erişimi ayrıca her Area'nın taban controller'ındaki [Authorize(Roles = ...)] ile sabitlenir.
/// </summary>
public sealed class RoleAuthorizationTests : IDisposable
{
    private readonly TestDatabase _db = new();
    private readonly List<AppDbContext> _contexts = [];

    public void Dispose()
    {
        _contexts.ForEach(c => c.Dispose());
        _db.Dispose();
    }

    private UnitOfWorkFor New(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        return new UnitOfWorkFor(_db.CreateUnitOfWork(context), user);
    }

    private sealed record UnitOfWorkFor(Data.Repositories.IUnitOfWork Uow, ICurrentUserService User)
    {
        public AppointmentManager Appointments => new(Uow, User, TestDatabase.Clock, Options.Create(new AppointmentOptions()));
        public VaccinationManager Vaccinations => new(Uow, User, TestDatabase.Clock);
        public PetManager Pets => new(Uow, User, TestDatabase.Clock);
    }

    private int AddVaccination(int? veterinarianId)
    {
        using var context = _db.CreateContext();
        var vaccination = new Vaccination
        {
            PetId = _db.Member1PetId,
            VaccineName = "Kuduz",
            VaccinationDate = new DateOnly(2026, 11, 1),
            NextDoseDate = new DateOnly(2027, 11, 1),
            VeterinarianId = veterinarianId,
            CreatedAt = new DateTime(2026, 11, 1)
        };
        context.Vaccinations.Add(vaccination);

        // Hayvan, iki hekimin de hastası olsun (ikisiyle de randevusu var).
        foreach (var vetId in new[] { _db.VetId, _db.Vet2Id })
        {
            context.Appointments.Add(new Appointment
            {
                PetId = _db.Member1PetId, OwnerId = _db.Member1Id, VeterinarianId = vetId,
                ServiceId = vetId == _db.VetId ? _db.ExamServiceId : _db.SurgeryServiceId,
                AppointmentDate = new DateTime(2026, 11, 20, 10, 0, 0), Duration = 30, Price = 750m,
                Status = AppointmentStatus.Completed, CreatedAt = new DateTime(2026, 11, 10)
            });
        }

        context.SaveChanges();
        return vaccination.Id;
    }

    private static VaccinationSaveDto EditDto(int petId) => new()
    {
        PetId = petId, VaccineName = "Değiştirildi", VaccinationDate = new DateOnly(2026, 11, 1)
    };

    // ---------------------------------------------------------------
    // Aşı kayıtları: veteriner sadece kendi kaydını değiştirir
    // ---------------------------------------------------------------

    [Fact]
    public async Task Vaccination_OtherVetsRecord_CannotBeEditedOrDeleted_ButIsVisible()
    {
        var id = AddVaccination(_db.Vet2Id);

        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet).Vaccinations.DeleteAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet).Vaccinations.UpdateAsync(id, EditDto(_db.Member1PetId))).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet).Vaccinations.GetForEditAsync(id)).ErrorType);

        // Görüntüleme serbest (hastasının aşı geçmişi).
        Assert.True((await New(_db.Vet).Vaccinations.GetByIdAsync(id)).IsSuccess);

        await using var context = _db.CreateContext();
        var record = await context.Vaccinations.SingleAsync(v => v.Id == id);
        Assert.Equal("Kuduz", record.VaccineName);
        Assert.Equal(_db.Vet2Id, record.VeterinarianId); // kayıt başka hekime geçmedi
    }

    [Fact]
    public async Task Vaccination_OwnRecord_CanBeEditedAndDeleted_ByThatVet()
    {
        var id = AddVaccination(_db.Vet2Id);

        Assert.True((await New(_db.Vet2).Vaccinations.UpdateAsync(id, EditDto(_db.Member1PetId))).IsSuccess);
        Assert.True((await New(_db.Vet2).Vaccinations.DeleteAsync(id)).IsSuccess);
    }

    [Fact]
    public async Task Vaccination_OtherClinicRecord_OnlyAdminCanChange()
    {
        var id = AddVaccination(veterinarianId: null); // "Başka klinikte yapıldı"

        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet).Vaccinations.DeleteAsync(id)).ErrorType);
        Assert.True((await New(TestDatabase.Admin).Vaccinations.DeleteAsync(id)).IsSuccess);
    }

    [Theory]
    [InlineData("member")]
    [InlineData("secretary")]
    public async Task Vaccination_MemberAndSecretary_CannotWrite(string who)
    {
        var id = AddVaccination(_db.VetId);
        var user = who == "member" ? _db.Member1 : _db.Secretary;

        Assert.Equal(ErrorType.Forbidden, (await New(user).Vaccinations.DeleteAsync(id)).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await New(user).Vaccinations.CreateAsync(EditDto(_db.Member1PetId))).ErrorType);
    }

    // ---------------------------------------------------------------
    // Randevu işlemleri: her rol sadece kendi işini yapar
    // ---------------------------------------------------------------

    private int AddOpenAppointmentToday(int hour = 9)
    {
        using var context = _db.CreateContext();
        var a = new Appointment
        {
            PetId = _db.Member1PetId, OwnerId = _db.Member1Id, VeterinarianId = _db.VetId, ServiceId = _db.ExamServiceId,
            AppointmentDate = new DateTime(2026, 12, 1, hour, 0, 0), Duration = 30, Price = 750m,
            Status = AppointmentStatus.Pending, CreatedAt = new DateTime(2026, 11, 25)
        };
        context.Appointments.Add(a);
        context.SaveChanges();
        return a.Id;
    }

    [Fact]
    public async Task Secretary_CannotCreateApproveRejectOrCancel()
    {
        var id = AddOpenAppointmentToday();
        var secretary = New(_db.Secretary).Appointments;

        var create = await secretary.CreateAsync(new AppointmentSaveDto
        {
            PetId = _db.Member1PetId, ServiceId = _db.ExamServiceId, VeterinarianId = _db.VetId,
            AppointmentDate = new DateTime(2026, 12, 2, 10, 0, 0)
        });
        Assert.Equal(ErrorType.Forbidden, create.ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Secretary).Appointments.ApproveAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Secretary).Appointments.RejectAsync(id, "Sekreter reddedemez")).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await New(_db.Secretary).Appointments.CancelAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Secretary).Appointments.MarkNotCompletedAsync(id)).ErrorType);
    }

    [Fact]
    public async Task Member_CannotDecideOrCheckIn_OwnAppointment()
    {
        var id = AddOpenAppointmentToday();

        Assert.Equal(ErrorType.NotFound, (await New(_db.Member1).Appointments.ApproveAsync(id)).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await New(_db.Member1).Appointments.CheckInAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Member1).Appointments.MarkNotCompletedAsync(id)).ErrorType);
    }

    [Fact]
    public async Task Member_CannotSeeOrCancelAnotherMembersAppointment()
    {
        var id = AddOpenAppointmentToday();

        Assert.Equal(ErrorType.NotFound, (await New(_db.Member2).Appointments.GetDetailAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Member2).Appointments.CancelAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Member2).Appointments.GetForEditAsync(id)).ErrorType);
        Assert.Empty(await New(_db.Member2).Appointments.GetListAsync());
    }

    [Fact]
    public async Task Vet_CannotSeeOrDecideAnotherVetsAppointment()
    {
        var id = AddOpenAppointmentToday();

        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet2).Appointments.GetDetailAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet2).Appointments.ApproveAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet2).Appointments.RejectAsync(id, "Başka hekim")).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await New(_db.Vet2).Appointments.CancelAsync(id)).ErrorType);
        Assert.Empty(await New(_db.Vet2).Appointments.GetListAsync());
    }

    [Fact]
    public async Task Vet_And_Secretary_CannotEditOrDeletePets()
    {
        var dto = new PetSaveDto { Name = "Değişti", Species = PetSpecies.Cat, BirthDate = new DateOnly(2023, 1, 1), Weight = 3m };

        Assert.Equal(ErrorType.NotFound, (await New(_db.Secretary).Pets.UpdateAsync(_db.Member1PetId, dto, null, false)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await New(_db.Vet).Pets.UpdateAsync(_db.Member1PetId, dto, null, false)).ErrorType);
        Assert.False((await New(_db.Secretary).Pets.DeleteAsync(_db.Member1PetId)).IsSuccess);
        Assert.False((await New(_db.Vet).Pets.DeleteAsync(_db.Member1PetId)).IsSuccess);
    }

    // ---------------------------------------------------------------
    // Paneller: her Area sadece kendi rolüne açık (admin hariç kimse başka paneli açamaz)
    // ---------------------------------------------------------------

    public static TheoryData<string, string> AreaRoles => new()
    {
        { "Admin", RoleNames.Admin },
        { "Veterinarian", RoleNames.Veterinarian },
        { "Member", RoleNames.Member },
        { "Secretary", RoleNames.Secretary },
    };

    [Theory]
    [MemberData(nameof(AreaRoles))]
    public void EveryAreaController_IsRestrictedToItsOwnRole(string area, string role)
    {
        var webAssembly = typeof(Web.Infrastructure.NoShowBackgroundService).Assembly;
        var controllers = webAssembly.GetTypes()
            .Where(t => t.Namespace == $"VeterinerKlinigi.Web.Areas.{area}.Controllers" && !t.IsAbstract && t.Name.EndsWith("Controller"))
            .ToList();
        Assert.NotEmpty(controllers);

        Assert.All(controllers, c =>
        {
            // Sınıf (veya taban sınıfı) sadece bu panelin rolüne izin vermeli.
            var roles = c.GetCustomAttributes(typeof(AuthorizeAttribute), inherit: true)
                .Cast<AuthorizeAttribute>().Select(a => a.Roles).ToList();
            Assert.Contains(role, roles);
            Assert.All(roles, r => Assert.Equal(role, r));

            // Hiçbir panel controller'ı veya action'ı [AllowAnonymous] ile kuralı delmemeli.
            Assert.Empty(c.GetCustomAttributes(typeof(AllowAnonymousAttribute), true));
            Assert.All(c.GetMethods(), m => Assert.Empty(m.GetCustomAttributes(typeof(AllowAnonymousAttribute), true)));
        });
    }
}
