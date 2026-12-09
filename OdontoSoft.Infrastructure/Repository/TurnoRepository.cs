using Microsoft.EntityFrameworkCore;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OdontoSoft.Infrastructure.Repository
{
  public partial class TurnoRepository : GenericRepository<Turno>, ITurnoRepository
  {
    /*Ejemplo de reemplazo de mÃ©todos existentes*/

    //public override Localidad GetById(int id)
    //{
    //    return All()
    //        .Include(x => x.ProvinciaId)
    //        .FirstOrDefault(x=>x.Id == id);
    //}

    //Ejemplo para modificar la lista que llena el browser
    //public override IQueryable<Localidad> AllForBrowser()
    //{
    //    return base.AllForBrowser()
    //        .Include(x => x.Provincia)
    //        .OrderBy(x=>x.Descripcion);
    //}


    /*Ejemplo de nuevos mÃ©todos - Recuerde ademas modificar la interfaz ILocalidadRepository*/

    //Ejemplo custom de getBy con un solo resultado
    //public Localidad GetByMiCampo(int miCampoId)
    //{
    //    return All().FirstOrDefault(x => x.MicampoId == miCampoId);
    //}

    //Ejemplo custom de getBy con una lista de resultado
    //public IQueryable<Localidad> GetByMiOtroCampo(int miOtroCampoId)
    //{
    //    return All().Where(x => x.MiOtroCampoId == miOtroCampoId);
    //}

    public Turno GetByTurnoId(int id)
    {
      return All().Include(x => x.Paciente).Include(x => x.Profesional).Include(x => x.Tratamiento).Include(x => x.EstadoTurno).Include(x => x.Ubicacion).FirstOrDefault(x => x.Id == id);
    }
    public IQueryable<Turno> GetAll()
    {
      return All().Include(x => x.Paciente)
                  .Include(x => x.Profesional)
                  .Include(x => x.Tratamiento)
                  .Include(x => x.EstadoTurno)
                  .Include(x => x.Ubicacion)
                  // Los avisos de WhatsApp: con esto sabemos si el paciente
                  // confirmó el turno respondiendo el recordatorio.
                  .Include(x => x.Notificaciones);
    }

    public Turno GetByProfesionalByHoraInicio(int profesionalId, DateTime? horaInicio)
    {
      return All().FirstOrDefault(x => x.ProfesionalId == profesionalId && x.HoraInicio == horaInicio);
    }

    /// <summary>
    /// Turnos de un profesional en una fecha. Sirve para detectar el
    /// solapamiento de horarios al agendar (no sólo la hora exacta).
    /// </summary>
    public List<Turno> GetByProfesionalEnFecha(int profesionalId, DateTime fecha)
    {
      return All()
        .Where(x => x.ProfesionalId == profesionalId && x.HoraInicio.Date == fecha.Date)
        .OrderBy(x => x.HoraInicio)
        .ToList();
    }

    /// <summary>
    /// El turno más próximo del paciente a partir de una fecha. Sirve para
    /// resolver qué turno confirma el paciente cuando responde al recordatorio
    /// por WhatsApp.
    /// </summary>
    public Turno? GetProximoPendiente(int pacienteId, DateTime desde)
    {
      return All()
        .Include(x => x.EstadoTurno)
        .Include(x => x.Ubicacion)
        .Where(x => x.PacienteId == pacienteId && x.HoraInicio >= desde)
        .OrderBy(x => x.HoraInicio)
        .FirstOrDefault(x => x.EstadoTurno == null || x.EstadoTurno.Nombre == "Pendiente");
    }
  }
}
