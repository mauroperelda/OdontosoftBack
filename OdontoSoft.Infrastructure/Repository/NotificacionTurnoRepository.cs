using Microsoft.EntityFrameworkCore;
using OdontoSoft.Application.Abstractions.Persistence;
using OdontoSoft.Domain.Models;
using System;
using System.Collections.Generic;
using System.Linq;

namespace OdontoSoft.Infrastructure.Repository
{
  public partial class NotificacionTurnoRepository : GenericRepository<NotificacionTurno>, INotificacionTurnoRepository
  {
    public IQueryable<NotificacionTurno> GetByTurnoId(int turnoId)
    {
      return All()
        .Include(x => x.Paciente)
        .Where(x => x.TurnoId == turnoId)
        .OrderByDescending(x => x.Id);
    }

    /// <summary>
    /// Notificaciones pendientes cuya fecha de envío ya pasó: son las que
    /// el worker tiene que despachar. Límite de 50 por tanda para no
    /// saturar la API de Meta de una sola vez.
    /// </summary>
    public List<NotificacionTurno> GetPendientesVencidos(DateTime ahora)
    {
      return All()
        .Include(x => x.Turno)
        .ThenInclude(t => t!.Paciente)
        .Where(x => x.Estado == "Pendiente" && x.FechaProgramada <= ahora)
        .OrderBy(x => x.FechaProgramada)
        .Take(50)
        .ToList();
    }

    public NotificacionTurno? GetPendientePorTurno(int turnoId, string tipo)
    {
      return All()
        .FirstOrDefault(x => x.TurnoId == turnoId && x.Tipo == tipo && x.Estado == "Pendiente");
    }
  }
}
