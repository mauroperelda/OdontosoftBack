using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OdontoSoft.Infrastructure.Notifications;

/// <summary>
/// Sender "en seco": no manda nada, sólo deja el mensaje en el log.
///
/// Es el default porque la Cloud API de Meta necesita credenciales que
/// todavía no están cargadas (y cada conversación cuesta plata). Sirve para
/// ver qué se mandaría y para que el circuito completo (outbox + worker +
/// reintentos) se pueda probar sin gastar.
///
/// No se marca como "Enviado": devuelve error para que la notificación
/// quede en estado "Error" y se pueda reintentar cuando haya credenciales.
/// </summary>
public class LogWhatsAppSender : IWhatsAppSender
{
  private readonly ILogger<LogWhatsAppSender> _logger;

  public LogWhatsAppSender(ILogger<LogWhatsAppSender> logger)
  {
    _logger = logger;
  }

  public string Nombre => "Log (sin envío real)";

  public string PlantillaRecordatorio => "recordatorio_turno";

  public bool EnviarBotones => false;

  public bool EstaConfigurado => true;

  public Task<WhatsAppEnvioResult> EnviarAsync(WhatsAppMensaje mensaje, CancellationToken cancellationToken = default)
  {
    _logger.LogInformation(
      "[WhatsApp simulado] Para: {Telefono} | Plantilla: {Plantilla} | Texto: {Texto}",
      mensaje.Telefono,
      mensaje.Plantilla ?? "(sin plantilla)",
      mensaje.Texto ?? "");

    return Task.FromResult(WhatsAppEnvioResult.Fail(
      "Modo log: el mensaje no se envió de verdad. Configurá WhatsApp:Enabled y las credenciales de Meta para enviarlo."));
  }
}
