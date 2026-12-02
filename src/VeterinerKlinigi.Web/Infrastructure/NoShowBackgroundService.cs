using VeterinerKlinigi.Business.Abstract;

namespace VeterinerKlinigi.Web.Infrastructure;

/// <summary>
/// Arka plan görevi: birkaç dakikada bir, bitiş saati geçtiği halde "Geldi" işaretlenmemiş randevuları
/// "Tamamlanmadı" yapar ve ilgili kişilere site içi bildirim oluşturur (IAppointmentService.ProcessNoShowsAsync).
/// Uygulama açıldığında da bir kez çalışır.
/// </summary>
public sealed class NoShowBackgroundService : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<NoShowBackgroundService> _logger;

    public NoShowBackgroundService(IServiceScopeFactory scopeFactory, ILogger<NoShowBackgroundService> logger)
    {
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                // Servisler "istek başına" (scoped) kayıtlı olduğu için her çalışmada yeni bir kapsam açılır.
                await using var scope = _scopeFactory.CreateAsyncScope();
                var appointments = scope.ServiceProvider.GetRequiredService<IAppointmentService>();
                var count = await appointments.ProcessNoShowsAsync(stoppingToken);
                if (count > 0)
                {
                    _logger.LogInformation("{Count} randevu, hasta gelmediği için 'Tamamlanmadı' olarak işaretlendi.", count);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // Görev hata verse bile uygulama çalışmaya devam eder; bir sonraki turda tekrar denenir.
                _logger.LogError(ex, "Gelmeyen randevular işlenirken hata oluştu.");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
