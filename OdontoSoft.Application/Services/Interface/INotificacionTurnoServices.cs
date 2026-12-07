using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Common;
using OdontoSoft.Domain.Models;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace OdontoSoft.Application.Services
{
  /// <summary>
  /// Outbox de las notificaciones de WhatsApp de los turnos.
  ///
  /// El flujo es: el alta de un turno con recordatorio deja una fila
  /// "Pendiente" programada 24 h antes; el worker la envía y la marca
  /// "Enviado" (o "Error"). Nada se manda dentro del request HTTP.
  /// </summary>
  public interface INotificacionTurnoServices
  {
    /// <summary>
    /// Programa el recordatorio de 24 h del turno (idempotente: si ya hay
    /// uno pendiente del mismo tipo, no duplica). Devuelve null si el
    /// paciente no tiene teléfono o si el turno no lo pidió.
    /// </summary>
    NotificacionTurno? ProgramarRecordatorio(Turno turno);

    /// <summary>
    /// Envía las notificaciones pendientes cuya fecha ya venció.
    /// Devuelve cuántas se procesaron (enviadas o fallidas).
    /// </summary>
    int EnviarPendientesVencidos();

    /// <summary>Reintenta el envío de una notificación puntual.</summary>
    ServiceResult Reintentar(int notificacionId);

    /// <summary>Historial de avisos de un turno.</summary>
    IReadOnlyList<NotificacionTurno> GetByTurno(int turnoId);

    /// <summary>
    /// Procesa la respuesta del paciente (texto escrito o botón apretado)
    /// que llega por el webhook de WhatsApp: confirma o cancela el turno
    /// pendiente más próximo y devuelve el texto para responderle.
    /// </summary>
    WhatsAppRespuestaResult ProcesarRespuestaDelPaciente(string telefono, string? texto, string? botonId);

    /// <summary>
    /// Le manda un texto libre al paciente. Sólo funciona dentro de la
    /// ventana de 24 h que abre la respuesta del paciente.
    /// </summary>
    Task EnviarRespuestaAsync(string telefono, string texto);
  }
}
