using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace OdontoSoft.Infrastructure.Notifications;

/// <summary>
/// Sender de simulación: NO manda nada a WhatsApp, pero deja la notificación
/// en estado "Enviado" y escribe el mensaje en el log.
///
/// Sirve para developing y para probar la aplicación completa (agendar →
/// "enviar" → el paciente confirma → el turno queda confirmado) mientras la
/// cuenta de Meta todavía no está habilitada para mandar a destinatarios que
/// no estén en la lista de prueba.
///
/// Se activa con <c>WhatsApp:Provider = "Fake"</c>. Jamás usarlo en
/// producción: el paciente no recibe nada.
/// </summary>
public class FakeWhatsAppSender : IWhatsAppSender
{
  private readonly ILogger<FakeWhatsAppSender> _logger;

  public FakeWhatsAppSender(ILogger<FakeWhatsAppSender> logger)
  {
    _logger = logger;
  }

  public string Nombre => "Fake (simulado, no envía)";

  public string PlantillaRecordatorio => "recordatorio_turno";

  public bool EnviarBotones => false;

  public bool EstaConfigurado => true;

  public Task<WhatsAppEnvioResult> EnviarAsync(WhatsAppMensaje mensaje, CancellationToken cancellationToken = default)
  {
    _logger.LogInformation(
      "[WhatsApp SIMULADO] Para: {Telefono} | Plantilla: {Plantilla} | Texto: {Texto}",
      mensaje.Telefono,
      mensaje.Plantilla ?? "(sin plantilla)",
      mensaje.Texto ?? ""
    );

    return Task.FromResult(WhatsAppEnvioResult.Ok($"fake-{Guid.NewGuid():N}"));
  }
}
