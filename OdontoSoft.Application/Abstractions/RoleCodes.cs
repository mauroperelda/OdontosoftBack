namespace OdontoSoft.Application.Abstractions;

/// <summary>
/// Códigos de los roles de usuario. Son los mismos que viaja en el claim
/// "Rol" del JWT (los emite la API de identidad) y los que se guardan en la
/// tabla Rol de la base de identidad.
///
/// Viven en Application (no en Infrastructure) para que los servicios de
/// negocio puedan usar la regla "sólo el administrador y la recepción pueden
/// elegir el profesional" sin depender de la infraestructura.
/// </summary>
public static class RoleCodes
{
  /// <summary>Administrador: acceso total.</summary>
  public const string ADMIN = "admin";

  /// <summary>Odontólogo/a: agenda turnos para sí mismo.</summary>
  public const string PROFESIONAL = "profesional";

  /// <summary>Recepcionista / secretaria: atiende al paciente y agenda para cualquiera.</summary>
  public const string RECEPCIONISTA = "recepcionista";
}
