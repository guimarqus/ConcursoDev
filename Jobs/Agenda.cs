using ConcursoDev.Services;

namespace ConcursoDev.Jobs;

public sealed class Agenda(Atualizacao atualizacao, ILogger<Agenda> logger) : BackgroundService
{
    private static readonly TimeZoneInfo Fuso = TimeZoneInfo.FindSystemTimeZoneById("America/Porto_Velho");
    private static readonly TimeOnly Horario = new(11, 37);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        DateOnly? ultimo = null;
        while (!stoppingToken.IsCancellationRequested)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Fuso);
            var hoje = DateOnly.FromDateTime(local);
            var devido = TimeOnly.FromDateTime(local) >= Horario ? hoje : hoje.AddDays(-1);
            if (ultimo != devido)
            {
                try
                {
                    await atualizacao.Executar(devido, stoppingToken);
                    ultimo = devido;
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { return; }
                catch (Exception ex) { logger.LogError(ex, "Falha na atualização agendada."); }
            }
            var proximo = TimeZoneInfo.ConvertTimeToUtc(devido.AddDays(1).ToDateTime(Horario), Fuso);
            var espera = ultimo == devido ? proximo - DateTime.UtcNow : TimeSpan.FromMinutes(1);
            if (espera > TimeSpan.Zero) await Task.Delay(espera, stoppingToken);
        }
    }
}
