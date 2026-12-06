namespace OdontoSoft.Contracts.Dtos
{
  /// <summary>
  /// DTO del catálogo de obras sociales.
  ///
  /// Es lo que devuelve <c>GET /api/obraSocial/GetAll</c> para armar el
  /// combo del dato de obra social en el alta/edición de paciente.
  /// </summary>
  public class ObraSocialDto
  {
    public int Id { get; set; }
    public string Nombre { get; set; }
    public bool Disabled { get; set; }
  }
}
