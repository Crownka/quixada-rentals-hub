using Microsoft.Extensions.Options;

namespace QuixadaRentals.Api.Jobs;

public sealed class ListingExpirationBackgroundService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IOptions<ExpirationJobOptions> _options;
    private readonly ILogger<ListingExpirationBackgroundService> _logger;

    public ListingExpirationBackgroundService(
        IServiceScopeFactory scopeFactory,
        IOptions<ExpirationJobOptions> options,
        ILogger<ListingExpirationBackgroundService> logger)
    {
        ArgumentNullException.ThrowIfNull(scopeFactory);
        ArgumentNullException.ThrowIfNull(options);
        ArgumentNullException.ThrowIfNull(logger);

        _scopeFactory = scopeFactory;
        _options = options;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var config = _options.Value;

        if (!config.Enabled)
        {
            _logger.LogInformation(
                "Agendamento automático da rotina '{JobName}' desabilitado por configuração (ExpirationJob:Enabled = false).",
                ListingExpirationService.JobName);
            return;
        }

        var intervalHours = config.IntervalHours > 0 ? config.IntervalHours : 6;
        var interval = TimeSpan.FromHours(intervalHours);

        _logger.LogInformation(
            "Agendamento automático da rotina '{JobName}' iniciado com intervalo de {IntervalHours} hora(s).",
            ListingExpirationService.JobName,
            intervalHours);

        if (config.RunOnStartup)
        {
            await ExecuteCycleSafelyAsync(stoppingToken);
        }

        using var timer = new PeriodicTimer(interval);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
            {
                await ExecuteCycleSafelyAsync(stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            _logger.LogInformation(
                "Agendamento automático da rotina '{JobName}' encerrado.",
                ListingExpirationService.JobName);
        }
    }

    private async Task ExecuteCycleSafelyAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var expirationService = scope.ServiceProvider.GetRequiredService<ListingExpirationService>();
            await expirationService.RunAsync("scheduled", stoppingToken);
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Encerramento normal da aplicacao.
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "Erro inesperado ao executar ciclo agendado da rotina '{JobName}'.",
                ListingExpirationService.JobName);
        }
    }
}
