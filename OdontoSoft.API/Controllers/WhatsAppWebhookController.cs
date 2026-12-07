using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Services;
using OdontoSoft.Infrastructure.Notifications;
using System;
using System.Text.Json;

namespace OdontoSoft.API.Controllers
{
  /// <summary>
  /// Webhook de WhatsApp: es donde Meta avisa que el paciente respondió
  /// (escribió un texto o apretó un botón) y que el mensaje fue entregado.
  ///
  /// Meta NO manda nuestro JWT, así que el controller va con
  /// [AllowAnonymous] y se protege validando la firma X-Hub-Signature-256
  /// del cuerpo con el App Secret de la app.
  ///
  /// En Meta: Business Settings → Webhooks → callback URL = https://tu-api/api/whatsapp/webhook
  /// y el verify token = el de la configuración (WhatsApp:VerifyToken).
  /// </summary>
  [ApiController]
  [AllowAnonymous]
  [Route("api/whatsapp/webhook")]
  public class WhatsAppWebhookController : ControllerBase
  {
    private readonly INotificacionTurnoServices _notificacionTurnoServices;
    private readonly WhatsAppOptions _options;
    private readonly ILogger<WhatsAppWebhookController> _logger;

    public WhatsAppWebhookController(
      INotificacionTurnoServices notificacionTurnoServices,
      WhatsAppOptions options,
      ILogger<WhatsAppWebhookController> logger)
    {
      _notificacionTurnoServices = notificacionTurnoServices;
      _options = options;
      _logger = logger;
    }

    /// <summary>
    /// Verificación del endpoint: Meta manda ?hub.mode=subscribe&amp;hub.verify_token=...
    /// y hay que responderle con el challenge.
    /// </summary>
    [HttpGet("")]
    public IActionResult Verificar(
      [FromQuery(Name = "hub.mode")] string? mode,
      [FromQuery(Name = "hub.verify_token")] string? token,
      [FromQuery(Name = "hub.challenge")] string? challenge)
    {
      if (mode == "subscribe" && !string.IsNullOrEmpty(token) && token == _options.VerifyToken)
      {
        _logger.LogInformation("Webhook de WhatsApp verificado correctamente.");
        return Ok(challenge);
      }

      _logger.LogWarning("Webhook de WhatsApp: verify token inválido.");
      return Unauthorized();
    }

    /// <summary>
    /// Eventos entrantes. Sólo se procesan los mensajes del paciente; los
    /// estados de entrega (sent/delivered/read) se registran en el log.
    /// </summary>
    [HttpPost("")]
    public async Task<IActionResult> Recibir()
    {
      using var reader = new System.IO.StreamReader(Request.Body, System.Text.Encoding.UTF8);
      var cuerpo = await reader.ReadToEndAsync();

      var firma = Request.Headers["X-Hub-Signature-256"].ToString();
      if (!WhatsAppSignatureValidator.EsValida(firma, cuerpo, _options.AppSecret))
      {
        _logger.LogWarning("Webhook de WhatsApp: firma inválida (se rechaza).");
        return Unauthorized();
      }

      try
      {
        using var doc = JsonDocument.Parse(cuerpo);
        await ProcesarEventos(doc.RootElement);
      }
      catch (JsonException ex)
      {
        _logger.LogError(ex, "Webhook de WhatsApp: payload ilegible.");
        return BadRequest();
      }

      return Ok();
    }

    private async Task ProcesarEventos(JsonElement root)
    {
      if (!root.TryGetProperty("entry", out var entries) || entries.ValueKind != JsonValueKind.Array)
        return;

      foreach (var entry in entries.EnumerateArray())
      {
        if (!entry.TryGetProperty("changes", out var changes) || changes.ValueKind != JsonValueKind.Array)
          continue;

        foreach (var change in changes.EnumerateArray())
        {
          if (!change.TryGetProperty("value", out var value)) continue;

          // Estados de entrega: sólo los logueamos.
          if (value.TryGetProperty("statuses", out var statuses) && statuses.ValueKind == JsonValueKind.Array)
          {
            foreach (var estado in statuses.EnumerateArray())
            {
              var id = estado.TryGetProperty("id", out var i) ? i.GetString() : null;
              var estadoTexto = estado.TryGetProperty("status", out var s) ? s.GetString() : null;
              _logger.LogInformation("WhatsApp: mensaje {Id} → {Estado}", id, estadoTexto);
            }
          }

          if (!value.TryGetProperty("messages", out var messages) || messages.ValueKind != JsonValueKind.Array)
            continue;

          foreach (var mensaje in messages.EnumerateArray())
          {
            await ProcesarMensaje(mensaje);
          }
        }
      }
    }

    private async Task ProcesarMensaje(JsonElement mensaje)
    {
      var from = mensaje.TryGetProperty("from", out var f) ? f.GetString() : null;
      if (string.IsNullOrEmpty(from)) return;

      string? texto = null;
      string? botonId = null;

      if (mensaje.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.Object)
      {
        texto = text.TryGetProperty("body", out var body) ? body.GetString() : null;
      }
      else if (mensaje.TryGetProperty("interactive", out var interactive)
               && interactive.ValueKind == JsonValueKind.Object)
      {
        // Botón apretado (quick reply) o elemento de una lista.
        if (interactive.TryGetProperty("button_reply", out var button)
            && button.TryGetProperty("id", out var bid))
        {
          botonId = bid.GetString();
        }
        else if (interactive.TryGetProperty("list_reply", out var list)
                 && list.TryGetProperty("id", out var lid))
        {
          botonId = lid.GetString();
        }
      }

      if (texto == null && botonId == null) return;

      var resultado = _notificacionTurnoServices.ProcesarRespuestaDelPaciente(from, texto, botonId);

      if (resultado.Atendido && !string.IsNullOrWhiteSpace(resultado.Mensaje))
      {
        // Le respondemos al paciente. Es texto libre: su respuesta abrió la
        // ventana de 24 h de atención.
        await _notificacionTurnoServices.EnviarRespuestaAsync(from, resultado.Mensaje!);
      }
      else if (!resultado.Atendido && !string.IsNullOrWhiteSpace(resultado.Mensaje))
      {
        // No entendimos o no hay turno, pero le damos una ayuda.
        await _notificacionTurnoServices.EnviarRespuestaAsync(from, resultado.Mensaje!);
      }
      else
      {
        _logger.LogInformation(
          "WhatsApp: mensaje de {Telefono} sin acción ({Error}).", from, resultado.Error);
      }
    }
  }
}
