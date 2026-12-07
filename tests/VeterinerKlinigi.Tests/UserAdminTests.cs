using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using VeterinerKlinigi.Business.Abstractions;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Business.Concrete;
using VeterinerKlinigi.Data.Context;
using VeterinerKlinigi.Entities;
using VeterinerKlinigi.Entities.Enums;
using VeterinerKlinigi.Tests.Infrastructure;

namespace VeterinerKlinigi.Tests;

/// <summary>
/// Admin kullanıcı silme: sadece admin yapabilir, kendi hesabı / admin / veteriner hesapları silinemez,
/// geçmişi olmayan hesap tamamen silinir, randevu geçmişi olan hesap kapatılıp arşivlenir.
/// </summary>
public sealed class UserAdminTests : IDisposable
{
    private readonly TestDatabase _db = new();
    private readonly List<IDisposable> _disposables = [];

    public void Dispose()
    {
        _disposables.ForEach(d => d.Dispose());
        _db.Dispose();
    }

    private UserAdminManager ManagerFor(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        var userManager = new UserManager<ApplicationUser>(
            new UserStore<ApplicationUser>(context),
            Options.Create(new IdentityOptions()),
            new PasswordHasher<ApplicationUser>(),
            [], [],
            new UpperInvariantLookupNormalizer(),
            new IdentityErrorDescriber(),
            null!,
            NullLogger<UserManager<ApplicationUser>>.Instance);
        _disposables.Add(userManager);
        _disposables.Add(context);
        return new UserAdminManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock, userManager);
    }

    private AppDbContext Read()
    {
        var context = _db.CreateContext();
        _disposables.Add(context);
        return context;
    }

    [Fact]
    public async Task Non_admin_cannot_delete_users()
    {
        var result = await ManagerFor(_db.Secretary).DeleteAsync(_db.Member2Id);

        Assert.Equal(ErrorType.Forbidden, result.ErrorType);
        Assert.True(await Read().Users.AnyAsync(u => u.Id == _db.Member2Id));
    }

    [Fact]
    public async Task Admin_cannot_delete_self_admins_or_veterinarians()
    {
        var self = new TestCurrentUser(_db.AdminUserId, null, Entities.Constants.RoleNames.Admin);
        Assert.Equal(ErrorType.Validation, (await ManagerFor(self).DeleteAsync(_db.AdminUserId)).ErrorType);

        var otherAdmin = new TestCurrentUser("another-admin", null, Entities.Constants.RoleNames.Admin);
        Assert.Equal(ErrorType.Validation, (await ManagerFor(otherAdmin).DeleteAsync(_db.AdminUserId)).ErrorType);

        var vetResult = await ManagerFor(TestDatabase.Admin).DeleteAsync(_db.VetUserId);
        Assert.Equal(ErrorType.Validation, vetResult.ErrorType);
        Assert.True(await Read().Veterinarians.AnyAsync(v => v.UserId == _db.VetUserId));
    }

    [Fact]
    public async Task Missing_user_returns_not_found()
    {
        var result = await ManagerFor(TestDatabase.Admin).DeleteAsync("yok-boyle-biri");

        Assert.Equal(ErrorType.NotFound, result.ErrorType);
    }

    [Fact]
    public async Task User_without_history_is_deleted_with_pets_reviews_and_notifications()
    {
        using (var context = _db.CreateContext())
        {
            context.Reviews.Add(new Review { UserId = _db.Member2Id, Rating = 4, Comment = "Güzel bir klinik.", CreatedAt = TestDatabase.FixedNow.UtcDateTime });
            context.Notifications.Add(new Notification { UserId = _db.Member2Id, Title = "Merhaba", Message = "Hoş geldiniz", CreatedAt = TestDatabase.FixedNow.UtcDateTime });
            context.Pets.Find(_db.Member2PetId)!.PhotoUrl = "/uploads/pets/mavis.jpg";
            context.SaveChanges();
        }

        var result = await ManagerFor(TestDatabase.Admin).DeleteAsync(_db.Member2Id);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(DeleteOutcome.Deleted, result.Data!.Outcome);
        Assert.Equal(["/uploads/pets/mavis.jpg"], result.Data.PhotoUrls);

        var db = Read();
        Assert.False(await db.Users.AnyAsync(u => u.Id == _db.Member2Id));
        Assert.False(await db.Pets.AnyAsync(p => p.OwnerId == _db.Member2Id));
        Assert.False(await db.Reviews.AnyAsync(r => r.UserId == _db.Member2Id));
        Assert.False(await db.Notifications.AnyAsync(n => n.UserId == _db.Member2Id));

        // Diğer kullanıcıların kayıtları etkilenmez.
        Assert.True(await db.Pets.AnyAsync(p => p.Id == _db.Member1PetId));
    }

    [Fact]
    public async Task User_with_appointment_history_is_locked_and_archived_instead_of_deleted()
    {
        using (var context = _db.CreateContext())
        {
            context.Appointments.Add(new Appointment
            {
                PetId = _db.Member1PetId, OwnerId = _db.Member1Id, VeterinarianId = _db.VetId, ServiceId = _db.ExamServiceId,
                AppointmentDate = new DateTime(2026, 11, 20, 10, 0, 0), Duration = 30, Price = 750m,
                Status = AppointmentStatus.Completed, CreatedAt = new DateTime(2026, 11, 18, 9, 0, 0)
            });
            context.Reviews.Add(new Review { UserId = _db.Member1Id, Rating = 5, Comment = "Çok ilgililer.", CreatedAt = TestDatabase.FixedNow.UtcDateTime });
            context.SaveChanges();
        }

        var result = await ManagerFor(TestDatabase.Admin).DeleteAsync(_db.Member1Id);

        Assert.True(result.IsSuccess, result.Message);
        Assert.Equal(DeleteOutcome.Archived, result.Data!.Outcome);

        var db = Read();
        var user = await db.Users.SingleAsync(u => u.Id == _db.Member1Id);
        Assert.True(user.LockoutEnd > TestDatabase.FixedNow);
        Assert.False((await db.Pets.SingleAsync(p => p.Id == _db.Member1PetId)).IsActive);
        Assert.False(await db.Reviews.AnyAsync(r => r.UserId == _db.Member1Id && r.IsPublished));
        Assert.Equal(1, await db.Appointments.CountAsync(a => a.OwnerId == _db.Member1Id));
    }
}
