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
/// Müşteri yorumları: sadece üyeler yazar, hekim yorumu için o hekimle tamamlanmış randevu gerekir,
/// aynı konuya ikinci yorum eskisini günceller, ortalama ve filtreler yayındaki yorumlardan hesaplanır.
/// </summary>
public sealed class ReviewTests : IDisposable
{
    private readonly TestDatabase _db = new();
    private readonly List<AppDbContext> _contexts = [];

    public void Dispose()
    {
        _contexts.ForEach(c => c.Dispose());
        _db.Dispose();
    }

    private ReviewManager ReviewsFor(ICurrentUserService user)
    {
        var context = _db.CreateContext();
        _contexts.Add(context);
        return new ReviewManager(_db.CreateUnitOfWork(context), user, TestDatabase.Clock);
    }

    private static ReviewSaveDto Review(int rating, int? vetId = null, string comment = "Çok ilgili ve güler yüzlü bir ekip.")
        => new() { Rating = rating, VeterinarianId = vetId, Comment = comment };

    private void AddCompletedAppointment(string ownerId, int petId, int vetId)
    {
        using var context = _db.CreateContext();
        context.Appointments.Add(new Appointment
        {
            PetId = petId, OwnerId = ownerId, VeterinarianId = vetId, ServiceId = _db.ExamServiceId,
            AppointmentDate = new DateTime(2026, 11, 20, 10, 0, 0), Duration = 30, Price = 750m,
            Status = AppointmentStatus.Completed, CreatedAt = new DateTime(2026, 11, 18, 9, 0, 0)
        });
        context.SaveChanges();
    }

    [Fact]
    public async Task Member_can_write_general_review_and_it_is_listed_with_short_name()
    {
        var result = await ReviewsFor(_db.Member1).SaveAsync(Review(5));
        Assert.True(result.IsSuccess);

        var list = await ReviewsFor(new TestCurrentUser(null, null)).GetPublishedAsync();
        var review = Assert.Single(list);
        Assert.Equal("Elif T.", review.AuthorName); // Soyadın sadece baş harfi görünür.
        Assert.Equal(5, review.Rating);
        Assert.Null(review.VeterinarianId);
        Assert.False(review.IsMine);
    }

    [Fact]
    public async Task Non_members_cannot_write_reviews()
    {
        Assert.Equal(ErrorType.Forbidden, (await ReviewsFor(_db.Vet).SaveAsync(Review(5))).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await ReviewsFor(TestDatabase.Admin).SaveAsync(Review(5))).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await ReviewsFor(_db.Secretary).SaveAsync(Review(5))).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await ReviewsFor(new TestCurrentUser(null, null)).SaveAsync(Review(5))).ErrorType);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(6)]
    public async Task Rating_must_be_between_1_and_5(int rating)
    {
        var result = await ReviewsFor(_db.Member1).SaveAsync(Review(rating));
        Assert.Equal(ErrorType.Validation, result.ErrorType);
        Assert.Equal(nameof(ReviewSaveDto.Rating), result.Field);
    }

    [Fact]
    public async Task Comment_is_trimmed_and_must_have_minimum_length()
    {
        var result = await ReviewsFor(_db.Member1).SaveAsync(Review(4, comment: "   kısa    "));
        Assert.Equal(ErrorType.Validation, result.ErrorType);
        Assert.Equal(nameof(ReviewSaveDto.Comment), result.Field);
    }

    [Fact]
    public async Task Veterinarian_review_requires_a_completed_appointment_with_that_vet()
    {
        var withoutVisit = await ReviewsFor(_db.Member1).SaveAsync(Review(5, _db.VetId));
        Assert.Equal(ErrorType.Validation, withoutVisit.ErrorType);
        Assert.Equal(nameof(ReviewSaveDto.VeterinarianId), withoutVisit.Field);

        AddCompletedAppointment(_db.Member1Id, _db.Member1PetId, _db.VetId);
        Assert.True((await ReviewsFor(_db.Member1).SaveAsync(Review(5, _db.VetId))).IsSuccess);

        var reviewable = await ReviewsFor(_db.Member1).GetReviewableVeterinariansAsync();
        Assert.Equal(_db.VetId, Assert.Single(reviewable).Id);
        Assert.Empty(await ReviewsFor(_db.Member2).GetReviewableVeterinariansAsync());
    }

    [Fact]
    public async Task Second_review_on_same_subject_updates_the_first_one()
    {
        await ReviewsFor(_db.Member1).SaveAsync(Review(3));
        var second = await ReviewsFor(_db.Member1).SaveAsync(Review(5, comment: "Fikrim değişti, harika bir klinik."));

        Assert.True(second.IsSuccess);
        Assert.Contains("güncellendi", second.Message);
        var review = Assert.Single(await ReviewsFor(_db.Member1).GetMineAsync());
        Assert.Equal(5, review.Rating);
        Assert.True(review.IsMine);
    }

    [Fact]
    public async Task Summary_and_rating_filter_use_only_published_reviews()
    {
        AddCompletedAppointment(_db.Member1Id, _db.Member1PetId, _db.VetId);
        await ReviewsFor(_db.Member1).SaveAsync(Review(5));
        await ReviewsFor(_db.Member1).SaveAsync(Review(4, _db.VetId));
        await ReviewsFor(_db.Member2).SaveAsync(Review(2));

        var guest = new TestCurrentUser(null, null);
        var summary = await ReviewsFor(guest).GetSummaryAsync();
        Assert.Equal(3, summary.Count);
        Assert.Equal(3.7, summary.Average);           // (5 + 4 + 2) / 3
        Assert.Equal([1, 1, 0, 1, 0], summary.Distribution);

        var fiveStars = await ReviewsFor(guest).GetPublishedAsync(new ReviewFilter { Rating = 5 });
        Assert.All(fiveStars, r => Assert.Equal(5, r.Rating));
        Assert.Single(fiveStars);

        var vetRatings = await ReviewsFor(guest).GetVeterinarianRatingsAsync();
        Assert.Equal(new RatingBriefDto(4, 1), vetRatings[_db.VetId]);

        // Yönetici 2 yıldızlı yorumu yayından kaldırınca ortalamaya ve listeye girmez.
        var twoStar = (await ReviewsFor(guest).GetPublishedAsync(new ReviewFilter { Rating = 2 })).Single();
        Assert.True((await ReviewsFor(TestDatabase.Admin).SetPublishedAsync(twoStar.Id, false)).IsSuccess);

        summary = await ReviewsFor(guest).GetSummaryAsync();
        Assert.Equal(2, summary.Count);
        Assert.Equal(4.5, summary.Average);
        Assert.Empty(await ReviewsFor(guest).GetPublishedAsync(new ReviewFilter { Rating = 2 }));
    }

    [Fact]
    public async Task Member_can_delete_only_own_review_admin_can_delete_any()
    {
        await ReviewsFor(_db.Member1).SaveAsync(Review(5));
        var id = (await ReviewsFor(_db.Member1).GetMineAsync()).Single().Id;

        Assert.Equal(ErrorType.NotFound, (await ReviewsFor(_db.Member2).DeleteAsync(id)).ErrorType);
        Assert.Equal(ErrorType.Forbidden, (await ReviewsFor(_db.Member2).SetPublishedAsync(id, false)).ErrorType);
        Assert.True((await ReviewsFor(TestDatabase.Admin).DeleteAsync(id)).IsSuccess);

        using var context = _db.CreateContext();
        Assert.False(await context.Reviews.AnyAsync());
    }

    [Theory]
    [InlineData("Elif", "Şahin", "Elif Ş.")]
    [InlineData("Ceren", "ıldız", "Ceren I.")]
    [InlineData("Burak", "", "Burak")]
    [InlineData("", "", "PatiVet üyesi")]
    public void Author_name_is_shortened_for_privacy(string first, string last, string expected)
        => Assert.Equal(expected, ReviewManager.ShortName(first, last));
}
