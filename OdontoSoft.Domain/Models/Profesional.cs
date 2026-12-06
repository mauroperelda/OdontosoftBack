using OdontoSoft.Domain.Base;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace OdontoSoft.Domain.Models
{
  public class Profesional : AuditedEntity
  {
    public string? Nombre { get; set; }
    public string? Apellido { get; set; }
    public string? Dni { get; set; }
    public string? Celular { get; set; }
    public DateTime? FechaNacimiento { get; set; }
    public string? Domicilio { get; set; }
    public int? ProvinciaId { get; set; }
    public Provincia? Provincia { get; set; }
    public int? LocalidadId { get; set; }
    public Localidad? Localidad { get; set; }
    public string? Email { get; set; }
    public string? Cuit { get; set; }

    /// <summary>
    /// Id del usuario (tabla `User` de la base de identidad `odontosoft_auth`)
    /// al que corresponde este profesional.
    ///
    /// NO hay FK: la identidad vive en otra base de datos (ApiGetToken).
    /// Es el mismo criterio que ya usan las columnas de auditoría
    /// (CreatedUserId / UpdatedUserId), que también guardan el User.id sin
    /// restricción referencial.
    ///
    /// Null = el profesional no tiene cuenta de usuario (por ejemplo un
    /// profesional externo al que sólo se le cargan turnos).
    /// </summary>
    public int? UsuarioId { get; set; }

    public override string ToString()
    {
      return $"{Apellido}, {Nombre}";
    }
  }
}
