using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;
using VeterinerKlinigi.Business.Dtos;

namespace VeterinerKlinigi.Web.Areas.Secretary.Controllers;

/// <summary>Sekreter: tüm randevuları görür (değiştiremez) ve gelen hastayı "Geldi" olarak işaretler.</summary>
public class AppointmentsController : SecretaryAreaController
{
    private readonly IAppointmentService _appointmentService;

    public AppointmentsController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index([FromQuery] AppointmentFilter filter, CancellationToken cancellationToken)
    {
        ViewData["Filter"] = filter;
        return View(await _appointmentService.GetListAsync(filter, cancellationToken));
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var result = await _appointmentService.GetDetailAsync(id, cancellationToken);
        return result.IsSuccess ? View("AppointmentDetails", result.Data) : HandleFailure(result);
    }

    // POST: /Secretary/Appointments/Reopen/5 — "Tamamlanmadı" kaydını düzelt (hasta geç geldi)
    [HttpPost]
    public async Task<IActionResult> Reopen(int id, CancellationToken cancellationToken)
    {
        var result = await _appointmentService.ReopenNotCompletedAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            return HandleFailure(result, nameof(Details), new { id });
        }

        ShowSuccess(result.Message);
        return RedirectToAction(nameof(Details), new { id });
    }

    // POST: /Secretary/Appointments/CheckIn/5 — hasta geldi
    [HttpPost]
    public async Task<IActionResult> CheckIn(int id, string? returnUrl, CancellationToken cancellationToken)
    {
        var result = await _appointmentService.CheckInAsync(id, cancellationToken);
        if (result.IsSuccess)
        {
            ShowSuccess(result.Message);
        }
        else if (result.ErrorType is Business.Common.ErrorType.NotFound or Business.Common.ErrorType.Forbidden)
        {
            return HandleFailure(result);
        }
        else
        {
            ShowError(result.Message);
        }

        // Listeden (dashboard) basıldıysa aynı sayfaya dönülür.
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Details), new { id });
    }
}
