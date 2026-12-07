using Mauro.Entities.Base;
using OdontoSoft.Domain.Base;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OdontoSoft.Domain.Models
{
  public class Turno : AuditedEntity
  {
    public int Id { get; set; }
    public int PacienteId { get; set; }
    public Paciente Paciente { get; set; }
    public int ProfesionalId { get; set; }
    public Profesional Profesional { get; set; }
    public DateTime Fecha { get; set; }
    public DateTime HoraInicio { get; set; }
    public DateTime? HoraFin { get; set; }
    public string? Observacion { get; set; }
    public Tratamiento Tratamiento { get; set; }
    public int? TratamientoId { get; set; }
    public int? EstadoTurnoId { get; set; }
    public EstadoTurno? EstadoTurno { get; set; }
    // Opcional: el consultorio / sucursal donde se atiende el turno.
    // Nullable para no romper turnos existentes que no tenían este FK.
    public int? UbicacionId { get; set; }
    public Ubicacion? Ubicacion { get; set; }

    // Sobreturno: se agenda en un horario ya ocupado (el profesional tiene
    // otro turno a la misma hora). La validación de conflicto de horario
    // la ignora cuando este flag está activo.
    public bool EsSobreturno { get; set; }

    // El paciente pidió que se le mande un recordatorio de WhatsApp 24 h
    // antes del turno. Es sólo la intención: el envío real lo hace el
    // worker a partir de la fila en la outbox (notificacion_turno).
    public bool EnviarRecordatorioWhatsApp { get; set; }

    // Avisos de WhatsApp de este turno. Se usa para saber si el paciente
    // confirmó desde su teléfono (notificacion_turno.confirmado_en).
    public ICollection<NotificacionTurno> Notificaciones { get; set; } = new List<NotificacionTurno>();

  }
}
