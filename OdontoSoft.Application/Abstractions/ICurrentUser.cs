namespace OdontoSoft.Application.Abstractions;

/// <summary>
/// Usuario actual resuelto desde el HttpContext. La implementaciÃ³n vive
/// en OdontoSoft.Infrastructure (AuthenticatedUser). El dominio y
/// Application solo conocen esta abstracciÃ³n.
/// </summary>
public interface ICurrentUser
{
  int Id { get; }
  string? UserName { get; }
  string? Email { get; }
  bool IsAdministrator { get; }
  bool IsSuperUser { get; }
  bool HasPermission(string permissionCode);

  /// <summary>
  /// ¿El usuario actual tiene el rol indicado? Los roles llegan en el claim
  /// "Rol" del JWT con estos códigos (ver <see cref="RoleCodes"/>).
  /// </summary>
  bool HasRole(string roleCode);
}
