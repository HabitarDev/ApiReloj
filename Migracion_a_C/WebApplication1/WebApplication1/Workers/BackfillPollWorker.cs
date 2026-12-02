using IServices.IBackfillPoll;
using Microsoft.Extensions.Options;
using Models.WebApi;

namespace WebApplication1.Workers;

public class BackfillPollWorker(
    IServiceScopeFactory scopeFactory,
    IOptions<BackfillPollingOptions> options,
    ILogger<BackfillPollWorker> logger) : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory = scopeFactory;
    private readonly BackfillPollingOptions _options = options.Value;
    private readonly ILogger<BackfillPollWorker> _logger = logger;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var backlogPending = false;
        if (_options.RunOnStartup)
        {
            backlogPending = await RunOnceSafeAsync(BackfillPollTriggers.Scheduled, stoppingToken);
        }

        var interval = TimeSpan.FromMinutes(Math.Max(1, _options.WorkerIntervalMinutes));
        var catchUpInterval = TimeSpan.FromSeconds(Math.Max(5, _options.CatchUpIntervalSeconds));

        while (!stoppingToken.IsCancellationRequested)
        {
            // Mientras quede historial pendiente, la próxima corrida llega antes.
            await Task.Delay(backlogPending ? catchUpInterval : interval, stoppingToken);
            backlogPending = await RunOnceSafeAsync(BackfillPollTriggers.Scheduled, stoppingToken);
        }
    }

    /// <returns>true when some clock still has history pending (catch-up).</returns>
    private async Task<bool> RunOnceSafeAsync(string trigger, CancellationToken ct)
    {
        try
        {
            using var scope = _scopeFactory.CreateScope();
            var service = scope.ServiceProvider.GetRequiredService<IBackfillPollService>();

            var result = await service.EjecutarAsync(new BackfillPollRunRequestDto
            {
                Trigger = trigger
            }, ct);

            return HasPendingBacklog(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error en BackfillPollWorker trigger={Trigger}", trigger);
            return false;
        }
    }

    public static bool HasPendingBacklog(BackfillPollRunResultDto? result) =>
        result?.Clocks?.Any(clock => clock.Note == Service.BackfillServicess.BackfillPollNotes.CatchUpPending) == true;
}
