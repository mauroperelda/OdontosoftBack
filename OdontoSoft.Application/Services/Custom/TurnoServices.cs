using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using OdontoSoft.Contracts.Dtos;
using OdontoSoft.Application.Common;

using OdontoSoft.Application.Services.Base;

namespace OdontoSoft.Application.Services;

/// <summary>
/// Lógica de negocio de Turnos. Extraída de TurnoController.
/// Mantiene la validación de conflicto de horario que antes vivía en el
/// controller (líneas 88-97 de TurnoController.cs pre-Fase 4).
/// </summary>
public partial class TurnoServices
{
  public UpsertResult Create(TurnoDto vm)
  {
    if (vm.UbicacionId == 0) vm.UbicacionId = null;

    // Un profesional agenda para sí mismo (el front ni siquiera le muestra
    // el select), así que el back lo fuerza aunque el request mande otro id.
    if (!PuedeElegirProfesional())
    {
      var propio = GetProfesionalPropio();
      if (propio != null) vm.ProfesionalId = propio.Id;
    }

    // Sin estado explícito, el turno nace "Pendiente": lo confirma el
    // paciente respondiendo el recordatorio de WhatsApp.
    if (!vm.EstadoTurnoId.HasValue || vm.EstadoTurnoId == 0)
    {
      var pendiente = _unitOfWork.EstadoTurnoRepository.GetByNombre("Pendiente");
      if (pendiente != null) vm.EstadoTurnoId = pendiente.Id;
    }

    // Un sobreturno se agenda a propósito en un horario ya ocupado, así que
    // el conflicto de horario del profesional no debe bloquear el alta.
    var conflict = vm.EsSobreturno
      ? ServiceResult.Ok()
      : ValidarConflictoHorario(
          vm.ProfesionalId,
          vm.HoraInicio ?? DateTime.MinValue,
          vm.HoraFin,
          excludeTurnoId: null);
    if (!conflict.IsSuccess) return UpsertResult.Fail(conflict.Error ?? "Conflicto de horario.", conflict.FieldErrors);

    var turno = new Turno();
    vm.MapDtoToTurno(turno);
    _unitOfWork.TurnoRepository.Add(turno);
    _unitOfWork.Save();

    // Recordatorio de WhatsApp 24 h antes: sólo deja la fila en la outbox,
    // el envío real lo hace el worker en background.
    if (turno.EnviarRecordatorioWhatsApp)
      _notificacionTurnoServices.ProgramarRecordatorio(turno);

    return UpsertResult.Created(turno.Id);
  }

  public UpsertResult Update(int id, TurnoDto vm)
  {
    if (vm.UbicacionId == 0) vm.UbicacionId = null;

    var turno = _unitOfWork.TurnoRepository.GetByTurnoId(id);
    if (turno == null) return UpsertResult.Fail("Turno no encontrado.");

    // Un profesional sólo puede tocar sus propios turnos: no puede tocar los
    // de otro profesional y tampoco puede reasignar los suyos.
    if (!PuedeElegirProfesional())
    {
      var propio = GetProfesionalPropio();
      if (propio != null)
      {
        if (turno.ProfesionalId != propio.Id)
          return UpsertResult.Fail("Sólo podés modificar tus propios turnos.");
        vm.ProfesionalId = turno.ProfesionalId;
      }
    }

    var conflict = vm.EsSobreturno
      ? ServiceResult.Ok()
      : ValidarConflictoHorario(
          vm.ProfesionalId,
          vm.HoraInicio ?? DateTime.MinValue,
          vm.HoraFin,
          excludeTurnoId: id);
    if (!conflict.IsSuccess) return UpsertResult.Fail(conflict.Error ?? "Conflicto de horario.", conflict.FieldErrors);

    // El modal de turnos ya no ofrece los selects de tratamiento ni de
    // estado (el estado lo maneja la agenda: Pendiente → Confirmado /
    // Cancelado). Si el cliente no los manda, se conserva lo que ya tenía
    // el turno en lugar de dejarlo en null.
    if (!vm.EstadoTurnoId.HasValue || vm.EstadoTurnoId == 0)
      vm.EstadoTurnoId = turno.EstadoTurnoId;
    if (!vm.TratamientoId.HasValue || vm.TratamientoId == 0)
      vm.TratamientoId = turno.TratamientoId;

    vm.Id = id;
    vm.MapDtoToTurno(turno);
    _unitOfWork.TurnoRepository.Upsert(turno);
    _unitOfWork.Save();

    // Si se acaba de activar el recordatorio (o se reprograma el turno),
    // queda encolado para que el worker lo mande 24 h antes.
    if (turno.EnviarRecordatorioWhatsApp)
      _notificacionTurnoServices.ProgramarRecordatorio(turno);

    return UpsertResult.Created(turno.Id);
  }

  /// <summary>
  /// Un profesional agenda turnos **para sí mismo**: el rol "profesional" no
  /// puede asignar el turno a otro profesional. Sólo el administrador y la
  /// recepción (que atienden al paciente) pueden elegirlo.
  ///
  /// La regla se aplica en el back y no sólo en el front: el front esconde
  /// el select, pero un request hecho a mano podría mandar otro id.
  /// </summary>
  private bool PuedeElegirProfesional()
  {
    if (_authenticatedUser == null) return true;
    if (_authenticatedUser.IsAdministrator) return true;
    if (_authenticatedUser.HasRole(RoleCodes.ADMIN)) return true;
    if (_authenticatedUser.HasRole(RoleCodes.RECEPCIONISTA)) return true;
    return false;
  }

  /// <summary>
  /// El profesional vinculado al usuario logueado (columna
  /// `profesional.usuario_id`), o null si el usuario no tiene uno.
  /// </summary>
  private Profesional? GetProfesionalPropio()
  {
    if (_authenticatedUser == null || _authenticatedUser.Id <= 0) return null;
    return _unitOfWork.ProfesionalRepository.GetByUsuarioId(_authenticatedUser.Id);
  }

  /// <summary>
  /// Verifica que el profesional no tenga otro turno en ese rango horario.
  ///
  /// Se fija en el **solapamiento**, no sólo en la hora exacta de inicio:
  /// agendar un turno de 10:00 a 11:00 con otro de 10:30 a 11:30 del mismo
  /// profesional también es un conflicto (el paciente no puede estar en los
  /// dos lados a la vez).
  ///
  /// Un sobreturno (EsSobreturno) se saltea esta validación: es justamente
  /// para eso existe. En la agenda se muestra debajo del turno que ocupa.
  /// </summary>
  public ServiceResult ValidarConflictoHorario(
    int profesionalId,
    DateTime horaInicio,
    DateTime? horaFin = null,
    int? excludeTurnoId = null)
  {
    if (horaInicio == DateTime.MinValue) return ServiceResult.Ok();

    // Si no vino la hora de fin, se asume la duración por defecto (30').
    var fin = horaFin ?? horaInicio.AddMinutes(30);
    if (fin <= horaInicio) fin = horaInicio.AddMinutes(30);

    var existentes = _unitOfWork.TurnoRepository
      .GetByProfesionalEnFecha(profesionalId, horaInicio.Date) ?? new List<Turno>();

    foreach (var existente in existentes)
    {
      if (excludeTurnoId.HasValue && existente.Id == excludeTurnoId.Value) continue;

      var inicioExistente = existente.HoraInicio;
      var finExistente = existente.HoraFin > existente.HoraInicio
        ? existente.HoraFin
        : existente.HoraInicio.AddMinutes(30);

      // Se solapan si los rangos [inicio, fin) se tocan.
      var seSolapan = horaInicio < finExistente && inicioExistente < fin;
      if (!seSolapan) continue;

      var mensaje = existente.HoraFin > existente.HoraInicio
        ? $"El profesional ya tiene un turno de {inicioExistente:HH:mm} a {finExistente:HH:mm} en ese horario."
        : $"El profesional ya tiene un turno a las {inicioExistente:HH:mm}.";

      return ServiceResult.Fail(
        mensaje,
        new Dictionary<string, string>
        {
          ["HoraInicio"] = mensaje
        });
    }

    return ServiceResult.Ok();
  }
}
