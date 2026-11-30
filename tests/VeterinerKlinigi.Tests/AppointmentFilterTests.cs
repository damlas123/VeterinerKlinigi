using Microsoft.Extensions.Options;
using VeterinerKlinigi.Business.Abstractions;
using VeterinerKlinigi.Business.Concrete;
using VeterinerKlinigi.Business.Dtos;
using VeterinerKlinigi.Business.Options;
using VeterinerKlinigi.Data.Context;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Enums;
using VeterinerKlinigi.Tests.Infrastructure;

namespace VeterinerKlinigi.Tests;

/// <summary>
/// Randevu listesindeki arama (hayvan / sahip / hizmet / hekim adı), durum ve tarih filtreleri.
/// Admin, Veteriner ve Üye panellerindeki liste ile GET /api/appointments aynı filtreyi kullanır.
/// </summary>
public sealed class AppointmentFilterTests : IDisposable
{
    private readonly TestDatabase _db = new();
    private readonly List<AppDbContext> _contexts = [];

    public AppointmentFilterTests()
    {
        // Pamuk (Elif): 28.11 tamamlandı, 2.12 bekliyor · Maviş (Burak): 2.12 onaylandı
        AddAppointment(_db.Member1PetId, _db.Member1Id, new DateTime(2026, 11, 28, 10, 0, 0), AppointmentStatus.Completed);
        AddAppointment(_db.Member1PetId, _db.Member1Id, new DateTime(2026, 12, 2, 10, 0, 0), AppointmentStatus.Pending);
        AddAppointment(_db.Member2PetId, _db.Member2Id, new DateTime(2026, 12, 2, 11, 0, 0), AppointmentStatus.Approved);
    }

    public void Dispose()
    {
        _contexts.ForEach(c => c.Dispose());
        _db.Dispose();
    }

    private void AddAppointment(int petId, string ownerId, DateTime date, AppointmentStatus status)
    {
        using var context = _db.CreateContext();
        context.Appointments.Add(new Appointment
        {
            PetId = petId,
            OwnerId = ownerId,
            VeterinarianId = _db.VetId,
            ServiceId = _db.ExamServiceId,
            AppointmentDate = date,
            Duration = 30,
            Price = 750m,
            Status = status,
            CreatedAt = new DateTime(2026, 11, 20, 9, 0, 0)
        });
        context.SaveChanges();
    }

    private Task<List<AppointmentDto>> List(ICurrentUserService user, AppointmentFilter filter)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        var manager = new AppointmentManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock, Options.Create(new AppointmentOptions()));
        return manager.GetListAsync(filter);
    }

    [Fact]
    public async Task Search_ByPetName_ReturnsOnlyThatPetsAppointments()
    {
        var result = await List(TestDatabase.Admin, new AppointmentFilter { Search = "Pam" });

        Assert.Equal(2, result.Count);
        Assert.All(result, a => Assert.Equal("Pamuk", a.PetName));
    }

    [Fact]
    public async Task Search_ByOwnerFullName_Works()
    {
        var result = await List(TestDatabase.Admin, new AppointmentFilter { Search = "Burak Test" });

        Assert.Equal("Maviş", Assert.Single(result).PetName);
    }

    [Fact]
    public async Task Search_ByServiceOrVeterinarianName_Works()
    {
        Assert.Equal(3, (await List(TestDatabase.Admin, new AppointmentFilter { Search = "Muayene" })).Count);
        Assert.Equal(3, (await List(TestDatabase.Admin, new AppointmentFilter { Search = "Ayşe" })).Count);
    }

    [Fact]
    public async Task Search_TrimsSpaces_AndEmptySearchReturnsAll()
    {
        Assert.Equal(2, (await List(TestDatabase.Admin, new AppointmentFilter { Search = "  Pamuk  " })).Count);
        Assert.Equal(3, (await List(TestDatabase.Admin, new AppointmentFilter { Search = "   " })).Count);
    }

    [Fact]
    public async Task Search_DoesNotBypassOwnership()
    {
        // Elif, Burak'ın hayvanının adını arasa bile o randevuyu göremez.
        Assert.Empty(await List(_db.Member1, new AppointmentFilter { Search = "Maviş" }));
        Assert.Equal(2, (await List(_db.Member1, new AppointmentFilter())).Count);
    }

    [Fact]
    public async Task Filter_ByStatus()
    {
        var result = await List(TestDatabase.Admin, new AppointmentFilter { Status = AppointmentStatus.Pending });

        var pending = Assert.Single(result);
        Assert.Equal("Pamuk", pending.PetName);
        Assert.Equal(AppointmentStatus.Pending, pending.Status);
    }

    [Fact]
    public async Task Filter_ByDateRange_IncludesWholeEndDay()
    {
        var day = new DateOnly(2026, 12, 2);

        var result = await List(TestDatabase.Admin, new AppointmentFilter { From = day, To = day });

        Assert.Equal(2, result.Count); // 10:00 ve 11:00 randevuları, bitiş günü de dahil
    }

    [Fact]
    public async Task Filter_FromAfterTo_DatesAreSwapped()
    {
        var filter = new AppointmentFilter { From = new DateOnly(2026, 11, 30), To = new DateOnly(2026, 11, 1) };

        var result = await List(TestDatabase.Admin, filter);

        Assert.Equal(new DateTime(2026, 11, 28, 10, 0, 0), Assert.Single(result).AppointmentDate);
        Assert.Equal(new DateOnly(2026, 11, 1), filter.From); // formda da düzeltilmiş tarihler görünür
        Assert.Equal(new DateOnly(2026, 11, 30), filter.To);
    }

    [Fact]
    public async Task Filters_CanBeCombined()
    {
        var result = await List(TestDatabase.Admin, new AppointmentFilter
        {
            Search = "Pamuk",
            Status = AppointmentStatus.Pending,
            From = new DateOnly(2026, 12, 1),
            To = new DateOnly(2026, 12, 31)
        });

        Assert.Equal(new DateTime(2026, 12, 2, 10, 0, 0), Assert.Single(result).AppointmentDate);
    }
}
