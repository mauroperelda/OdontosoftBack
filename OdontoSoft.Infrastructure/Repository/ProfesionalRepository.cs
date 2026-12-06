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
  public partial class ProfesionalRepository : GenericRepository<Profesional>, IProfesionalRepository
  {
    /*Ejemplo de reemplazo de mÃ©todos existentes*/

    //public override Provincia GetById(int id)
    //{
    //    return All()
    //        .Include(x => x.ProvinciaId)
    //        .FirstOrDefault(x=>x.Id == id);
    //}

    //Ejemplo para modificar la lista que llena el browser
    public override IQueryable<Profesional> AllForBrowser()
    {
      return base.AllForBrowser()
          .Include(x => x.Provincia)
          .Include(x => x.Localidad)
          .OrderBy(x => x.Apellido);
    }

    /// <summary>
    /// Profesional vinculado a un usuario de la base de identidad.
    /// La columna `usuario_id` no tiene FK (la identidad vive en otra base),
    /// así que el vínculo se resuelve por el id y no por el motor.
    /// </summary>
    public Profesional? GetByUsuarioId(int usuarioId)
    {
      return All().FirstOrDefault(x => x.UsuarioId == usuarioId);
    }


    /*Ejemplo de nuevos mÃ©todos - Recuerde ademas modificar la interfaz IProvinciaRepository*/

    //Ejemplo custom de getBy con un solo resultado
    //public Provincia GetByMiCampo(int miCampoId)
    //{
    //    return All().FirstOrDefault(x => x.MicampoId == miCampoId);
    //}

    //Ejemplo custom de getBy con una lista de resultado
    //public IQueryable<Provincia> GetByMiOtroCampo(int miOtroCampoId)
    //{
    //    return All().Where(x => x.MiOtroCampoId == miOtroCampoId);
    //}
  }
}
