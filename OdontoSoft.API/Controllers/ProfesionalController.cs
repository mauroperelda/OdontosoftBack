using AutoMapper;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using OdontoSoft.Infrastructure.Http;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using OdontoSoft.Contracts.Dtos;

namespace OdontoSoft.API.Controllers
{
  [ApiController]
  [Authorize]
  [Route("api/[controller]")]
  public class ProfesionalController : ControllerBase
  {
    private readonly IUnitOfWork _unitOfWork;
    private readonly IMapper _mapper;

    public ProfesionalController(IUnitOfWork unitOfWork, IMapper mapper)
    {
      _unitOfWork = unitOfWork;
      _mapper = mapper;
    }

    // GET api/profesional
    [HttpGet("GetAll")]
    public ActionResult<IEnumerable<ProfesionalDto>> GetAll()
    {
      var profesionales = _unitOfWork.ProfesionalRepository.GetAllEnabled().ToList();
      return Ok(_mapper.Map<List<ProfesionalDto>>(profesionales));
    }

    // GET api/profesional/5
    [HttpGet("GetById/{id}")]
    public ActionResult<ProfesionalDto> GetById(int id)
    {
      var profesional = _unitOfWork.ProfesionalRepository.GetById(id);
      if (profesional == null) return ApiErrorResponse.NotFound("Profesional no encontrado.");
      return Ok(_mapper.Map<ProfesionalDto>(profesional));
    }

    // GET api/profesional/by-usuario/12
    // Devuelve el profesional vinculado al usuario de la base de identidad.
    // 404 si ese usuario todavía no tiene un profesional asociado.
    [HttpGet("by-usuario/{usuarioId:int}")]
    public ActionResult<ProfesionalDto> GetByUsuarioId(int usuarioId)
    {
      var profesional = _unitOfWork.ProfesionalRepository.GetByUsuarioId(usuarioId);
      if (profesional == null)
        return ApiErrorResponse.NotFound("El usuario no tiene un profesional asociado.");
      return Ok(_mapper.Map<ProfesionalDto>(profesional));
    }

    // POST api/profesional/DesdeUsuario
    // Crea (o actualiza) el profesional vinculado a un usuario de la base de
    // identidad. Es idempotente: si ya existe un profesional para ese
    // UsuarioId lo actualiza en vez de duplicarlo, así el front puede
    // reintentar sin consequences.
    [HttpPost("DesdeUsuario")]
    public ActionResult<ProfesionalDto> DesdeUsuario([FromBody] ProfesionalDto vm)
    {
      if (vm.UsuarioId == null || vm.UsuarioId.Value <= 0)
      {
        return ApiErrorResponse.BadRequest(
          "El UsuarioId es obligatorio para vincular un profesional con un usuario.");
      }

      var existente = _unitOfWork.ProfesionalRepository.GetByUsuarioId(vm.UsuarioId.Value);

      if (existente != null)
      {
        // El id lo manda la fila existente, no el body: sin esto el mapper
        // pisaría la PK con 0 y EF la tomaría como una entidad nueva.
        vm.Id = existente.Id;

        // El mapper pisa TODOS los campos, incluso los que el cliente no
        // mandó. Estos cuatro los maneja el form de profesionales, no el de
        // usuarios, así que se preservan: sincronizar la cuenta con el
        // profesional no debe borrar el domicilio.
        var domicilio = existente.Domicilio;
        var provinciaId = existente.ProvinciaId;
        var localidadId = existente.LocalidadId;
        var fechaNacimiento = existente.FechaNacimiento;

        _mapper.Map(vm, existente);

        existente.Domicilio = vm.DomicilioCalle ?? domicilio;
        existente.ProvinciaId = vm.ProvinciaId ?? provinciaId;
        existente.LocalidadId = vm.LocalidadId ?? localidadId;
        existente.FechaNacimiento = vm.FechaNacimiento ?? fechaNacimiento;
        existente.UsuarioId = vm.UsuarioId;

        _unitOfWork.ProfesionalRepository.Upsert(existente);
        _unitOfWork.Save();
        return Ok(_mapper.Map<ProfesionalDto>(existente));
      }

      // Alta nueva: el id lo genera la base. Si el body trae un Id, lo
      // pisamos a 0 para no intentar un INSERT con PK explícita.
      vm.Id = 0;
      var profesional = _mapper.Map<Profesional>(vm);
      _unitOfWork.ProfesionalRepository.Add(profesional);
      _unitOfWork.Save();
      return CreatedAtAction(
        nameof(GetById),
        new { id = profesional.Id },
        _mapper.Map<ProfesionalDto>(profesional));
    }

    // DELETE api/profesional/by-usuario/12
    // Desvincula el usuario del profesional. El profesional NO se borra: la
    // persona sigue siendo profesional (tiene turnos, presupuestos) y sólo
    // pierde el acceso a la aplicación.
    [HttpDelete("by-usuario/{usuarioId:int}")]
    public IActionResult DesvincularUsuario(int usuarioId)
    {
      var profesional = _unitOfWork.ProfesionalRepository.GetByUsuarioId(usuarioId);
      if (profesional == null) return NoContent();

      profesional.UsuarioId = null;
      _unitOfWork.ProfesionalRepository.Upsert(profesional);
      _unitOfWork.Save();
      return NoContent();
    }

    // POST api/profesional
    // Validación de shape delegada a ProfesionalDtoValidator (FluentValidation).
    [HttpPost("Create")]
    public ActionResult<ProfesionalDto> Create([FromBody] ProfesionalDto vm)
    {
      // La columna usuario_id tiene un índice único: si el usuario ya está
      // vinculado a otro profesional, avisamos con un 409 en vez de dejar que
      // reviente el índice como un 500.
      if (vm.UsuarioId.HasValue && vm.UsuarioId.Value > 0
          && _unitOfWork.ProfesionalRepository.GetByUsuarioId(vm.UsuarioId.Value) != null)
      {
        return ApiErrorResponse.Conflict(
          "Ese usuario ya está vinculado a otro profesional.");
      }

      var profesional = _mapper.Map<Profesional>(vm);
      _unitOfWork.ProfesionalRepository.Add(profesional);
      _unitOfWork.Save();
      return CreatedAtAction(nameof(GetById), new { id = profesional.Id }, _mapper.Map<ProfesionalDto>(profesional));
    }

    // PUT api/profesional/5
    [HttpPut("Update/{id}")]
    public ActionResult<ProfesionalDto> Update(int id, [FromBody] ProfesionalDto vm)
    {
      var profesional = _unitOfWork.ProfesionalRepository.GetById(id);
      if (profesional == null) return ApiErrorResponse.NotFound("Profesional no encontrado.");

      vm.Id = id;
      // El vínculo con el usuario de identidad se gestiona en
      // /DesdeUsuario y /by-usuario. Si el body no lo trae, se conserva
      // el actual en vez de dejar al profesional desvinculado.
      var usuarioIdActual = profesional.UsuarioId;
      _mapper.Map(vm, profesional);
      profesional.UsuarioId = vm.UsuarioId ?? usuarioIdActual;
      _unitOfWork.ProfesionalRepository.Upsert(profesional);
      _unitOfWork.Save();
      return Ok(_mapper.Map<ProfesionalDto>(profesional));
    }

    // DELETE api/profesional/5
    [HttpDelete("Delete/{id}")]
    public IActionResult Delete(int id)
    {
      _unitOfWork.ProfesionalRepository.Delete(id);
      _unitOfWork.Save();
      return NoContent();
    }
  }
}

