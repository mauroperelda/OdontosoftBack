using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
//using MedveCore.Entities.Base;
using Mauro.Entities.Base;
using Mauro.RepositoryPattern.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.Extensions.Logging;
using OdontoSoft.Application.Abstractions;
using OdontoSoft.Domain.Models;
using OdontoSoft.Infrastructure.DAL.Generic;

namespace OdontoSoft.Infrastructure.DAL
{
  public partial class OdontosoftContext : DbContext
  {
    protected readonly ILogger _logger;
    private readonly ICurrentUser _authenticatedUser;

    public OdontosoftContext(DbContextOptions<OdontosoftContext> options, ILogger<OdontosoftContext> logger, ICurrentUser authenticatedUser)
        : base(options)
    {
      _logger = logger;
      _authenticatedUser = authenticatedUser;
    }

    protected override void OnConfiguring(DbContextOptionsBuilder optionsBuilder)
    {

    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
      // NOTA: UseSnakeCaseNamingConvention() se aplica en AddDbContext (sobre el
      // DbContextOptionsBuilder) en Program.cs. No se puede llamar desde OnModelCreating
      // porque opera sobre el Model ANTES de que se construya.

      foreach (var relationship in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
      {
        relationship.DeleteBehavior = DeleteBehavior.Restrict;
      }
      // ANTES habÃ­a: modelBuilder.RemovePluralizingTableNameConvention();
      // Esa extension hace SetTableName(entity.DisplayName()) que escribe el nombre en
      // PascalCase y PISA la convenciÃ³n snake_case. Con Npgsql queremos snake_case
      // (PostgreSQL es case-insensitive por default, lo que rompe la consistencia
      // con los FKs generados). Si en el futuro hace falta, escribir una versiÃ³n
      // snake_case-aware: SetTableName(SnakeCase(entity.DisplayName())).
      modelBuilder.Seed();

      // Un profesional puede estar vinculado como máximo a un usuario de la
      // base de identidad. El índice es único sobre una columna nullable:
      // en PostgreSQL eso permite N profesionales sin usuario (usuario_id
      // NULL) y a la vez impide que dos profesionales apunten al mismo login.
      modelBuilder.Entity<Profesional>()
        .HasIndex(x => x.UsuarioId)
        .IsUnique()
        .HasDatabaseName("ux_profesional_usuario_id");

      // Los avisos de WhatsApp (outbox) cuelgan del turno y del paciente.
      // Con el Restrict global, borrar un turno que tenga un recordatorio
      // programado falla por FK: los avisos se borran en cascada con el
      // turno (o con el paciente) al que pertenecen.
      modelBuilder.Entity<NotificacionTurno>()
        .HasOne(n => n.Turno)
        .WithMany(t => t.Notificaciones)
        .HasForeignKey(n => n.TurnoId)
        .OnDelete(DeleteBehavior.Cascade);

      modelBuilder.Entity<NotificacionTurno>()
        .HasOne(n => n.Paciente)
        .WithMany()
        .HasForeignKey(n => n.PacienteId)
        .OnDelete(DeleteBehavior.Cascade);

      // Las grillas de la anamnesis (antecedentes médicos, otros antecedentes,
      // síntomas, examen clínico) se guardan como jsonb: una columna por
      // grilla en vez de 40 columnas booleanas.
      //
      // Dictionary implementa IEnumerable, así que por convención EF los
      // interpreta como navegaciones y el model falla al armarse. Hay que
      // declararlos explícitamente como propiedades escalares.
      //
      // Además, el tipo Dictionary no lo mapea ningún provider por defecto
      // (Npgsql necesita el opt-in de json dinámico y el provider InMemory
      // de los tests no lo soporta), así que se serializa a JSON con un
      // value converter. La columna sigue siendo jsonb.
      ConfigurarGrilla(modelBuilder.Entity<HistoriaClinica>().Property(x => x.AntecedentesMedicosGrid));
      ConfigurarGrilla(modelBuilder.Entity<HistoriaClinica>().Property(x => x.OtrosAntecedentesRespuestas));
      ConfigurarGrilla(modelBuilder.Entity<HistoriaClinica>().Property(x => x.Sintomas));
      ConfigurarGrilla(modelBuilder.Entity<HistoriaClinica>().Property(x => x.Dificultad));
      ConfigurarGrilla(modelBuilder.Entity<HistoriaClinica>().Property(x => x.Anormalidad));
      ConfigurarGrilla(modelBuilder.Entity<HistoriaClinica>().Property(x => x.Lesiones));

      base.OnModelCreating(modelBuilder);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
      try
      {
        ApplyAudit();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "Error en SaveChangesAsync");
        throw;
      }
    }

    public override int SaveChanges()
    {
      try
      {
        ApplyAudit();
        return base.SaveChanges();
      }
      catch (Exception ex)
      {
        _logger.LogError(ex, "Error en SaveChanges");
        throw;
      }
    }

    /// <summary>
    /// Setea los datos de auditorÃ­a (CreatedDate/UpdatedDate/CreatedUserId/UpdatedUserId)
    /// en todas las entidades IAuditable que estÃ¡n en el ChangeTracker.
    /// Llamado por SaveChanges() y SaveChangesAsync() para garantizar consistencia.
    /// </summary>
    private void ApplyAudit()
    {
      var changeSet = ChangeTracker.Entries<IAuditable>().ToList();
      if (changeSet.Count == 0) return;

      int userId = _authenticatedUser.Id;
      string userName = _authenticatedUser.UserName ?? string.Empty;
      DateTime auditDate = DateTime.Now;

      foreach (var dbEntityEntry in changeSet)
      {
        switch (((IObjectState)dbEntityEntry.Entity).ObjectState)
        {
          case ObjectState.Added:
            dbEntityEntry.Entity.SetInsertAuditData(userId, userName, auditDate);
            break;
          case ObjectState.Modified:
            dbEntityEntry.Entity.SetUpdateAuditData(userId, userName, auditDate);
            break;
        }
      }
    }
    partial void OnModelCreatingPartial(ModelBuilder modelBuilder);

    // ── Grillas de la anamnesis (jsonb) ─────────────────────────
    // Serializa un Dictionary<string, bool?> a JSON para persistirlo en una
    // columna jsonb. El comparer hace que EF detecte los cambios del
    // dictionary (son mutables: si no, no los ve).
    private static readonly JsonSerializerOptions GrillaJson = new JsonSerializerOptions();

    private static readonly ValueComparer<Dictionary<string, bool?>> GrillaComparer =
      new ValueComparer<Dictionary<string, bool?>>(
        (a, b) => a != null && b != null && a.Count == b.Count
          && a.All(kv => b.ContainsKey(kv.Key) && b[kv.Key] == kv.Value),
        a => a == null
          ? 0
          : a.Aggregate(17, (h, kv) => HashCode.Combine(h, kv.Key.GetHashCode(), kv.Value.GetHashCode())),
        a => a == null ? new Dictionary<string, bool?>() : new Dictionary<string, bool?>(a));

    private static void ConfigurarGrilla(
      PropertyBuilder<Dictionary<string, bool?>> property)
    {
      property
        .HasConversion<string?>(
          v => JsonSerializer.Serialize(v, GrillaJson),
          v => string.IsNullOrWhiteSpace(v)
            ? new Dictionary<string, bool?>()
            : JsonSerializer.Deserialize<Dictionary<string, bool?>>(v, GrillaJson)
              ?? new Dictionary<string, bool?>(),
          GrillaComparer)
        .HasColumnType("jsonb");
    }
  }
}
