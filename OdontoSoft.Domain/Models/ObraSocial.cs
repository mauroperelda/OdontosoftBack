using OdontoSoft.Domain.Base;

namespace OdontoSoft.Domain.Models
{
  /// <summary>
  /// Catálogo de obras sociales (medicina prepaga / obras sociales).
  ///
  /// Es una entidad de catálogo, como <see cref="EstadoTurno"/> o
  /// <see cref="Provincia"/>: el front la consulta con
  /// <c>GET /api/obraSocial/GetAll</c> para armar el combo del dato de
  /// obra social del paciente.
  ///
  /// La tabla se crea con la migration <c>AddObraSocial</c>, que además
  /// la puebla con las obras sociales más usadas.
  /// </summary>
  public class ObraSocial : Entity
  {
    public string Nombre { get; set; }

    public override string ToString()
    {
      return Nombre;
    }
  }
}
