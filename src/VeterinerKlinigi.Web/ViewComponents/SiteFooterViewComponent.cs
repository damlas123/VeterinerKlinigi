using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;

namespace VeterinerKlinigi.Web.ViewComponents;

/// <summary>
/// Alt bilgi (footer): klinik adres/telefon bilgileri ve ortalama müşteri puanı veritabanından gelir.
/// View Component olduğu için her sayfanın controller'ı bu veriyi ayrıca yüklemek zorunda kalmaz.
/// </summary>
public class SiteFooterViewComponent : ViewComponent
{
    private readonly IClinicService _clinicService;
    private readonly IReviewService _reviewService;

    public SiteFooterViewComponent(IClinicService clinicService, IReviewService reviewService)
    {
        _clinicService = clinicService;
        _reviewService = reviewService;
    }

    public async Task<IViewComponentResult> InvokeAsync()
    {
        var clinics = await _clinicService.GetAllAsync(cancellationToken: HttpContext.RequestAborted);
        var summary = await _reviewService.GetSummaryAsync(cancellationToken: HttpContext.RequestAborted);
        return View(new Models.SiteFooterViewModel(clinics, summary));
    }
}
