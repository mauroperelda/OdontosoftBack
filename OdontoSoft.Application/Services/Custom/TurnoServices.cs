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

    // Un sobreturno se agenda a propósito en un horario ya ocupado, así que
    // el conflicto de horario del profesional no debe bloquear el alta.
    var conflict = vm.EsSobreturno
      ? ServiceResult.Ok()
      : ValidarConflictoHorario(vm.ProfesionalId, vm.HoraInicio ?? DateTime.MinValue);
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

    var conflict = vm.EsSobreturno
      ? ServiceResult.Ok()
      : ValidarConflictoHorario(vm.ProfesionalId, vm.HoraInicio ?? DateTime.MinValue, excludeTurnoId: id);
    if (!conflict.IsSuccess) return UpsertResult.Fail(conflict.Error ?? "Conflicto de horario.", conflict.FieldErrors);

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

  public ServiceResult ValidarConflictoHorario(int profesionalId, DateTime horaInicio, int? excludeTurnoId = null)
  {
    var existente = _unitOfWork.TurnoRepository.GetByProfesionalByHoraInicio(profesionalId, horaInicio);
    if (existente == null) return ServiceResult.Ok();
    if (excludeTurnoId.HasValue && existente.Id == excludeTurnoId.Value) return ServiceResult.Ok();
    return ServiceResult.Fail(
        $"El profesional ya tiene un turno a las {horaInicio:HH:mm}.",
        new Dictionary<string, string>
        {
          ["HoraInicio"] = $"El profesional ya tiene un turno a las {horaInicio:HH:mm}."
        });
  }
}
