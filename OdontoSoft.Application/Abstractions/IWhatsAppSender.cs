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
  /// Variable de la plantilla. El ORDEN importa: es el mismo en que se
  /// rellenan los <c>{{1}}</c>, <c>{{2}}</c>… del cuerpo de la plantilla
  /// en Meta, así que se guarda en una lista y no en un diccionario.
  /// </summary>
  public class WhatsAppVariable
  {
    /// <summary>Nombre descriptivo (sólo para logs y debug).</summary>
    public string Nombre { get; set; } = "";

    /// <summary>Valor que se manda.</summary>
    public string Valor { get; set; } = "";

    public WhatsAppVariable() { }

    public WhatsAppVariable(string nombre, string valor)
    {
      Nombre = nombre;
      Valor = valor;
    }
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

    /// <summary>
    /// Variables de la plantilla, en orden. Cada una rellena un placeholder
    /// del cuerpo: la primera va a {{1}}, la segunda a {{2}}, etc.
    /// </summary>
    public List<WhatsAppVariable> Variables { get; set; } = new();

    /// <summary>Texto libre (usado por el sender de log y como respaldo).</summary>
    public string? Texto { get; set; }

    /// <summary>Si es false se manda texto libre en vez de plantilla.</summary>
    public bool UsaPlantilla { get; set; } = true;

    /// <summary>
    /// Botones de acción. Sólo se usan con plantillas interactivas: el
    /// paciente aprieta uno y la respuesta vuelve al webhook.
    /// </summary>
    public List<WhatsAppBoton> Botones { get; set; } = new();

    /// <summary>
    /// Formas alternativas del mismo teléfono (ver
    /// <see cref="Common.TelefonoNormalizer.Variantes"/>). El sender las
    /// prueba sólo cuando Meta rechaza el destinatario por no estar en la
    /// lista de prueba (#131030).
    /// </summary>
    public List<string> VariantesTelefono { get; set; } = new();
  }

  /// <summary>Resultado de un intento de envío.</summary>
  public class WhatsAppEnvioResult
  {
    public bool Exitoso { get; set; }
    public string? MessageId { get; set; }
    public string? Error { get; set; }

    /// <summary>
    /// True si el envío no se pudo hacer porque la plantilla todavía no está
    /// aprobada en Meta. No es un fallo: el aviso queda encolado y se reintenta
    /// más tarde (cuando Meta la apruebe).
    /// </summary>
    public bool PendienteAprobacion { get; set; }

    public static WhatsAppEnvioResult Ok(string? messageId = null) =>
      new() { Exitoso = true, MessageId = messageId };

    public static WhatsAppEnvioResult Fail(string error) =>
      new() { Exitoso = false, Error = error };

    public static WhatsAppEnvioResult Pendiente(string motivo) =>
      new() { Exitoso = false, PendienteAprobacion = true, Error = motivo };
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
    /// True si el proveedor manda los botones de confirmación ("Confirmar" /
    /// "No puedo"). No todas las cuentas de WhatsApp Business pueden usar
    /// botones de respuesta rápida (Meta lo habilita sólo en algunas), y la
    /// plantilla tiene que tenerlos: si se mandan botones a una plantilla
    /// que no los tiene, Meta rechaza el mensaje.
    /// </summary>
    bool EnviarBotones { get; }

    /// <summary>
    /// False si el proveedor no tiene credenciales cargadas. En ese caso el
    /// worker deja las notificaciones en "Pendiente" y avisa por log.
    /// </summary>
    bool EstaConfigurado { get; }

    Task<WhatsAppEnvioResult> EnviarAsync(WhatsAppMensaje mensaje, CancellationToken cancellationToken = default);
  }
}
