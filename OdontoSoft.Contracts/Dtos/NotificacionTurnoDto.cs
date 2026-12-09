using OdontoSoft.Domain.Models;
using System;

namespace OdontoSoft.Contracts.Dtos
{
  /// <summary>
  /// Estado de una notificación de WhatsApp de un turno (outbox).
  /// El front la usa para mostrar si el recordatorio quedó pendiente,
  /// se envió o falló.
  /// </summary>
  public class NotificacionTurnoDto
  {
    public NotificacionTurnoDto()
    {
    }

    public NotificacionTurnoDto(NotificacionTurno n)
    {
      Id = n.Id;
      TurnoId = n.TurnoId;
      PacienteId = n.PacienteId;
      Paciente = n.Paciente?.Apellido + ", " + n.Paciente?.Nombre;
      Tipo = n.Tipo;
      Telefono = n.Telefono;
      Plantilla = n.Plantilla;
      Mensaje = n.Mensaje;
      Estado = n.Estado;
      Intentos = n.Intentos;
      UltimoError = n.UltimoError;
      FechaProgramada = n.FechaProgramada;
      FechaEnvio = n.FechaEnvio;
      MessageId = n.MessageId;
      RespuestaPaciente = n.RespuestaPaciente;
      ConfirmadoEn = n.ConfirmadoEn;
    }

    public int Id { get; set; }
    public int TurnoId { get; set; }
    public int PacienteId { get; set; }
    public string? Paciente { get; set; }
    public string Tipo { get; set; }
    public string Telefono { get; set; }
    public string? Plantilla { get; set; }
    public string Mensaje { get; set; }
    public string Estado { get; set; }
    public int Intentos { get; set; }
    public string? UltimoError { get; set; }
    public DateTime FechaProgramada { get; set; }
    public DateTime? FechaEnvio { get; set; }
    public string? MessageId { get; set; }

    /// <summary>Qué respondió el paciente (texto o botón apretado).</summary>
    public string? RespuestaPaciente { get; set; }

    /// <summary>Cuándo respondió el paciente.</summary>
    public DateTime? ConfirmadoEn { get; set; }
  }
}
