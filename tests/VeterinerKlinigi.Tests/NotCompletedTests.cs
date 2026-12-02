using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VeterinerKlinigi.Business.Abstractions;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Concrete;
using VeterinerKlinigi.Business.Options;
using VeterinerKlinigi.Data.Context;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Enums;
using VeterinerKlinigi.Tests.Infrastructure;

namespace VeterinerKlinigi.Tests;

/// <summary>
/// Saati gelen randevunun hekim tarafından kapatılması:
///   muayene yapıldıysa  → muayene notu ile "Tamamlandı"
///   hayvan getirilmediyse → "Tamamlanmadı"
/// "Şimdi" = 1 Aralık 2026 08:00 (TestDatabase).
/// </summary>
public sealed class NotCompletedTests : IDisposable
{
    private static readonly DateTime Past = new(2026, 11, 30, 10, 0, 0);
    private static readonly DateTime Future = new(2026, 12, 2, 10, 0, 0);

    private readonly TestDatabase _db = new();
    private readonly List<AppDbContext> _contexts = [];

    public void Dispose()
    {
        _contexts.ForEach(c => c.Dispose());
        _db.Dispose();
    }

    private AppointmentManager ManagerFor(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        return new AppointmentManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock, Options.Create(new AppointmentOptions()));
    }

    private int AddAppointment(AppointmentStatus status, DateTime date, bool checkedIn = false)
    {
        using var context = _db.CreateContext();
        var appointment = new Appointment
        {
            PetId = _db.Member1PetId,
            OwnerId = _db.Member1Id,
            VeterinarianId = _db.VetId,
            ServiceId = _db.ExamServiceId,
            AppointmentDate = date,
            Duration = 30,
            Price = 750m,
            Status = status,
            CreatedAt = new DateTime(2026, 11, 25, 9, 0, 0),
            CheckedInAt = checkedIn ? date.AddMinutes(-5) : null
        };
        context.Appointments.Add(appointment);
        context.SaveChanges();
        return appointment.Id;
    }

    private async Task<AppointmentStatus> StatusOf(int id)
    {
        await using var context = _db.CreateContext();
        return (await context.Appointments.SingleAsync(a => a.Id == id)).Status;
    }

    [Theory]
    [InlineData(AppointmentStatus.Pending)]
    [InlineData(AppointmentStatus.Approved)]
    public async Task MarkNotCompleted_ByAssignedVet_AfterAppointmentTime_Works(AppointmentStatus status)
    {
        var id = AddAppointment(status, Past);

        var result = await ManagerFor(_db.Vet).MarkNotCompletedAsync(id);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(AppointmentStatus.NotCompleted, await StatusOf(id));
    }

    [Fact]
    public async Task MarkNotCompleted_ByAdmin_Works()
    {
        var id = AddAppointment(AppointmentStatus.Approved, Past);

        Assert.True((await ManagerFor(TestDatabase.Admin).MarkNotCompletedAsync(id)).IsSuccess);
    }

    [Fact]
    public async Task MarkNotCompleted_BeforeAppointmentTime_IsInvalid()
    {
        var id = AddAppointment(AppointmentStatus.Approved, Future);

        var result = await ManagerFor(_db.Vet).MarkNotCompletedAsync(id);

        Assert.Equal(ErrorType.Validation, result.ErrorType);
        Assert.Equal(AppointmentStatus.Approved, await StatusOf(id));
    }

    [Fact]
    public async Task MarkNotCompleted_ByOtherVetOrOwner_ReturnsNotFound()
    {
        var id = AddAppointment(AppointmentStatus.Approved, Past);

        Assert.Equal(ErrorType.NotFound, (await ManagerFor(_db.Vet2).MarkNotCompletedAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await ManagerFor(_db.Member1).MarkNotCompletedAsync(id)).ErrorType);
        Assert.Equal(AppointmentStatus.Approved, await StatusOf(id));
    }

    [Theory]
    [InlineData(AppointmentStatus.Completed)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Rejected)]
    [InlineData(AppointmentStatus.NotCompleted)]
    public async Task MarkNotCompleted_ClosedAppointment_IsInvalid(AppointmentStatus status)
    {
        var id = AddAppointment(status, Past);

        Assert.Equal(ErrorType.Validation, (await ManagerFor(_db.Vet).MarkNotCompletedAsync(id)).ErrorType);
    }

    [Fact]
    public async Task MarkNotCompleted_CheckedInAppointment_IsInvalid()
    {
        // Hasta geldiyse randevu muayene notuyla tamamlanmalı, "Tamamlanmadı" yapılamaz.
        var id = AddAppointment(AppointmentStatus.Approved, Past, checkedIn: true);

        Assert.Equal(ErrorType.Validation, (await ManagerFor(_db.Vet).MarkNotCompletedAsync(id)).ErrorType);
        Assert.Equal(AppointmentStatus.Approved, await StatusOf(id));
    }

    [Fact]
    public async Task MarkNotCompleted_NotifiesOwner()
    {
        var id = AddAppointment(AppointmentStatus.Approved, Past);

        await ManagerFor(_db.Vet).MarkNotCompletedAsync(id);

        await using var context = _db.CreateContext();
        var notification = Assert.Single(context.Notifications);
        Assert.Equal(_db.Member1Id, notification.UserId);
        Assert.Equal("Randevunuza gelmediniz", notification.Title);
    }

    [Fact]
    public async Task Detail_PastAppointmentWithoutCheckIn_OffersOnlyNotCompleted()
    {
        var id = AddAppointment(AppointmentStatus.Pending, Past);

        var vetView = (await ManagerFor(_db.Vet).GetDetailAsync(id)).Data!;
        Assert.False(vetView.CanComplete);      // hasta gelmedi → muayene notu girilemez
        Assert.True(vetView.CanMarkNotCompleted);
        Assert.False(vetView.CanApprove);       // saati geçen randevu onaylanamaz

        var ownerView = (await ManagerFor(_db.Member1).GetDetailAsync(id)).Data!;
        Assert.False(ownerView.CanComplete);
        Assert.False(ownerView.CanMarkNotCompleted);
    }

    [Fact]
    public async Task Detail_CheckedInAppointment_OffersCompleteToVet()
    {
        var id = AddAppointment(AppointmentStatus.Approved, Past, checkedIn: true);

        var vetView = (await ManagerFor(_db.Vet).GetDetailAsync(id)).Data!;

        Assert.True(vetView.CanComplete);
        Assert.False(vetView.CanMarkNotCompleted);
        Assert.False((await ManagerFor(_db.Vet2).GetDetailAsync(id)).IsSuccess); // başka hekim göremez
    }

    [Fact]
    public async Task Detail_FutureAppointment_DoesNotOfferCompleteOrNotCompleted()
    {
        var id = AddAppointment(AppointmentStatus.Approved, Future);

        var detail = (await ManagerFor(_db.Vet).GetDetailAsync(id)).Data!;

        Assert.False(detail.CanComplete);
        Assert.False(detail.CanMarkNotCompleted);
    }
}
