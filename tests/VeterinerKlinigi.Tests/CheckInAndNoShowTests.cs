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
/// Sekreter akışı:
///   1) Hasta gelince sekreter "Geldi" işaretler (sadece bugünkü, açık randevular).
///   2) Veteriner muayene notunu ancak "Geldi" işaretli randevuya girer.
///   3) Bitiş saati geçip "Geldi" işaretlenmeyen randevu otomatik "Tamamlanmadı" olur;
///      hayvan sahibine, hekime ve yöneticilere site içi bildirim düşer.
/// "Şimdi" = 1 Aralık 2026 08:00 (TestDatabase).
/// </summary>
public sealed class CheckInAndNoShowTests : IDisposable
{
    private static readonly DateTime TodayLater = new(2026, 12, 1, 9, 0, 0);
    private static readonly DateTime Tomorrow = new(2026, 12, 2, 9, 0, 0);

    private readonly TestDatabase _db = new();
    private readonly List<AppDbContext> _contexts = [];

    public void Dispose()
    {
        _contexts.ForEach(c => c.Dispose());
        _db.Dispose();
    }

    private AppointmentManager AppointmentsFor(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        return new AppointmentManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock, Options.Create(new AppointmentOptions()));
    }

    private ExaminationNoteManager NotesFor(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        return new ExaminationNoteManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock);
    }

    private NotificationManager NotificationsFor(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        return new NotificationManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock);
    }

    private int AddAppointment(DateTime date, AppointmentStatus status = AppointmentStatus.Approved, int duration = 30)
    {
        using var context = _db.CreateContext();
        var appointment = new Appointment
        {
            PetId = _db.Member1PetId,
            OwnerId = _db.Member1Id,
            VeterinarianId = _db.VetId,
            ServiceId = _db.ExamServiceId,
            AppointmentDate = date,
            Duration = duration,
            Price = 750m,
            Status = status,
            CreatedAt = new DateTime(2026, 11, 25, 9, 0, 0)
        };
        context.Appointments.Add(appointment);
        context.SaveChanges();
        return appointment.Id;
    }

    private async Task<Appointment> Load(int id)
    {
        await using var context = _db.CreateContext();
        return await context.Appointments.AsNoTracking().SingleAsync(a => a.Id == id);
    }

    // ---------------------------------------------------------------
    // "Geldi" (check-in)
    // ---------------------------------------------------------------

    [Fact]
    public async Task CheckIn_BySecretary_ForTodaysAppointment_SetsTime()
    {
        var id = AddAppointment(TodayLater);

        var result = await AppointmentsFor(_db.Secretary).CheckInAsync(id);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(TestDatabase.FixedNow.UtcDateTime, (await Load(id)).CheckedInAt);
    }

    [Fact]
    public async Task CheckIn_PendingAppointment_BecomesApproved()
    {
        var id = AddAppointment(TodayLater, AppointmentStatus.Pending);

        await AppointmentsFor(_db.Secretary).CheckInAsync(id);

        Assert.Equal(AppointmentStatus.Approved, (await Load(id)).Status);
    }

    [Fact]
    public async Task CheckIn_ByAdmin_IsAllowed_ByVetOrMember_IsForbidden()
    {
        var id = AddAppointment(TodayLater);

        Assert.Equal(ErrorType.Forbidden, (await AppointmentsFor(_db.Vet).CheckInAsync(id)).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await AppointmentsFor(_db.Member1).CheckInAsync(id)).ErrorType);
        Assert.True((await AppointmentsFor(TestDatabase.Admin).CheckInAsync(id)).IsSuccess);
    }

    [Fact]
    public async Task CheckIn_NotToday_IsInvalid()
    {
        var id = AddAppointment(Tomorrow);

        Assert.Equal(ErrorType.Validation, (await AppointmentsFor(_db.Secretary).CheckInAsync(id)).ErrorType);
        Assert.Null((await Load(id)).CheckedInAt);
    }

    [Theory]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.Rejected)]
    [InlineData(AppointmentStatus.NotCompleted)]
    public async Task CheckIn_ClosedAppointment_IsInvalid(AppointmentStatus status)
    {
        var id = AddAppointment(TodayLater, status);

        Assert.Equal(ErrorType.Validation, (await AppointmentsFor(_db.Secretary).CheckInAsync(id)).ErrorType);
    }

    [Fact]
    public async Task CheckIn_Twice_IsInvalid()
    {
        var id = AddAppointment(TodayLater);
        Assert.True((await AppointmentsFor(_db.Secretary).CheckInAsync(id)).IsSuccess);

        Assert.Equal(ErrorType.Validation, (await AppointmentsFor(_db.Secretary).CheckInAsync(id)).ErrorType);
    }

    [Fact]
    public async Task Secretary_SeesAllAppointments_ButNotOffered_CompleteOrDecide()
    {
        var id = AddAppointment(TodayLater);

        Assert.Single(await AppointmentsFor(_db.Secretary).GetListAsync());
        var detail = (await AppointmentsFor(_db.Secretary).GetDetailAsync(id)).Data!;
        Assert.True(detail.CanCheckIn);
        Assert.False(detail.CanComplete);
        Assert.False(detail.CanApprove);
        Assert.Equal(ErrorType.NotFound, (await AppointmentsFor(_db.Secretary).ApproveAsync(id)).ErrorType);
    }

    [Fact]
    public async Task FullFlow_CheckIn_ThenVetCompletes()
    {
        var id = AddAppointment(TodayLater);

        // Gelmeden önce veteriner tamamlayamaz.
        Assert.False((await AppointmentsFor(_db.Vet).GetDetailAsync(id)).Data!.CanComplete);

        Assert.True((await AppointmentsFor(_db.Secretary).CheckInAsync(id)).IsSuccess);
        Assert.True((await AppointmentsFor(_db.Vet).GetDetailAsync(id)).Data!.CanComplete);

        var note = new Business.Dtos.ExaminationNoteSaveDto { Diagnosis = "Sağlıklı", Treatment = "Kontrol" };
        Assert.True((await NotesFor(_db.Vet).CompleteAppointmentAsync(id, note)).IsSuccess);
        Assert.Equal(AppointmentStatus.Completed, (await Load(id)).Status);
    }

    // ---------------------------------------------------------------
    // Otomatik "Tamamlanmadı" ve bildirimler
    // ---------------------------------------------------------------

    [Fact]
    public async Task ProcessNoShows_EndedWithoutCheckIn_BecomesNotCompleted_AndNotifiesOwnerVetAndAdmins()
    {
        var ended = AddAppointment(new DateTime(2026, 12, 1, 7, 0, 0));            // 07:00-07:30, bitti
        var stillRunning = AddAppointment(new DateTime(2026, 12, 1, 7, 45, 0));    // 07:45-08:15, sürüyor
        var future = AddAppointment(TodayLater);

        var count = await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync();

        Assert.Equal(1, count);
        Assert.Equal(AppointmentStatus.NotCompleted, (await Load(ended)).Status);
        Assert.Equal(AppointmentStatus.Approved, (await Load(stillRunning)).Status);
        Assert.Equal(AppointmentStatus.Approved, (await Load(future)).Status);

        await using var context = _db.CreateContext();
        var recipients = await context.Notifications.Select(n => n.UserId).OrderBy(u => u).ToListAsync();
        Assert.Equal(new[] { _db.AdminUserId, _db.Member1Id, _db.VetUserId }.OrderBy(u => u), recipients);
    }

    [Fact]
    public async Task ProcessNoShows_CheckedInOrClosedAppointments_AreNotTouched()
    {
        var checkedIn = AddAppointment(new DateTime(2026, 12, 1, 7, 0, 0));
        await using (var context = _db.CreateContext())
        {
            var a = await context.Appointments.SingleAsync(x => x.Id == checkedIn);
            a.CheckedInAt = new DateTime(2026, 12, 1, 6, 55, 0);
            await context.SaveChangesAsync();
        }
        var completed = AddAppointment(new DateTime(2026, 11, 30, 10, 0, 0), AppointmentStatus.Completed);
        var cancelled = AddAppointment(new DateTime(2026, 11, 30, 11, 0, 0), AppointmentStatus.Cancelled);

        Assert.Equal(0, await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync());
        Assert.Equal(AppointmentStatus.Approved, (await Load(checkedIn)).Status);
        Assert.Equal(AppointmentStatus.Completed, (await Load(completed)).Status);
        Assert.Equal(AppointmentStatus.Cancelled, (await Load(cancelled)).Status);
    }

    [Fact]
    public async Task ProcessNoShows_RunningTwice_DoesNotDuplicateNotifications()
    {
        AddAppointment(new DateTime(2026, 12, 1, 7, 0, 0));

        await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync();
        await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync();

        await using var context = _db.CreateContext();
        Assert.Equal(3, await context.Notifications.CountAsync()); // sahip + hekim + 1 yönetici
    }

    [Fact]
    public async Task Notifications_EachUserSeesOnlyOwn_AndCanMarkRead()
    {
        AddAppointment(new DateTime(2026, 12, 1, 7, 0, 0));
        await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync();

        var ownerNotifications = NotificationsFor(_db.Member1);
        var mine = await ownerNotifications.GetMineAsync();
        var notification = Assert.Single(mine);
        Assert.Equal("Randevunuza gelmediniz", notification.Title);
        Assert.Equal(1, await NotificationsFor(_db.Member1).GetUnreadCountAsync());

        // Başka bir kullanıcı bu bildirimi okundu yapamaz.
        Assert.Equal(ErrorType.NotFound, (await NotificationsFor(_db.Member2).MarkReadAsync(notification.Id)).ErrorType);
        Assert.Empty(await NotificationsFor(_db.Member2).GetMineAsync());

        var open = await NotificationsFor(_db.Member1).MarkReadAsync(notification.Id);
        Assert.True(open.IsSuccess);
        Assert.StartsWith("/Member/Appointments/Details/", open.Data);
        Assert.Equal(0, await NotificationsFor(_db.Member1).GetUnreadCountAsync());
    }

    // ---------------------------------------------------------------
    // "Tamamlanmadı" kaydını düzeltme (hasta geç geldi / yanlışlıkla kapandı)
    // ---------------------------------------------------------------

    [Fact]
    public async Task Reopen_NotCompleted_BecomesApprovedAndCheckedIn_ThenVetCanComplete()
    {
        var id = AddAppointment(new DateTime(2026, 12, 1, 7, 0, 0));
        await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync();
        Assert.True((await AppointmentsFor(_db.Vet).GetDetailAsync(id)).Data!.CanReopen);

        var result = await AppointmentsFor(_db.Secretary).ReopenNotCompletedAsync(id);

        Assert.True(result.IsSuccess, result.Message);
        var appointment = await Load(id);
        Assert.Equal(AppointmentStatus.Approved, appointment.Status);
        Assert.NotNull(appointment.CheckedInAt);
        Assert.True((await AppointmentsFor(_db.Vet).GetDetailAsync(id)).Data!.CanComplete);

        // Düzeltilen randevu, arka plan görevi tekrar çalışınca yeniden "Tamamlanmadı" olmaz (hasta geldi).
        Assert.Equal(0, await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync());

        // Hayvan sahibine düzeltme bildirimi gider.
        await using var context = _db.CreateContext();
        Assert.Contains(await context.Notifications.Where(n => n.UserId == _db.Member1Id).Select(n => n.Title).ToListAsync(),
            t => t == "Randevu kaydınız düzeltildi");
    }

    [Fact]
    public async Task Reopen_ByOtherVetOrOwner_IsNotAllowed()
    {
        var id = AddAppointment(new DateTime(2026, 12, 1, 7, 0, 0), AppointmentStatus.NotCompleted);

        Assert.Equal(ErrorType.NotFound, (await AppointmentsFor(_db.Vet2).ReopenNotCompletedAsync(id)).ErrorType);
        Assert.Equal(ErrorType.NotFound, (await AppointmentsFor(_db.Member1).ReopenNotCompletedAsync(id)).ErrorType);
        Assert.False((await AppointmentsFor(_db.Member1).GetDetailAsync(id)).Data!.CanReopen);
        Assert.True((await AppointmentsFor(_db.Vet).ReopenNotCompletedAsync(id)).IsSuccess);
    }

    [Fact]
    public async Task Reopen_OnlyForNotCompleted()
    {
        var id = AddAppointment(new DateTime(2026, 11, 30, 10, 0, 0), AppointmentStatus.Completed);

        Assert.Equal(ErrorType.Validation, (await AppointmentsFor(TestDatabase.Admin).ReopenNotCompletedAsync(id)).ErrorType);
    }

    [Fact]
    public async Task Reopen_PastDay_UsesAppointmentTimeAsArrival()
    {
        var date = new DateTime(2026, 11, 30, 10, 0, 0);
        var id = AddAppointment(date, AppointmentStatus.NotCompleted);

        await AppointmentsFor(TestDatabase.Admin).ReopenNotCompletedAsync(id);

        Assert.Equal(date, (await Load(id)).CheckedInAt);
    }

    [Fact]
    public async Task Notifications_MarkAllRead()
    {
        AddAppointment(new DateTime(2026, 12, 1, 6, 0, 0));
        AddAppointment(new DateTime(2026, 12, 1, 7, 0, 0));
        await AppointmentsFor(TestDatabase.Admin).ProcessNoShowsAsync();
        Assert.Equal(2, await NotificationsFor(_db.Vet).GetUnreadCountAsync());

        await NotificationsFor(_db.Vet).MarkAllReadAsync();

        Assert.Equal(0, await NotificationsFor(_db.Vet).GetUnreadCountAsync());
        Assert.Equal(2, await NotificationsFor(TestDatabase.Admin).GetUnreadCountAsync()); // başkasınınkiler etkilenmez
    }
}
