using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Business.Abstractions;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Concrete;
using VeterinerKlinigi.Business.Dtos;
using VeterinerKlinigi.Data.Context;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Enums;
using VeterinerKlinigi.Tests.Infrastructure;

namespace VeterinerKlinigi.Tests;

/// <summary>
/// Ödev şartı: "Tamamlanan her randevu için hekim bir muayene notu girebilecektir."
/// Muayene notu girildiğinde randevu "Tamamlandı" olur; notu sadece randevunun hekimi,
/// sekreterin "Geldi" olarak işaretlediği (hastası gelmiş) açık randevuya, bir kez girebilir.
/// </summary>
public sealed class ExaminationNoteTests : IDisposable
{
    private readonly TestDatabase _db = new();
    private readonly List<AppDbContext> _contexts = [];

    public void Dispose()
    {
        _contexts.ForEach(c => c.Dispose());
        _db.Dispose();
    }

    private ExaminationNoteManager NotesFor(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        return new ExaminationNoteManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock);
    }

    /// <summary>
    /// Testin ihtiyacı olan durumda bir randevuyu doğrudan veritabanına ekler.
    /// "Şimdi" 1 Aralık 2026 08:00; varsayılan randevu bir gün önce (geçmişte), hasta gelmiş ("Geldi" işaretli).
    /// </summary>
    private int AddAppointment(AppointmentStatus status, DateTime? date = null, bool checkedIn = true)
    {
        using var context = _db.CreateContext();
        var appointment = new Appointment
        {
            PetId = _db.Member1PetId,
            OwnerId = _db.Member1Id,
            VeterinarianId = _db.VetId,
            ServiceId = _db.ExamServiceId,
            AppointmentDate = date ?? new DateTime(2026, 11, 30, 10, 0, 0),
            Duration = 30,
            Price = 750m,
            Status = status,
            CreatedAt = new DateTime(2026, 11, 25, 9, 0, 0),
            CheckedInAt = checkedIn ? (date ?? new DateTime(2026, 11, 30, 10, 0, 0)).AddMinutes(-5) : null
        };
        context.Appointments.Add(appointment);
        context.SaveChanges();
        return appointment.Id;
    }

    private static ExaminationNoteSaveDto Note(string diagnosis = "Hafif gastrit") => new()
    {
        Diagnosis = "  " + diagnosis + "  ",
        Treatment = "3 gün diyet mama, bol su",
        Notes = "   "
    };

    [Fact]
    public async Task Complete_ByAssignedVeterinarian_SavesNote_AndMarksAppointmentCompleted()
    {
        var appointmentId = AddAppointment(AppointmentStatus.Approved);

        var result = await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note());

        Assert.True(result.IsSuccess, result.Message);

        await using var context = _db.CreateContext();
        var appointment = await context.Appointments.Include(a => a.ExaminationNote).SingleAsync(a => a.Id == appointmentId);
        Assert.Equal(AppointmentStatus.Completed, appointment.Status);
        Assert.NotNull(appointment.ExaminationNote);
        Assert.Equal(_db.VetId, appointment.ExaminationNote!.VeterinarianId);
        Assert.Equal("Hafif gastrit", appointment.ExaminationNote.Diagnosis); // baştaki/sondaki boşluklar temizlenir
        Assert.Null(appointment.ExaminationNote.Notes);                       // boş not null olarak saklanır
    }

    [Fact]
    public async Task Complete_ByAnotherVeterinarian_ReturnsNotFound_AndLeavesAppointmentUnchanged()
    {
        var appointmentId = AddAppointment(AppointmentStatus.Approved);

        var result = await NotesFor(_db.Vet2).CompleteAppointmentAsync(appointmentId, Note());

        Assert.Equal(ErrorType.NotFound, result.ErrorType);
        await using var context = _db.CreateContext();
        Assert.Equal(AppointmentStatus.Approved, (await context.Appointments.SingleAsync(a => a.Id == appointmentId)).Status);
        Assert.Empty(context.ExaminationNotes);
    }

    [Fact]
    public async Task Complete_ByMemberOrAdmin_IsForbidden()
    {
        var appointmentId = AddAppointment(AppointmentStatus.Approved);

        Assert.Equal(ErrorType.Forbidden, (await NotesFor(_db.Member1).CompleteAppointmentAsync(appointmentId, Note())).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await NotesFor(TestDatabase.Admin).CompleteAppointmentAsync(appointmentId, Note())).ErrorType);
    }

    [Fact]
    public async Task Complete_CheckedInPendingAppointment_IsAllowed()
    {
        // Hasta geldiyse ("Geldi"), onay bekleyen randevu da muayene notuyla tamamlanabilir.
        var appointmentId = AddAppointment(AppointmentStatus.Pending);

        var result = await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note());

        Assert.True(result.IsSuccess, result.Message);
        await using var context = _db.CreateContext();
        Assert.Equal(AppointmentStatus.Completed, (await context.Appointments.SingleAsync(a => a.Id == appointmentId)).Status);
    }

    [Theory]
    [InlineData(AppointmentStatus.Rejected)]
    [InlineData(AppointmentStatus.Cancelled)]
    [InlineData(AppointmentStatus.NotCompleted)]
    public async Task Complete_ClosedAppointment_IsInvalid(AppointmentStatus status)
    {
        var appointmentId = AddAppointment(status);

        var result = await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note());

        Assert.Equal(ErrorType.Validation, result.ErrorType);
    }

    [Fact]
    public async Task Complete_PatientNotCheckedIn_IsInvalid()
    {
        // Sekreter "Geldi" işaretlemeden muayene notu girilemez.
        var appointmentId = AddAppointment(AppointmentStatus.Approved, checkedIn: false);

        var result = await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note());

        Assert.Equal(ErrorType.Validation, result.ErrorType);
        await using var context = _db.CreateContext();
        Assert.Empty(context.ExaminationNotes);
    }

    [Fact]
    public async Task Complete_Twice_SecondAttemptIsRejected()
    {
        var appointmentId = AddAppointment(AppointmentStatus.Approved);
        Assert.True((await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note())).IsSuccess);

        var second = await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note("Başka teşhis"));

        // İlk kayıttan sonra randevu "Tamamlandı" olduğu için ikinci deneme reddedilir.
        Assert.False(second.IsSuccess);
        await using var context = _db.CreateContext();
        Assert.Single(context.ExaminationNotes);
    }

    [Fact]
    public async Task Update_OnlyAuthorVeterinarianCanEdit()
    {
        var appointmentId = AddAppointment(AppointmentStatus.Approved);
        var noteId = (await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note())).Data;

        Assert.Equal(ErrorType.NotFound, (await NotesFor(_db.Vet2).UpdateAsync(noteId, Note("Değiştirilmiş"))).ErrorType);
        Assert.True((await NotesFor(_db.Vet).UpdateAsync(noteId, Note("Kontrol sonrası: iyileşme var"))).IsSuccess);

        var note = await NotesFor(_db.Vet).GetByIdAsync(noteId);
        Assert.Equal("Kontrol sonrası: iyileşme var", note.Data!.Diagnosis);
    }

    [Fact]
    public async Task List_VeterinarianSeesOnlyOwnNotes_AdminSeesAll()
    {
        var appointmentId = AddAppointment(AppointmentStatus.Approved);
        Assert.True((await NotesFor(_db.Vet).CompleteAppointmentAsync(appointmentId, Note())).IsSuccess);

        Assert.Single(await NotesFor(_db.Vet).GetListAsync());
        Assert.Empty(await NotesFor(_db.Vet2).GetListAsync());
        Assert.Empty(await NotesFor(_db.Member1).GetListAsync());
        Assert.Single(await NotesFor(TestDatabase.Admin).GetListAsync());
    }
}
