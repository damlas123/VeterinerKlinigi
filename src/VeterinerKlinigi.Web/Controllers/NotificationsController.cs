using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;

namespace VeterinerKlinigi.Web.Controllers;

/// <summary>Site içi bildirimler (tüm roller). Her kullanıcı sadece kendi bildirimlerini görür.</summary>
[Authorize]
public class NotificationsController : AppController
{
    private readonly INotificationService _notificationService;

    public NotificationsController(INotificationService notificationService)
    {
        _notificationService = notificationService;
    }

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
        => View(await _notificationService.GetMineAsync(cancellationToken: cancellationToken));

    // POST: /Notifications/Open/5 — okundu yapar ve ilgili sayfaya gider
    [HttpPost]
    public async Task<IActionResult> Open(int id, CancellationToken cancellationToken)
    {
        var result = await _notificationService.MarkReadAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            return HandleFailure(result);
        }

        return Url.IsLocalUrl(result.Data) ? LocalRedirect(result.Data!) : RedirectToAction(nameof(Index));
    }

    [HttpPost]
    public async Task<IActionResult> MarkAllRead(CancellationToken cancellationToken)
    {
        var result = await _notificationService.MarkAllReadAsync(cancellationToken);
        ShowSuccess(result.Message);
        return RedirectToAction(nameof(Index));
    }
}
