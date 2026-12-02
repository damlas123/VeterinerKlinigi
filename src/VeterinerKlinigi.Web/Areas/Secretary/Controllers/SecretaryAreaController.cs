using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Entities.Constants;
using VeterinerKlinigi.Web.Controllers;

namespace VeterinerKlinigi.Web.Areas.Secretary.Controllers;

/// <summary>Sekreter panelinin taban sınıfı: sadece "Sekreter" rolü erişebilir.</summary>
[Area("Secretary")]
[Authorize(Roles = RoleNames.Secretary)]
public abstract class SecretaryAreaController : AppController
{
}
