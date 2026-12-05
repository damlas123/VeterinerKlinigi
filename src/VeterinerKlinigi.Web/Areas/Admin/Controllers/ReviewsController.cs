using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;

namespace VeterinerKlinigi.Web.Areas.Admin.Controllers;

/// <summary>Müşteri yorumlarının denetimi: yayından kaldırma / tekrar yayınlama ve silme.</summary>
/// <remarks>
/// Herkese açık ReviewsController aynı adı taşır ve "/yorumlar" öznitelik rotasını kullanır.
/// Bağlantı üretilirken o rota seçilmesin diye bu alanda area = "Admin" hep açıkça verilir.
/// </remarks>
public class ReviewsController : AdminController
{
    private readonly IReviewService _reviewService;

    public ReviewsController(IReviewService reviewService)
    {
        _reviewService = reviewService;
    }

    // GET: /Admin/Reviews?rating=1
    public async Task<IActionResult> Index(int? rating, CancellationToken cancellationToken)
    {
        ViewData["Rating"] = rating;
        ViewData["Summary"] = await _reviewService.GetSummaryAsync(cancellationToken: cancellationToken);
        return View(await _reviewService.GetAllForAdminAsync(rating, cancellationToken));
    }

    [HttpPost]
    public async Task<IActionResult> SetPublished(int id, bool isPublished, int? rating, CancellationToken cancellationToken)
    {
        var result = await _reviewService.SetPublishedAsync(id, isPublished, cancellationToken);
        if (!result.IsSuccess)
        {
            return HandleFailure(result);
        }

        ShowSuccess(result.Message);
        return RedirectToAction(nameof(Index), new { area = "Admin", rating });
    }

    [HttpPost]
    public async Task<IActionResult> Delete(int id, int? rating, CancellationToken cancellationToken)
    {
        var result = await _reviewService.DeleteAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            return HandleFailure(result);
        }

        ShowSuccess(result.Message);
        return RedirectToAction(nameof(Index), new { area = "Admin", rating });
    }
}
