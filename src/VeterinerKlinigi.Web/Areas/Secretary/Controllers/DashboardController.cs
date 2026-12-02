using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;
using VeterinerKlinigi.Business.Dtos;

namespace VeterinerKlinigi.Web.Areas.Secretary.Controllers;

/// <summary>Sekreter: bugünün randevu defteri. Gelen hasta "Geldi" olarak işaretlenir.</summary>
public class DashboardController : SecretaryAreaController
{
    private readonly IAppointmentService _appointmentService;

    public DashboardController(IAppointmentService appointmentService)
    {
        _appointmentService = appointmentService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var appointments = await _appointmentService.GetListAsync(new AppointmentFilter { From = today, To = today }, cancellationToken);

        // Gün içindeki sıraya göre (en erken randevu üstte).
        return View(appointments.OrderBy(a => a.AppointmentDate).ToList());
    }
}
