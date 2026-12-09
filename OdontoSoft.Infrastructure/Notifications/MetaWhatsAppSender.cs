using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace OdontoSoft.Infrastructure.Notifications;

/// <summary>
/// Envío de WhatsApp contra la WhatsApp Business Cloud API de Meta.
///
/// La Cloud API exige plantillas aprobadas para los mensajes fuera de la
/// ventana de 24 h de atención (que es el caso de un recordatorio de turno).
/// Por eso la plantilla manda un único parámetro de cuerpo con el texto
/// completo: la plantilla en Meta debe tener un solo placeholder ({{1}}).
///
/// Configuración (sección "WhatsApp" del appsettings):
///   Provider: "Meta"
///   Enabled: true
///   PhoneNumberId: "1234567890"
///   AccessToken: "EAAG..."
///   GraphVersion: "v21.0"
///   PlantillaRecordatorio: "recordatorio_turno"
/// </summary>
public class MetaWhatsAppSender : IWhatsAppSender
{
  private readonly HttpClient _http;
  private readonly WhatsAppOptions _options;
  private readonly ILogger<MetaWhatsAppSender> _logger;

  public MetaWhatsAppSender(HttpClient http, WhatsAppOptions options, ILogger<MetaWhatsAppSender> logger)
  {
    _http = http;
    _options = options;
    _logger = logger;
  }

  public string Nombre => "Meta Cloud API";

  public string PlantillaRecordatorio => _options.PlantillaRecordatorio;

  public bool EnviarBotones => _options.EnviarBotones;

  public bool EstaConfigurado => _options.EstaConfigurado;

  public async Task<WhatsAppEnvioResult> EnviarAsync(WhatsAppMensaje mensaje, CancellationToken cancellationToken = default)
  {
    if (!EstaConfigurado)
      return WhatsAppEnvioResult.Fail("WhatsApp no está configurado (faltan PhoneNumberId / AccessToken o Enabled=false).");

    if (string.IsNullOrWhiteSpace(mensaje.Telefono))
      return WhatsAppEnvioResult.Fail("El mensaje no tiene número de destinatario.");

    // El número principal y sus variantes (mismo teléfono, otro formato).
    var intentos = new List<string> { mensaje.Telefono };
    foreach (var variante in mensaje.VariantesTelefono)
      if (!intentos.Contains(variante)) intentos.Add(variante);

    string? ultimoError = null;

    foreach (var numero in intentos)
    {
      var resultado = await EnviarA(mensaje, numero, cancellationToken);

      // La plantilla todavía no está aprobada en Meta (#132001). No es un
      // fallo del envío: el aviso queda encolado para reintentarse.
      if (!resultado.Exitoso && EsPlantillaSinAprobar(resultado.Error))
      {
        _logger.LogWarning(
          "WhatsApp: la plantilla todavía no está aprobada en Meta ({Error}). Se reintenta más tarde.",
          resultado.Error);
        return WhatsAppEnvioResult.Pendiente(resultado.Error ?? "Plantilla pendiente de aprobación.");
      }

      // La plantilla en Meta puede tener un solo placeholder ({{1}}) en
      // lugar de uno por variable. En ese caso Meta rechaza el envío con
      // "parameter count does not match": reintentamos mandando todo el
      // texto en una sola variable, que es lo que espera esa plantilla.
      if (!resultado.Exitoso && mensaje.UsaPlantilla && mensaje.Variables.Count > 1
          && EsErrorDeCantidadDeVariables(resultado.Error))
      {
        _logger.LogWarning(
          "WhatsApp: la plantilla no acepta {Cantidad} variables; se reintenta con una sola.",
          mensaje.Variables.Count);
        resultado = await EnviarA(mensaje, numero, cancellationToken, unaVariable: true);
      }

      if (resultado.Exitoso)
      {
        if (numero != mensaje.Telefono)
        {
          _logger.LogInformation(
            "WhatsApp: el número {Principal} fue rechazado por la lista de prueba; el envío funcionó con {Variante}.",
            mensaje.Telefono, numero);
        }
        return resultado;
      }

      ultimoError = resultado.Error;

      // Sólo reintentamos con otra variante si el problema es la lista de
      // destinatarios de prueba (formato del número), no cualquier otro.
      if (resultado.Error == null || !resultado.Error.Contains("131030"))
        return resultado;
    }

    return WhatsAppEnvioResult.Fail(ultimoError ?? "No se pudo enviar el mensaje.");
  }

  /// <summary>
  /// True si el error de Meta es el de "la cantidad de variables no coincide
  /// con la de la plantilla" (#132000).
  /// </summary>
  private static bool EsErrorDeCantidadDeVariables(string? error)
  {
    if (string.IsNullOrEmpty(error)) return false;
    return error.Contains("132000")
      || error.Contains("does not match")
      || error.Contains("parameter count");
  }

  /// <summary>
  /// True si la plantilla todavía no está aprobada en Meta. Meta responde
  /// #132001 ("Template name does not exist in the translation") mientras la
  /// plantilla está en revisión.
  /// </summary>
  private static bool EsPlantillaSinAprobar(string? error)
  {
    if (string.IsNullOrEmpty(error)) return false;
    return error.Contains("132001")
      || error.Contains("does not exist in the translation")
      || error.Contains("not approved");
  }

  /// <summary>Un envío contra la Graph API, a un número puntual.</summary>
  private async Task<WhatsAppEnvioResult> EnviarA(
    WhatsAppMensaje mensaje,
    string numero,
    CancellationToken cancellationToken,
    bool unaVariable = false)
  {
    var url = $"https://graph.facebook.com/{_options.GraphVersion}/{_options.PhoneNumberId}/messages";
    var payload = mensaje.UsaPlantilla && !string.IsNullOrWhiteSpace(mensaje.Plantilla)
      ? ConstruirPayloadPlantilla(mensaje, numero, unaVariable)
      : ConstruirPayloadTexto(mensaje, numero);

    try
    {
      using var request = new HttpRequestMessage(HttpMethod.Post, url)
      {
        Content = JsonContent.Create(payload),
      };
      request.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", _options.AccessToken);

      using var response = await _http.SendAsync(request, cancellationToken);
      var body = await response.Content.ReadAsStringAsync(cancellationToken);

      if (!response.IsSuccessStatusCode)
      {
        _logger.LogWarning("Meta rechazó el mensaje a {Numero}: {Status} {Body}", numero, (int)response.StatusCode, body);
        return WhatsAppEnvioResult.Fail($"Meta devolvió {(int)response.StatusCode}: {ExtraerError(body)}");
      }

      var messageId = ExtraerMessageId(body);
      return WhatsAppEnvioResult.Ok(messageId);
    }
    catch (Exception ex)
    {
      return WhatsAppEnvioResult.Fail(ex.Message);
    }
  }

  private static object ConstruirPayloadPlantilla(
    WhatsAppMensaje mensaje,
    string numero,
    bool unaVariable = false)
  {
    var parametros = new List<object>();
    if (unaVariable)
    {
      // Plantilla de un solo placeholder: va todo el texto en una variable.
      parametros.Add(new { type = "text", text = mensaje.Texto ?? "" });
    }
    else if (mensaje.Variables.Count > 0)
    {
      // Las variables van en orden: la primera rellena {{1}}, la segunda
      // {{2}}, etc. (el orden es el de la plantilla en Meta).
      foreach (var variable in mensaje.Variables)
        parametros.Add(new { type = "text", text = variable.Valor });
    }
    else
    {
      parametros.Add(new { type = "text", text = mensaje.Texto ?? "" });
    }

    // Componentes: el cuerpo + un componente por botón de respuesta rápida.
    // El título del botón lo define la plantilla; por el API sólo viaja el
    // "payload", que es lo que vuelve en el webhook (interactive.button_reply.id).
    var componentes = new List<object>
    {
      new
      {
        type = "body",
        parameters = parametros.ToArray(),
      }
    };

    for (int i = 0; i < mensaje.Botones.Count; i++)
    {
      componentes.Add(new
      {
        type = "button",
        sub_type = "quick_reply",
        index = i.ToString(),
        parameters = new[] { new { type = "payload", payload = mensaje.Botones[i].Id } },
      });
    }

    return new
    {
      messaging_product = "whatsapp",
      recipient_type = "individual",
      to = numero,
      type = "template",
      template = new
      {
        name = mensaje.Plantilla,
        language = new { code = string.IsNullOrWhiteSpace(mensaje.Idioma) ? "es_AR" : mensaje.Idioma },
        components = componentes.ToArray()
      }
    };
  }

  private static object ConstruirPayloadTexto(WhatsAppMensaje mensaje, string numero)
  {
    return new
    {
      messaging_product = "whatsapp",
      recipient_type = "individual",
      to = numero,
      type = "text",
      text = new { body = mensaje.Texto ?? "" },
    };
  }

  /// <summary>Saca el wamid del cuerpo de la respuesta de Meta.</summary>
  private static string? ExtraerMessageId(string body)
  {
    try
    {
      using var doc = JsonDocument.Parse(body);
      if (doc.RootElement.TryGetProperty("messages", out var messages)
          && messages.ValueKind == JsonValueKind.Array
          && messages.GetArrayLength() > 0)
      {
        var first = messages[0];
        if (first.TryGetProperty("id", out var id)) return id.GetString();
      }
    }
    catch (JsonException)
    {
      // Respuesta no-JSON: no es grave, sólo no hay id.
    }
    return null;
  }

  /// <summary>Saca el mensaje de error de la respuesta de Meta.</summary>
  private static string ExtraerError(string body)
  {
    try
    {
      using var doc = JsonDocument.Parse(body);
      if (doc.RootElement.TryGetProperty("error", out var error))
      {
        if (error.TryGetProperty("message", out var message)) return message.GetString() ?? body;
      }
    }
    catch (JsonException)
    {
      // No es JSON: devolvemos el cuerpo crudo.
    }
    return body;
  }
}
