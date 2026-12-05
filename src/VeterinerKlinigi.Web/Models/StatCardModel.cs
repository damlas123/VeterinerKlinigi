namespace VeterinerKlinigi.Web.Models;

/// <summary>Panellerdeki istatistik kartı (Views/Shared/_StatCard.cshtml).</summary>
/// <param name="Color">pv-icon-navy, pv-icon-caramel, pv-icon-slate veya pv-icon-sand.</param>
public record StatCardModel(string Title, string Value, string Icon, string Color, string? Url = null, string? Hint = null);
