namespace OdontoSoft.Infrastructure.Notifications;

/// <summary>
/// Configuración del canal de WhatsApp (sección "WhatsApp" del appsettings).
///
/// Provider = "Meta" → usa la WhatsApp Business Cloud API de Meta.
/// Provider = "Log"  → no manda nada, sólo deja registro en el log (modo
/// desarrollo: sirve para ver la plantilla sin gastar conversaciones).
/// </summary>
public class WhatsAppOptions
{
  public const string SectionName = "WhatsApp";

  /// <summary>"Meta" | "Log".</summary>
  public string Provider { get; set; } = "Log";

  /// <summary>Si es false, el worker no manda nada aunque haya credenciales.</summary>
  public bool Enabled { get; set; }

  /// <summary>Versión de la Graph API (ej: "v21.0").</summary>
  public string GraphVersion { get; set; } = "v21.0";

  /// <summary>Id del número de WhatsApp en Meta (Phone Number Id).</summary>
  public string? PhoneNumberId { get; set; }

  /// <summary>Token de acceso permanente o temporal de la WABA.</summary>
  public string? AccessToken { get; set; }

  /// <summary>Nombre de la plantilla aprobada en Meta para el recordatorio.</summary>
  public string PlantillaRecordatorio { get; set; } = "recordatorio_turno";

  /// <summary>
  /// Si el recordatorio lleva botones de respuesta rápida ("Confirmar" /
  /// "No puedo"). Sólo si la plantilla de Meta los tiene: hay cuentas de
  /// WhatsApp Business a las que Meta no les habilita los botones con
  /// payload, y en ese caso el paciente confirma escribiendo "SI".
  /// </summary>
  public bool EnviarBotones { get; set; }

  /// <summary>Idioma de la plantilla.</summary>
  public string IdiomaPlantilla { get; set; } = "es_AR";

  /// <summary>¿Tiene todo lo necesario para mandar mensajes?</summary>
  public bool EstaConfigurado =>
    Enabled
    && !string.IsNullOrWhiteSpace(PhoneNumberId)
    && !string.IsNullOrWhiteSpace(AccessToken);

  /// <summary>
  /// Token que usamos para responderle a Meta cuando configura el webhook
  /// (GET ?hub.mode=subscribe&amp;hub.verify_token=...).
  /// </summary>
  public string VerifyToken { get; set; } = "";

  /// <summary>
  /// App Secret de la app de Meta. Se usa para validar la firma
  /// X-Hub-Signature-256 de los webhooks: sin esto, cualquiera podría
  /// "confirmar" turnos a nombre de un paciente.
  /// </summary>
  public string AppSecret { get; set; } = "";
}
