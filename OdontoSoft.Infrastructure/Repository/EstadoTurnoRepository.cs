using OdontoSoft.Infrastructure.DAL;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace OdontoSoft.Infrastructure.Repository
{
  public partial class EstadoTurnoRepository : GenericRepository<EstadoTurno>, IEstadoTurnoRepository
  {
    /*Ejemplo de reemplazo de mÃ©todos existentes*/
    //public override EstadoTurno GetById(int id)
    //{{
    //    return All()
    //        .Include(x => x.ProvinciaId)
    //        .FirstOrDefault(x=>x.Id == id);
    //}}
    //public override IQueryable<EstadoTurno> AllForBrowser()
    //{{
    //    return base.AllForBrowser()
    //        .Include(x => x.Provincia)
    //        .OrderBy(x=>x.Descripcion);
    //}}
    //public EstadoTurno GetByMiCampo(int miCampoId)
    //{{
    //    return All().FirstOrDefault(x => x.MicampoId == miCampoId);
    //}}
    //public IQueryable<EstadoTurno> GetByMiOtroCampo(int miOtroCampoId)
    //{{
    //    return All().Where(x => x.MiOtroCampoId == miOtroCampoId);
    //}}

    /// <summary>Busca el estado por su nombre (ignora mayúsculas/espacios).</summary>
    public EstadoTurno? GetByNombre(string nombre)
    {
      if (string.IsNullOrWhiteSpace(nombre)) return null;
      var limpio = nombre.Trim().ToLower();
      return All().FirstOrDefault(e => e.Nombre != null && e.Nombre.Trim().ToLower() == limpio);
    }
  }
}

