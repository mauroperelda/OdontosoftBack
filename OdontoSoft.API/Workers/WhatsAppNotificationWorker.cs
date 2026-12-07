using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Services;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OdontoSoft.API.Workers;

/// <summary>
/// BackgroundService que manda las notificaciones de WhatsApp pendientes.
///
/// Por qué un worker y no un envío dentro del request:
///   - Si la API de Meta se cuelga o tarda, el alta del turno no se demora
///     (y no se pierde: la notificación quedó en la outbox).
///   - Los reintentos y el estado de cada aviso quedan registrados.
///
/// Corre dentro de la misma API (no es un microservicio): el volumen de un
/// consultorio no lo justifica y así el turno y su notificación comparten
/// base. La costura (interfaz IWhatsAppSender + tabla notificacion_turno)
/// permite extraerlo después sin tocar el resto del sistema.
/// </summary>
public class WhatsAppNotificationWorker : BackgroundService
{
  /// <summary>Cada cuánto revisamos la outbox.</summary>
  private static readonly TimeSpan Intervalo = TimeSpan.FromMinutes(1);

  /// <summary>Espera inicial: no competir con el arranque de la API.</summary>
  private static readonly TimeSpan EsperaInicial = TimeSpan.FromSeconds(20);

  private readonly IServiceScopeFactory _scopeFactory;
  private readonly ILogger<WhatsAppNotificationWorker> _logger;

  public WhatsAppNotificationWorker(IServiceScopeFactory scopeFactory, ILogger<WhatsAppNotificationWorker> logger)
  {
    _scopeFactory = scopeFactory;
    _logger = logger;
  }

  protected override async Task ExecuteAsync(CancellationToken stoppingToken)
  {
    try
    {
      await Task.Delay(EsperaInicial, stoppingToken);
    }
    catch (TaskCanceledException)
    {
      return; // la API se está apagando.
    }

    while (!stoppingToken.IsCancellationRequested)
    {
      try
      {
        using var scope = _scopeFactory.CreateScope();
        var service = scope.ServiceProvider.GetRequiredService<INotificacionTurnoServices>();
        var procesadas = service.EnviarPendientesVencidos();
        if (procesadas > 0)
          _logger.LogInformation("WhatsApp: {Cantidad} notificaciones procesadas.", procesadas);
      }
      catch (Exception ex)
      {
        // El worker nunca debe morir: si tira, sigue en la próxima vuelta.
        _logger.LogError(ex, "WhatsApp: error procesando las notificaciones pendientes.");
      }

      try
      {
        await Task.Delay(Intervalo, stoppingToken);
      }
      catch (TaskCanceledException)
      {
        return;
      }
    }
  }
}
