using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;
using VeterinerKlinigi.Business.Common;
using VeterinerKlinigi.Entities.Constants;
using VeterinerKlinigi.Web.Infrastructure;
using VeterinerKlinigi.Web.Models;

namespace VeterinerKlinigi.Web.Areas.Admin.Controllers;

/// <summary>Kullanıcı / hayvan sahibi yönetimi: listeleme, detay, hesap kilitleme ve silme.</summary>
public class OwnersController : AdminController
{
    private readonly IUserAdminService _userAdminService;
    private readonly IPetPhotoStorage _photoStorage;

    public OwnersController(IUserAdminService userAdminService, IPetPhotoStorage photoStorage)
    {
        _userAdminService = userAdminService;
        _photoStorage = photoStorage;
    }

    // GET: /Admin/Owners?role=Uye&search=elif
    public async Task<IActionResult> Index(string? role, string? search, CancellationToken cancellationToken)
    {
        ViewData["Role"] = role;
        ViewData["Search"] = search;
        return View(await _userAdminService.GetUsersAsync(role, search, cancellationToken));
    }

    public async Task<IActionResult> Details(string id, CancellationToken cancellationToken)
    {
        var result = await _userAdminService.GetDetailAsync(id, cancellationToken);
        return result.IsSuccess ? View(result.Data) : HandleFailure(result);
    }

    [HttpPost]
    public async Task<IActionResult> Lock(string id, CancellationToken cancellationToken)
        => await SetLockedAsync(id, true, cancellationToken);

    [HttpPost]
    public async Task<IActionResult> Unlock(string id, CancellationToken cancellationToken)
        => await SetLockedAsync(id, false, cancellationToken);

    [HttpGet]
    public async Task<IActionResult> Delete(string id, CancellationToken cancellationToken)
    {
        var result = await _userAdminService.GetDetailAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            return HandleFailure(result);
        }

        var user = result.Data!.User;
        if (user.Roles.Contains(RoleNames.Admin) || user.Roles.Contains(RoleNames.Veterinarian))
        {
            ShowError(user.Roles.Contains(RoleNames.Admin)
                ? "Admin hesapları silinemez."
                : "Veteriner hesapları Veterinerler sayfasından silinir.");
            return RedirectToAction(nameof(Details), new { id });
        }

        return View("DeleteConfirm", new DeleteConfirmViewModel
        {
            Id = id,
            Title = "Kullanıcı hesabını sil",
            Question = $"{user.FullName} hesabını silmek istediğinize emin misiniz?",
            Details =
            [
                new("E-posta", user.Email),
                new("Rol", string.Join(", ", user.Roles.Select(DisplayText.Role))),
                new("Evcil hayvan", user.PetCount.ToString()),
                new("Randevu", user.AppointmentCount.ToString())
            ],
            Note = "Kullanıcının veya hayvanlarının randevu ya da aşı geçmişi varsa bu kayıtlar korunur: hesap silinmez, " +
                   "kapatılır (giriş yapamaz), hayvanları pasif yapılır ve yorumları yayından kaldırılır. " +
                   "Geçmişi yoksa hesap, hayvanları, yorumları ve bildirimleri kalıcı olarak silinir.",
            CancelUrl = Url.Action(nameof(Details), new { id })!
        });
    }

    [HttpPost]
    [ActionName("Delete")]
    public async Task<IActionResult> DeleteConfirmed(string id, CancellationToken cancellationToken)
    {
        var result = await _userAdminService.DeleteAsync(id, cancellationToken);
        if (!result.IsSuccess)
        {
            if (result.ErrorType != ErrorType.Validation)
            {
                return HandleFailure(result);
            }

            ShowError(result.Message);
            return RedirectToAction(nameof(Details), new { id });
        }

        // Sadece kullanıcının yüklediği fotoğraflar silinir; örnek veri fotoğrafları (/img/pets) dokunulmaz.
        foreach (var photoUrl in result.Data!.PhotoUrls)
        {
            _photoStorage.Delete(photoUrl);
        }

        ShowSuccess(result.Message);
        return result.Data.Outcome == DeleteOutcome.Archived
            ? RedirectToAction(nameof(Details), new { id })
            : RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> SetLockedAsync(string id, bool locked, CancellationToken cancellationToken)
    {
        var result = await _userAdminService.SetLockedAsync(id, locked, cancellationToken);
        if (result.IsSuccess)
        {
            ShowSuccess(result.Message);
        }
        else
        {
            ShowError(result.Message);
        }

        return RedirectToAction(nameof(Details), new { id });
    }
}
