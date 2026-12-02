using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Business.Abstract;
using VeterinerKlinigi.Business.Dtos;

namespace VeterinerKlinigi.Web.Areas.Secretary.Controllers;

/// <summary>Sekreter: hasta kayıtları ve sağlık geçmişi (salt okunur; düzenleme/silme yok).</summary>
public class PetsController : SecretaryAreaController
{
    private readonly IPetService _petService;

    public PetsController(IPetService petService)
    {
        _petService = petService;
    }

    public async Task<IActionResult> Index(string? search, CancellationToken cancellationToken)
    {
        ViewData["Search"] = search;
        return View("~/Areas/Veterinarian/Views/Patients/Index.cshtml",
            await _petService.GetListAsync(new PetFilter { Search = search }, cancellationToken));
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var result = await _petService.GetDetailAsync(id, cancellationToken);
        return result.IsSuccess ? View("PetDetails", result.Data) : HandleFailure(result);
    }
}
