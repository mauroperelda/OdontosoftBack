using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace OdontoSoft.Application.Abstractions
{
  /// <summary>
  /// Botón de acción (CTA) de un mensaje de WhatsApp. Cuando el paciente
  /// lo aprieta, Meta nos avisa por webhook con el <see cref="Id"/>.
  /// </summary>
  public class WhatsAppBoton
  {
    /// <summary>Texto que ve el paciente (máx. 20 caracteres).</summary>
    public string Titulo { get; set; } = "";

    /// <summary>Identificador que vuelve en el webhook (payload del botón).</summary>
    public string Id { get; set; } = "";
  }

  /// <summary>
  /// Mensaje de WhatsApp saliente. Si <see cref="UsaPlantilla"/> es true se
  /// manda con la plantilla aprobada en Meta (obligatorio fuera de la ventana
  /// de 24 h de atención); si es false se manda texto libre.
  /// </summary>
  public class WhatsAppMensaje
  {
    /// <summary>Número en formato E.164, sin signos (ej: 5491133334444).</summary>
    public string Telefono { get; set; } = "";

    /// <summary>Nombre de la plantilla en Meta (sin el namespace de idioma).</summary>
    public string? Plantilla { get; set; }

    /// <summary>Idioma de la plantilla (ej: es_AR).</summary>
    public string Idioma { get; set; } = "es_AR";

    /// <summary>Variables de la plantilla (body, date_time, ...).</summary>
    public Dictionary<string, string> Variables { get; set; } = new();

    /// <summary>Texto libre (usado por el sender de log y como respaldo).</summary>
    public string? Texto { get; set; }

    /// <summary>Si es false se manda texto libre en vez de plantilla.</summary>
    public bool UsaPlantilla { get; set; } = true;

    /// <summary>
    /// Botones de acción. Sólo se usan con plantillas interactivas: el
    /// paciente aprieta uno y la respuesta vuelve al webhook.
    /// </summary>
    public List<WhatsAppBoton> Botones { get; set; } = new();
  }

  /// <summary>Resultado de un intento de envío.</summary>
  public class WhatsAppEnvioResult
  {
    public bool Exitoso { get; set; }
    public string? MessageId { get; set; }
    public string? Error { get; set; }

    public static WhatsAppEnvioResult Ok(string? messageId = null) =>
      new() { Exitoso = true, MessageId = messageId };

    public static WhatsAppEnvioResult Fail(string error) =>
      new() { Exitoso = false, Error = error };
  }

  /// <summary>
  /// Puerto de salida para los WhatsApp. La implementación real (Cloud API de
  /// Meta) vive en Infrastructure; la Application sólo conoce esta interfaz,
  /// así que el proveedor se puede cambiar (o apagar) sin tocar la lógica.
  /// </summary>
  public interface IWhatsAppSender
  {
    /// <summary>Nombre del proveedor, para logs y diagnóstico.</summary>
    string Nombre { get; }

    /// <summary>
    /// Nombre de la plantilla que el proveedor usa para el recordatorio.
    /// Lo define el proveedor (configuración), no la lógica de negocio: la
    /// Application sólo lo copia en la fila de la outbox.
    /// </summary>
    string PlantillaRecordatorio { get; }

    /// <summary>
    /// False si el proveedor no tiene credenciales cargadas. En ese caso el
    /// worker deja las notificaciones en "Pendiente" y avisa por log.
    /// </summary>
    bool EstaConfigurado { get; }

    Task<WhatsAppEnvioResult> EnviarAsync(WhatsAppMensaje mensaje, CancellationToken cancellationToken = default);
  }
}
