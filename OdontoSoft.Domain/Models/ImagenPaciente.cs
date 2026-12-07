using OdontoSoft.Domain.Base;

namespace OdontoSoft.Domain.Models
{
  /// <summary>
  /// Archivo asociado a la historia clínica de un paciente
  /// (radiografías, fotos intraorales, documentos escaneados).
  ///
  /// El binario vive en la base (columna <c>contenido</c>, bytea): el disco
  /// del servidor es efímero en Render y los archivos se perdían en cada
  /// redeploy. <c>RutaArchivo</c> queda sólo para los registros antiguos que
  /// apuntaban a un archivo en wwwroot.
  /// </summary>
  public class ImagenPaciente : AuditedEntity
  {
    public int HistoriaClinicaId { get; set; }
    public HistoriaClinica HistoriaClinica { get; set; }
    /// <summary>Nombre original que tenía el archivo en el cliente.</summary>
    public string NombreArchivo { get; set; }
    /// <summary>
    /// Ruta relativa en wwwroot (legacy). Null cuando el binario está en la
    /// base, que es lo habitual desde la migration AddImagenContenido.
    /// </summary>
    public string? RutaArchivo { get; set; }
    public string MimeType { get; set; }
    public long TamanoBytes { get; set; }
    /// <summary>
    /// Categoría del archivo: "Radiografia", "FotoClinica", "Documento" u
    /// "Otro". Null = sin categoría.
    /// </summary>
    public string? Categoria { get; set; }
    /// <summary>El binario del archivo.</summary>
    public byte[]? Contenido { get; set; }
    /// <summary>Nota del usuario (ej: "Rx periapical molar inferior").</summary>
    public string? Descripcion { get; set; }
    public DateTime FechaSubida { get; set; }
  }
}
