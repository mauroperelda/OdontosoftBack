using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Application.Common;
using OdontoSoft.Application.Services;
using OdontoSoft.Contracts.Dtos;
using OdontoSoft.Domain.Models;
using OdontoSoft.Infrastructure.Http;

namespace OdontoSoft.API.Controllers
{
  /// <summary>
  /// Catálogo de obras sociales. Es el endpoint que usa el front para
  /// armar el combo del dato de obra social en el alta/edición de paciente
  /// (<c>GET /api/obraSocial/GetAll</c>).
  ///
  /// El paciente guarda el id del catálogo (ObraSocialId) más el nombre en
  /// texto (ObraSocialNombre), así puede seguir funcionando aunque la obra
  /// social se haya cargado a mano y no exista en el catálogo.
  /// </summary>
  [ApiController]
  [Authorize]
  [Route("api/[controller]")]
  public class ObraSocialController : ControllerBase
  {
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;
    private readonly IObraSocialServices _obraSocialServices;

    public ObraSocialController(
      IUnitOfWork unitOfWork,
      IMapper mapper,
      IObraSocialServices obraSocialServices)
    {
      _unitOfWork = unitOfWork;
      _mapper = mapper;
      _obraSocialServices = obraSocialServices;
    }

    // GET api/obraSocial/GetAll
    [HttpGet("GetAll")]
    public ActionResult<IEnumerable<ObraSocialDto>> GetAll()
    {
      var obras = _unitOfWork.ObraSocialRepository.GetAllEnabled()
        .OrderBy(o => o.Nombre)
        .ToList();
      return Ok(_mapper.Map<List<ObraSocialDto>>(obras));
    }

    // GET api/obraSocial/GetById/5
    [HttpGet("GetById/{id}")]
    public ActionResult<ObraSocialDto> GetById(int id)
    {
      var obra = _unitOfWork.ObraSocialRepository.GetById(id);
      if (obra == null) return ApiErrorResponse.NotFound("Obra social no encontrada.");
      return Ok(_mapper.Map<ObraSocialDto>(obra));
    }

    // POST api/obraSocial/Create
    // Validación de shape delegada a ObraSocialDtoValidator (FluentValidation).
    // Validación de unicidad de nombre delegada a IObraSocialServices.
    [HttpPost("Create")]
    public async Task<ActionResult<ObraSocialDto>> Create([FromBody] ObraSocialDto vm)
    {
      var nombreCheck = await _obraSocialServices.ValidarNombreUnicoAsync(vm.Nombre);
      if (!nombreCheck.IsSuccess) return BadRequest(nombreCheck);

      var obra = _mapper.Map<ObraSocial>(vm);
      obra.Id = 0; // el id lo genera la base
      obra.Nombre = obra.Nombre?.Trim();

      _unitOfWork.ObraSocialRepository.Add(obra);
      _unitOfWork.Save();
      return CreatedAtAction(nameof(GetById), new { id = obra.Id }, _mapper.Map<ObraSocialDto>(obra));
    }

    // PUT api/obraSocial/Update/5
    [HttpPut("Update/{id}")]
    public async Task<ActionResult<ObraSocialDto>> Update(int id, [FromBody] ObraSocialDto vm)
    {
      var obra = _unitOfWork.ObraSocialRepository.GetById(id);
      if (obra == null) return ApiErrorResponse.NotFound("Obra social no encontrada.");

      var nombreCheck = await _obraSocialServices.ValidarNombreUnicoAsync(vm.Nombre, excludeObraSocialId: id);
      if (!nombreCheck.IsSuccess) return BadRequest(nombreCheck);

      vm.Id = id;
      _mapper.Map(vm, obra);
      obra.Nombre = obra.Nombre?.Trim();

      _unitOfWork.ObraSocialRepository.Upsert(obra);
      _unitOfWork.Save();
      return Ok(_mapper.Map<ObraSocialDto>(obra));
    }

    // DELETE api/obraSocial/Delete/5
    [HttpDelete("Delete/{id}")]
    public async Task<IActionResult> Delete(int id)
    {
      var obra = _unitOfWork.ObraSocialRepository.GetById(id);
      if (obra == null) return ApiErrorResponse.NotFound("Obra social no encontrada.");

      // La FK del paciente es Restrict: si hay pacientes con esta obra social
      // asignada, el borrado falla en la base. Lo detectamos antes para
      // devolver un 400 con un mensaje claro en vez de un error genérico.
      var enUso = _unitOfWork.PacienteRepository.GetAllEnabled()
        .Any(p => p.ObraSocialId == id);
      if (enUso)
      {
        return ApiErrorResponse.BadRequest(
          "No se puede eliminar la obra social porque hay pacientes que la tienen asignada.");
      }

      await _unitOfWork.ObraSocialRepository.Delete(id);
      _unitOfWork.Save();
      return NoContent();
    }

    // Traduce un ServiceResult fallido a IActionResult 400 con field-keyed errors.
    private ActionResult BadRequest(ServiceResult result)
    {
      var fieldErrors = result.FieldErrors?
        .ToDictionary(kv => kv.Key, kv => new[] { kv.Value });
      return ApiErrorResponse.BadRequest(result.Error ?? "Operación inválida.", fieldErrors);
    }
  }
}
