using OdontoSoft.Domain.Base;
using System;

namespace OdontoSoft.Domain.Models
{
  /// <summary>
  /// Outbox de las notificaciones de WhatsApp de un turno.
  ///
  /// Cuando se agenda un turno con recordatorio, se inserta una fila con
  /// Estado = "Pendiente" y FechaProgramada = (inicio del turno - 24 h).
  /// El worker <c>WhatsAppNotificationWorker</c> la busca, la envía y la
  /// marca como "Enviado" (o "Error" con el detalle).
  ///
  /// El patrón outbox evita el problema clásico de "mandar el WhatsApp
  /// dentro del request HTTP": si la API de Meta se cuelga, el turno igual
  /// queda guardado y el mensaje se reintenta después.
  /// </summary>
  public class NotificacionTurno : AuditedEntity
  {
    public int Id { get; set; }

    public int TurnoId { get; set; }
    public Turno Turno { get; set; }

    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; }

    /// <summary>Tipo de aviso: "Recordatorio24h" | "Confirmacion".</summary>
    public string Tipo { get; set; }

    /// <summary>Número E.164 al que se manda (ej: 5491133334444).</summary>
    public string Telefono { get; set; }

    /// <summary>Nombre de la plantilla aprobada en Meta (si aplica).</summary>
    public string? Plantilla { get; set; }

    /// <summary>Texto del mensaje. Se usa para el modo log y como respaldo.</summary>
    public string Mensaje { get; set; }

    /// <summary>"Pendiente" | "Enviado" | "Error".</summary>
    public string Estado { get; set; }

    /// <summary>Cantidad de intentos de envío.</summary>
    public int Intentos { get; set; }

    /// <summary>Último error (texto de la API de Meta o excepción).</summary>
    public string? UltimoError { get; set; }

    /// <summary>Cuándo corresponde enviar el mensaje.</summary>
    public DateTime FechaProgramada { get; set; }

    /// <summary>Cuándo se envió realmente (null si sigue pendiente).</summary>
    public DateTime? FechaEnvio { get; set; }

    /// <summary>Id del mensaje devuelto por el proveedor.</summary>
    public string? MessageId { get; set; }

    /// <summary>
    /// Lo que respondió el paciente (el texto escrito o el id del botón
    /// apretado). Es la traza de que confirmó el turno desde WhatsApp.
    /// </summary>
    public string? RespuestaPaciente { get; set; }

    /// <summary>Cuándo respondió el paciente.</summary>
    public DateTime? ConfirmadoEn { get; set; }
  }
}
