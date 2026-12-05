using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;
using VeterinerKlinigi.Business.Dtos;
using VeterinerKlinigi.Entities.Constants;
using VeterinerKlinigi.Web.Models;

namespace VeterinerKlinigi.Web.Controllers;

/// <summary>
/// Herkese açık "Müşteri yorumları" sayfası: ortalama puan, yıldız dağılımı, puana/hekime göre filtre
/// ve üyeler için yorum formu. Yorumlar veritabanındaki gerçek üye hesaplarına bağlıdır.
/// </summary>
public class ReviewsController : AppController
{
    private readonly IReviewService _reviewService;
    private readonly IVeterinarianService _veterinarianService;

    public ReviewsController(IReviewService reviewService, IVeterinarianService veterinarianService)
    {
        _reviewService = reviewService;
        _veterinarianService = veterinarianService;
    }

    // GET: /yorumlar?puan=5&hekim=2&sirala=yuksek
    [HttpGet("yorumlar")]
    public async Task<IActionResult> Index(int? puan, int? hekim, string? sirala, CancellationToken cancellationToken)
    {
        var filter = new ReviewFilter
        {
            Rating = puan is >= 1 and <= 5 ? puan : null,
            VeterinarianId = hekim,
            Sort = sirala is "yuksek" or "dusuk" ? sirala : null
        };

        return View(await BuildPageAsync(filter, new ReviewSaveDto(), cancellationToken));
    }

    // POST: /yorumlar  (sadece üyeler)
    [HttpPost("yorumlar")]
    [Authorize(Roles = RoleNames.Member)]
    public async Task<IActionResult> Create([Bind(Prefix = "Form")] ReviewSaveDto form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await _reviewService.SaveAsync(form, cancellationToken);
            if (result.IsSuccess)
            {
                ShowSuccess(result.Message);
                return Redirect(Url.Action(nameof(Index)) + "#yorumlar-listesi");
            }

            // İş kuralı hatası (ör. muayene olmadığı hekimi seçmiş) ilgili alanın altında gösterilir.
            var field = result.Field is null ? string.Empty : $"Form.{result.Field}";
            ModelState.AddModelError(field, result.Message ?? "Yorum kaydedilemedi.");
        }

        ViewData["OpenForm"] = true;
        return View(nameof(Index), await BuildPageAsync(new ReviewFilter(), form, cancellationToken));
    }

    // POST: /yorumlar/5/sil  (üye kendi yorumunu siler)
    [HttpPost("yorumlar/{id:int}/sil")]
    [Authorize]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var result = await _reviewService.DeleteAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            return HandleFailure(result);
        }

        ShowSuccess("Yorumunuz silindi.");
        return RedirectToAction(nameof(Index));
    }

    private async Task<ReviewsPageViewModel> BuildPageAsync(ReviewFilter filter, ReviewSaveDto form, CancellationToken cancellationToken)
    {
        var isMember = User.IsInRole(RoleNames.Member);
        return new ReviewsPageViewModel(
            await _reviewService.GetPublishedAsync(filter, take: 60, cancellationToken),
            await _reviewService.GetSummaryAsync(cancellationToken: cancellationToken),
            filter,
            await _veterinarianService.GetAllAsync(cancellationToken: cancellationToken),
            isMember ? await _reviewService.GetReviewableVeterinariansAsync(cancellationToken) : [],
            isMember ? await _reviewService.GetMineAsync(cancellationToken) : [],
            form,
            isMember);
    }
}
