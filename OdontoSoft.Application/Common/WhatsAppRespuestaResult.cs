namespace OdontoSoft.Application.Common;

/// <summary>
/// Resultado de procesar una respuesta del paciente (texto o botón) que
/// llega por el webhook de WhatsApp.
/// </summary>
public class WhatsAppRespuestaResult
{
  /// <summary>True si se entendió la respuesta y se aplicó.</summary>
  public bool Atendido { get; set; }

  /// <summary>Turno afectado (si hubo).</summary>
  public int? TurnoId { get; set; }

  /// <summary>Texto que le vamos a responder al paciente.</summary>
  public string? Mensaje { get; set; }

  /// <summary>Motivo por el que no se pudo atender (para el log).</summary>
  public string? Error { get; set; }

  public static WhatsAppRespuestaResult Ok(int turnoId, string mensaje) =>
    new() { Atendido = true, TurnoId = turnoId, Mensaje = mensaje };

  public static WhatsAppRespuestaResult SinTurno(string mensaje) =>
    new() { Atendido = false, Mensaje = mensaje, Error = "El paciente no tiene turnos pendientes." };

  public static WhatsAppRespuestaResult Desconocido(string? error = null) =>
    new() { Atendido = false, Error = error };
}
