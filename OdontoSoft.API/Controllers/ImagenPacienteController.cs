using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using OdontoSoft.Infrastructure.Http;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using OdontoSoft.Contracts.Dtos;

namespace OdontoSoft.API.Controllers
{
  [ApiController]
  [Authorize]
  [Route("api/[controller]")]
  public class ImagenPacienteController : ControllerBase
  {
    private readonly IUnitOfWork _unitOfWork;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<ImagenPacienteController> _logger;
    private readonly long _maxBytesPorPaciente;

    // Límite por tipo de archivo. Las imágenes (radiografías, fotos) pesan
    // poco; los PDF pueden ser un ficha clínica completa.
    private const long MaxImageSize = 10 * 1024 * 1024;   // 10 MB
    private const long MaxPdfSize = 30 * 1024 * 1024;     // 30 MB

    // Tope del request completo (permite varios archivos en una sola subida).
    private const long MaxRequestSize = 60 * 1024 * 1024; // 60 MB

    // MIME permitidos para evitar que suban .exe, .bat, etc.
    private static readonly HashSet<string> AllowedImageMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
      "image/jpeg",
      "image/jpg",
      "image/png",
      "image/webp",
    };

    private static readonly string[] AllowedImageExtensions = { ".jpg", ".jpeg", ".png", ".webp" };

    public ImagenPacienteController(
      IUnitOfWork unitOfWork,
      IWebHostEnvironment env,
      IConfiguration configuration,
      ILogger<ImagenPacienteController> logger)
    {
      _unitOfWork = unitOfWork;
      _env = env;
      _logger = logger;
      // Cuota de almacenamiento por paciente (200 MB por defecto).
      _maxBytesPorPaciente = configuration.GetValue("Uploads:MaxBytesPorPaciente", 200L * 1024 * 1024);
    }

    // GET api/imagenpaciente/historiaclinica/5
    [HttpGet("GetByHistoriaClinica/{historiaClinicaId}")]
    public ActionResult<IEnumerable<ImagenPacienteDto>> GetByHistoriaClinica(int historiaClinicaId)
    {
      var imagenes = _unitOfWork.ImagenPacienteRepository
        .GetByHistoriaClinicaId(historiaClinicaId);
      return Ok(imagenes.Select(i => new ImagenPacienteDto(i)).ToList());
    }

    // GET api/imagenpaciente/5
    [HttpGet("GetById/{id}")]
    public ActionResult<ImagenPacienteDto> GetById(int id)
    {
      var img = _unitOfWork.ImagenPacienteRepository.GetById(id);
      if (img == null) return ApiErrorResponse.NotFound("Archivo no encontrado.");
      return Ok(new ImagenPacienteDto(img));
    }

    // POST api/imagenpaciente/Upload/5
    // Acepta uno o varios archivos en `archivos` (multipart/form-data) +
    // `descripcion` (nota) y `categoria` (opcionales).
    //
    // El binario se guarda en la base (columna bytea): el disco del servidor
    // es efímero en Render y los archivos se perdían en cada redeploy.
    [HttpPost("Upload/{historiaClinicaId}")]
    [RequestSizeLimit(MaxRequestSize)]
    public async Task<ActionResult<IEnumerable<ImagenPacienteDto>>> Upload(
      int historiaClinicaId,
      List<IFormFile> archivos,
      [FromForm] string? descripcion,
      [FromForm] string? categoria)
    {
      if (archivos == null || archivos.Count == 0 || archivos.All(a => a.Length == 0))
        return ApiErrorResponse.BadRequest("No se recibió ningún archivo.");

      var categoriaNormalizada = NormalizarCategoria(categoria);
      var creados = new List<ImagenPaciente>();

      // Espacio ya usado por el paciente (cuota).
      long usados = _unitOfWork.ImagenPacienteRepository
        .GetByHistoriaClinicaId(historiaClinicaId)
        .Sum(x => x.TamanoBytes);

      foreach (var archivo in archivos)
      {
        if (archivo.Length == 0) continue;

        // Algunos navegadores mandan application/octet-stream en vez del MIME
        // real, así que también validamos por extensión.
        var mime = (archivo.ContentType ?? "").ToLowerInvariant();
        var ext = Path.GetExtension(archivo.FileName)?.ToLowerInvariant() ?? "";
        var esPdf = mime == "application/pdf" || ext == ".pdf";
        var esImagen = AllowedImageMimeTypes.Contains(mime) || AllowedImageExtensions.Contains(ext);

        if (!esPdf && !esImagen)
        {
          return ApiErrorResponse.BadRequest(
            "Tipo de archivo no permitido. Se aceptan imágenes JPG, PNG o WEBP y documentos PDF.");
        }

        var limite = esPdf ? MaxPdfSize : MaxImageSize;
        if (archivo.Length > limite)
        {
          return ApiErrorResponse.BadRequest(
            $"\"{archivo.FileName}\" supera el máximo permitido de {FormatearBytes(limite)}.");
        }

        // Cuota por paciente.
        if (usados + archivo.Length > _maxBytesPorPaciente)
        {
          return ApiErrorResponse.BadRequest(
            $"El paciente alcanzó el máximo de {FormatearBytes(_maxBytesPorPaciente)} de archivos.");
        }

        using var buffer = new MemoryStream();
        await archivo.CopyToAsync(buffer);
        var contenido = buffer.ToArray();

        var entity = new ImagenPaciente
        {
          HistoriaClinicaId = historiaClinicaId,
          NombreArchivo = archivo.FileName,
          RutaArchivo = null, // el binario vive en la base
          MimeType = string.IsNullOrEmpty(mime) ? "application/octet-stream" : mime,
          TamanoBytes = contenido.LongLength,
          Categoria = categoriaNormalizada,
          Contenido = contenido,
          Descripcion = string.IsNullOrWhiteSpace(descripcion) ? null : descripcion.Trim(),
          FechaSubida = DateTime.UtcNow,
        };

        _unitOfWork.ImagenPacienteRepository.Add(entity);
        usados += entity.TamanoBytes;
        creados.Add(entity);
      }

      _unitOfWork.Save();

      var dtos = creados.Select(i => new ImagenPacienteDto(i)).ToList();
      return CreatedAtAction(nameof(GetById), new { id = dtos[0].Id }, dtos);
    }

    // PUT api/imagenpaciente/5
    // Edita la categoría y la nota (no el binario).
    [HttpPut("Update/{id}")]
    public ActionResult<ImagenPacienteDto> Update(int id, [FromBody] ImagenPacienteDto vm)
    {
      var entity = _unitOfWork.ImagenPacienteRepository.GetById(id);
      if (entity == null) return ApiErrorResponse.NotFound("Archivo no encontrado.");

      entity.Descripcion = vm.Descripcion;
      entity.Categoria = NormalizarCategoria(vm.Categoria);
      _unitOfWork.ImagenPacienteRepository.Upsert(entity);
      _unitOfWork.Save();

      return Ok(new ImagenPacienteDto(entity));
    }

    // DELETE api/imagenpaciente/5
    [HttpDelete("Delete/{id}")]
    public IActionResult Delete(int id)
    {
      var entity = _unitOfWork.ImagenPacienteRepository.GetById(id);
      if (entity == null) return ApiErrorResponse.NotFound("Archivo no encontrado.");

      // Si el archivo venía del wwwroot (legacy), lo borramos de disco también.
      if (!string.IsNullOrWhiteSpace(entity.RutaArchivo))
      {
        string? physical = null;
        try
        {
          physical = Path.Combine(_env.WebRootPath, entity.RutaArchivo.Replace('/', Path.DirectorySeparatorChar));
          if (System.IO.File.Exists(physical))
            System.IO.File.Delete(physical);
        }
        catch (Exception fileEx)
        {
          // No abortamos la operación si falla el delete del archivo: el registro igual se va.
          _logger.LogError(fileEx, "No se pudo borrar el archivo físico {Path}", physical);
        }
      }

      _unitOfWork.ImagenPacienteRepository.Delete(entity.Id);
      _unitOfWork.Save();
      return NoContent();
    }

    // GET api/imagenpaciente/Download/5
    // Devuelve el binario. No usamos app.UseStaticFiles() (no está configurado),
    // por eso el controller sirve el archivo directamente.
    [HttpGet("Download/{id}")]
    public IActionResult Download(int id)
    {
      var entity = _unitOfWork.ImagenPacienteRepository.GetById(id);
      if (entity == null) return ApiErrorResponse.NotFound("Archivo no encontrado.");

      var mime = string.IsNullOrWhiteSpace(entity.MimeType) ? "application/octet-stream" : entity.MimeType;

      // Caso normal: el binario está en la base.
      if (entity.Contenido != null && entity.Contenido.Length > 0)
        return File(entity.Contenido, mime, entity.NombreArchivo);

      // Legacy: el archivo estaba en wwwroot.
      if (!string.IsNullOrWhiteSpace(entity.RutaArchivo))
      {
        var physical = Path.Combine(_env.WebRootPath, entity.RutaArchivo.Replace('/', Path.DirectorySeparatorChar));
        if (System.IO.File.Exists(physical))
        {
          var stream = new FileStream(physical, FileMode.Open, FileAccess.Read);
          return File(stream, mime, entity.NombreArchivo);
        }
      }

      return ApiErrorResponse.NotFound("El archivo no está disponible.");
    }

    // Categorías válidas. Las que no están en la lista llegan como "Otro".
    private static readonly HashSet<string> CategoriasValidas = new(StringComparer.OrdinalIgnoreCase)
    {
      "Radiografia",
      "FotoClinica",
      "Documento",
      "Otro",
    };

    private static string? NormalizarCategoria(string? categoria)
    {
      if (string.IsNullOrWhiteSpace(categoria)) return null;
      return CategoriasValidas.Contains(categoria.Trim()) ? categoria.Trim() : "Otro";
    }

    // "200 MB", "30 MB", "12.5 KB"... para los mensajes de límite.
    private static string FormatearBytes(long bytes)
    {
      if (bytes >= 1024L * 1024) return $"{bytes / 1024d / 1024d:0.##} MB";
      if (bytes >= 1024) return $"{bytes / 1024d:0.##} KB";
      return $"{bytes} B";
    }
  }
}
