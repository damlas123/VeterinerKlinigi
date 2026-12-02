using VeterinerKlinigi.Entities;

namespace VeterinerKlinigi.Business.Concrete;

/// <summary>
/// Gerçekleşmeyen ("Tamamlanmadı") randevu için oluşturulan site içi bildirim metinleri.
/// Hayvan sahibi, randevunun hekimi ve yöneticiler bilgilendirilir.
/// </summary>
internal static class NoShowNotifications
{
    public sealed record AppointmentInfo(
        int Id, string OwnerId, string VeterinarianUserId, string PetName, string ServiceName, string VeterinarianName, DateTime Date);

    public static Notification ForOwner(AppointmentInfo a, DateTime now) => new()
    {
        UserId = a.OwnerId,
        Title = "Randevunuza gelmediniz",
        Message = $"{a.Date:dd.MM.yyyy HH:mm} tarihli {a.PetName} için '{a.ServiceName}' randevunuza gelinmediği için randevu 'Tamamlanmadı' olarak kapatıldı. " +
                  "Yeni bir randevu alabilirsiniz.",
        Url = $"/Member/Appointments/Details/{a.Id}",
        CreatedAt = now
    };

    public static IEnumerable<Notification> ForAll(AppointmentInfo a, IEnumerable<string> adminIds, DateTime now)
    {
        yield return ForOwner(a, now);

        var staffMessage = $"{a.Date:dd.MM.yyyy HH:mm} · {a.PetName} · {a.ServiceName} ({a.VeterinarianName}): " +
                           "hasta 'Geldi' olarak işaretlenmediği için randevu 'Tamamlanmadı' oldu.";

        yield return new Notification
        {
            UserId = a.VeterinarianUserId,
            Title = "Randevu tamamlanmadı",
            Message = staffMessage,
            Url = $"/Veterinarian/Appointments/Details/{a.Id}",
            CreatedAt = now
        };

        foreach (var adminId in adminIds.Distinct())
        {
            yield return new Notification
            {
                UserId = adminId,
                Title = "Randevu tamamlanmadı",
                Message = staffMessage,
                Url = $"/Admin/Appointments/Details/{a.Id}",
                CreatedAt = now
            };
        }
    }
}
