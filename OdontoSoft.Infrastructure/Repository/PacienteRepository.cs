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
  public partial class PacienteRepository : GenericRepository<Paciente>, IPacienteRepository
  {
    /*Ejemplo de reemplazo de mÃ©todos existentes*/

    //public override Provincia GetById(int id)
    //{
    //    return All()
    //        .Include(x => x.ProvinciaId)
    //        .FirstOrDefault(x=>x.Id == id);
    //}

    //Ejemplo para modificar la lista que llena el browser
    public override IQueryable<Paciente> AllForBrowser()
    {
      return base.AllForBrowser()
          .Include(x => x.Provincia)
          .Include(x => x.Localidad)
          .OrderBy(x => x.Apellido);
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

    /// <summary>
    /// Busca al paciente por su celular. El número puede estar cargado en
    /// cualquier formato ("11 3333-4444", "+54 9 11 3333-4444", ...), así que
    /// se compara el número local (sin código de país ni de área) de los dos
    /// lados. Sirve para emparejar un WhatsApp entrante, que Meta manda en
    /// el formato legado (54 + área + 15 + local), con el celular cargado.
    /// </summary>
    public Paciente? GetByCelular(string digitos)
    {
      if (string.IsNullOrWhiteSpace(digitos)) return null;

      var local = new string(digitos.Where(char.IsDigit).ToArray());
      if (local.Length == 0) return null;

      var candidatos = All()
        .Where(p => p.Celular != null)
        .ToList();

      return candidatos.FirstOrDefault(p =>
      {
        var localPaciente = OdontoSoft.Application.Common.TelefonoNormalizer.Local(p.Celular);
        if (localPaciente.Length == 0) return false;
        if (localPaciente == local) return true;

        // El celular cargado puede tener menos dígitos (p. ej. sin área):
        // en ese caso se acepta que uno termine con el otro.
        return localPaciente.EndsWith(local) || local.EndsWith(localPaciente);
      });
    }

  }
}
