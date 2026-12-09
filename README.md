# OdontoSoft — Backend (.NET)

> Solución backend para la gestión integral de un consultorio odontológico: historia clínica, turnos, presupuestos, pagos, odontograma, periodontograma e imágenes del paciente, con autenticación JWT, autorización por roles/permisos (RBAC) y arquitectura en capas sobre .NET 10.

> **Repos relacionados**
>
> - **Frontend:** [`odontosoft-front`](https://github.com/mauroperelda/odontosoft) — SPA React + Vite que consume la `OdontoSoft.API` vía JWT.
> - **API de identidad (sister-repo):** [`ApiGetToken`](https://github.com/mauroperelda/ApiGetToken) — emite y valida los tokens JWT con BCrypt + RBAC.
>
> Las dos APIs del backend (`OdontoSoft.API` y `ApiGetToken`) comparten la misma `Jwt:Key` / `Jwt:Issuer` / `Jwt:Audience`, por lo que un token emitido por la API de identidad es aceptado por la API de negocio sin re-login.

---

## 1. Resumen

- **Dominio**: software de gestión para clínica odontológica (pacientes, profesionales, turnos, tratamientos, presupuestos, pagos, historia clínica, odontograma y periodontograma).
- **Stack**: **C# / .NET 10**, **ASP.NET Core Web API**, **ASP.NET Core MVC (Razor)**, **Entity Framework Core 10** sobre **PostgreSQL** (Npgsql + snake_case naming).
- **Arquitectura**: monorepo en capas con **Repository + Unit of Work**, **DTOs / ViewModels**, **servicios de dominio** con `ServiceResult` pattern, **API REST desacoplada** consumida por el front React y un **panel admin MVC Razor** (DevExtreme) corriendo standalone como legacy.
- **Seguridad**: hashing de contraseñas con **BCrypt** (workFactor 11) en `ApiGetToken`, **JWT Bearer** con clave HMAC-SHA256, validación de `Issuer`/`Audience`/`Lifetime`, claims de identidad + roles + permisos efectivos firmados dentro del token, y **soft-delete + auditoría** (created/updated, user, fecha) en todas las entidades de negocio.
- **Observabilidad**: logging estructurado con **Serilog** (formato `CompactJsonFormatter` en consola), **health checks** en `/health/live` y `/health/ready` (incluye ping a PostgreSQL), **rate limiting** nativo por IP, **CORS** por lista blanca desde configuración.

---

## 2. Arquitectura

La solución está organizada como **dos repositorios independientes** que comparten la misma autoridad de identidad:

```
OdontosoftBack/                 ← este repositorio (.NET 10)
├── OdontoSoft.API/             ← Web API REST (net10.0) — backend principal
├── OdontoSoft.Web/             ← App MVC Razor (net10.0) — panel admin legacy
├── OdontoSoft.Data/            ← EF Core, DbContext, Repositorios, UoW, Auth helpers
├── OdontoSoft.Entities/        ← Modelos de dominio + ViewModels + BaseEntity
└── OdontoSoft.Services/        ← Servicios de dominio (lógica de negocio)

ApiGetToken/                    ← repositorio hermano (.NET 10) — identidad + RBAC
├── Controllers/                ← AuthController, AccountController, Usuarios/Roles/Permisos
├── DATA/                       ← ManagerOdontosoftContext (EF Core)
├── Models/                     ← User, Rol, Permiso, UsuarioRol, RolPermiso
├── Helpers/Authentication/     ← AuthenticateUser, UserCreator (BCrypt)
├── Helpers/GenerateToken/      ← GenerateToken (JWT con claims + RBAC)
└── Migrations/                 ← EF Core migrations (incluye AddRBAC)
```

### Diagrama lógico

```
┌──────────────────────┐        ┌──────────────────────┐
│  OdontoSoft.Web      │        │  odontosoft-front    │
│  (MVC Razor,         │        │  (React + Vite, SPA) │
│   DevExtreme UI)     │        │                      │
└──────────┬───────────┘        └──────────┬───────────┘
           │ cookie auth                    │ JWT Bearer
           ▼                                ▼
┌──────────────────────┐        ┌──────────────────────┐
│  OdontoSoft.API      │ ◄────  │  ApiGetToken         │
│  (REST, [Authorize]) │  JWT   │  /api/Account/Login  │
│  Controllers +       │  share │  /api/Auth/Me        │
│  Services + UoW      │        │                      │
└──────────┬───────────┘        └──────────┬───────────┘
           │ EF Core                       │ EF Core
           ▼                               ▼
   ┌───────────────┐                ┌─────────────────┐
   │  PostgreSQL   │                │  PostgreSQL     │
   │   odontosoft  │                │ MANAGER_ODONTOSOFT│
   └───────────────┘                └─────────────────┘
```

> **Nota de Fase 4**: `OdontoSoft.API` ya **no** tiene `ProjectReference` a `OdontoSoft.Web`. La clase `AuthenticatedUser` (que vive en `OdontoSoft.Data/Authentication/`) es la única dependencia compartida. Web corre standalone, ver [`OdontoSoft.Web/README.md`](OdontoSoft.Web/README.md).

### Patrones aplicados

- **Layered architecture**: Controllers → Services → Repositories (UoW) → DbContext → DB.
- **ServiceResult pattern**: los services devuelven `ServiceResult` / `UpsertResult<T>` (con `IsSuccess`, `Error`, `FieldErrors`); los controllers los traducen a `IActionResult` con códigos HTTP apropiados.
- **Repository genérico + Unit of Work** (`IGenericRepository<T>`, `IUnitOfWork`) — las transacciones se confirman con `UnitOfWork.Save()`.
- **DTOs / ViewModels separados de entidades** (`PacienteViewModel`, `LoginUserRequest/Response`) para no exponer el modelo de EF.
- **Soft-delete + auditoría automática** vía `AuditedEntity` y `SaveChanges()`/`SaveChangesAsync()` override que setea `CreatedDate/UpdatedDate/CreatedUserId/UpdatedUserId/Disabled` desde `IAuthenticatedUser` (resuelto por el JWT).
- **Inversión de dependencias** vía `Microsoft.Extensions.DependencyInjection` (`AddScoped`/`AddTransient`).

---

## 3. Stack tecnológico

| Capa           | Tecnología                                                                                                       |
| -------------- | ---------------------------------------------------------------------------------------------------------------- |
| Lenguaje       | **C# 13 / .NET 10** (todos los proyectos alineados)                                                              |
| Backend API    | **ASP.NET Core 10 Web API**, controllers, `[Authorize]`, middleware custom, Rate Limiting nativo                |
| Frontend admin | **ASP.NET Core 10 MVC** (Razor), `AddRazorRuntimeCompilation`, jQuery, **DevExtreme** 24.2                       |
| ORM            | **Entity Framework Core 10** con `Npgsql.EntityFrameworkCore.PostgreSQL 10.x` y `EFCore.NamingConventions 10.x` |
| Migrations     | **EF Core Migrations** (`Add-Migration`, `Update-Database`)                                                      |
| Autenticación  | **JWT Bearer** (`Microsoft.AspNetCore.Authentication.JwtBearer`, `Microsoft.IdentityModel.Tokens`)               |
| Hashing        | **BCrypt.Net-Next** (workFactor 11) — en `ApiGetToken`                                                           |
| Validación     | **FluentValidation 11** + `InvalidModelStateResponseFactory` custom (errores en español)                         |
| Mapping        | **AutoMapper 16.1.1** (en MVC y API)                                                                            |
| Documentación  | **Swashbuckle / Swagger UI** (`Swashbuckle.AspNetCore`)                                                           |
| Logging        | **Serilog.AspNetCore 9** + `Serilog.Formatting.Compact` (JSON estructurado en consola)                           |
| Health checks  | **AspNetCore.HealthChecks.NpgSql** (`/health/live`, `/health/ready`)                                             |
| Base de datos  | **PostgreSQL** (Npgsql provider)                                                                                 |
| Otros          | `FluentValidation.DependencyInjectionExtensions`, `DevExtreme.AspNet.Data 5.1.0`, jQuery Validation              |

---

## 4. Sistema de login / autenticación

La autenticación está centralizada en la API hermana **`ApiGetToken`** y se consume desde el panel MVC (vía cookie re-emitido) y desde la **`OdontoSoft.API`** (vía JWT Bearer). **Ambas APIs comparten exactamente la misma `Jwt:Key` / `Jwt:Issuer` / `Jwt:Audience`**, por lo que un token emitido por `ApiGetToken` es aceptado por `OdontoSoft.API` sin re-login.

### 4.1. Hashing de contraseñas — BCrypt

- Algoritmo: **BCrypt** con `workFactor = 11` (cada hash es único por su salt aleatorio).
- Implementación: `BCrypt.Net.BCrypt.HashPassword(plain, workFactor: 11)` y `BCrypt.Net.BCrypt.Verify(plain, hash)`.
- **Migración lazy de contraseñas legadas**: si el campo `Password` no comienza con `$2…$` (formato BCrypt), se compara en plano una sola vez; si coincide, se re-hashea con BCrypt y se persiste, de modo que el próximo login ya entra por la ruta BCrypt.

### 4.2. Flujo de login

```
[POST /api/Account/Login] { username, password }
   │
   ▼
AuthenticateUser.Authenticate()
   • Normaliza username/email a minúsculas (case-insensitive)
   • Busca User donde (Username == id || Email == id) AND !Disabled
   • VerifyAndMigratePassword()  →  BCrypt.Verify (o upgrade + persist)
   • Chequea Activated = true
   │
   ▼
GenerateToken.Generate(user)
   • Claims: Name, Nombre, Apellido, Email, Id
   • Claims legacy: administrator, superuser
   • Claims RBAC:  Rol = <código>, Permiso = <código>   (desde DB, 1 query)
   • Firma:  HS256, Issuer, Audience, expira en 8 h
   │
   ▼
200 OK { result: true, message: "OK", token, userData }
```

### 4.3. Validación de tokens en `OdontoSoft.API`

```csharp
.AddJwtBearer(options => {
    options.TokenValidationParameters = new TokenValidationParameters {
        ValidateIssuer = true, ValidateAudience = true,
        ValidateLifetime = true, ValidateIssuerSigningKey = true,
        ValidIssuer   = jwtIssuer,
        ValidAudience = jwtAudience,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey)),
        ClockSkew = TimeSpan.FromSeconds(30)   // tolerar NTP drift
    };
});
```

Cada controller de la API lleva `[Authorize]` y obtiene la identidad vía `IAuthenticatedUser` (que se construye a partir de los claims del JWT, no de la cookie de sesión).

### 4.4. Endpoints de identidad (viven en `ApiGetToken`)

| Método              | Ruta                    | Auth | Descripción                                                                  |
| ------------------- | ----------------------- | ---- | ---------------------------------------------------------------------------- |
| POST                | `/api/Account/Login`    | —    | Autentica con `username + password`, devuelve JWT + datos del usuario.       |
| POST                | `/api/Account/Register` | —    | Registro self-service (ignora `RolIds` por seguridad).                       |
| GET                 | `/api/Auth/Me`          | JWT  | Devuelve el usuario actual con roles y permisos efectivos (re-leídos de DB). |
| GET/POST/PUT/DELETE | `/api/Usuarios`         | JWT  | CRUD administrativo de usuarios + asignación de roles.                       |
| GET/POST/PUT/DELETE | `/api/Roles`            | JWT  | CRUD de roles + asignación de permisos.                                      |
| GET/POST/PUT/DELETE | `/api/Permisos`         | JWT  | CRUD de permisos.                                                            |

### 4.5. Panel MVC (login por cookie)

`OdontoSoft.Web` (proyecto Razor) consume `ApiGetToken` por HTTP desde `AccountService`, valida el JWT recibido y emite una **cookie de autenticación propia** (`OdontoSoftCookie`, `CookieAuthentication`) con `ExpireTimeSpan = 8 h` y `SlidingExpiration = true`. Esto permite que el MVC siga funcionando como una app clásica de servidor con `Authorize` y `LoginPath = /Account/Login`.

---

## 5. Sistema RBAC (Roles y Permisos)

Modelo N:M clásico, **persistente en la base de identidad `MANAGER_ODONTOSOFT`** (PostgreSQL):

```
┌────────────┐   ┌──────────────┐   ┌────────────┐
│   User     │──►│  UsuarioRol  │◄──│   Rol      │
└────────────┘   └──────┬───────┘   └─────┬──────┘
                        │                 │
                        │   ┌─────────────┴──────┐
                        └──►│   RolPermiso        │◄──┐
                            └─────────────┬──────┘   │
                                          ▼          │
                                      ┌──────────┐   │
                                      │ Permiso  │───┘
                                      └──────────┘
```

- **`Permiso`** = unidad mínima de autorización. Tiene `Codigo` único, `Modulo`, `Nombre`, `Descripcion`, `Disabled` (soft-delete).
- **`Rol`** = agrupación de permisos. Tiene `Codigo` único, `Nombre`, `Descripcion`, `Disabled`.
- **`RolPermiso`** = join N:M con PK compuesta `(RolId, PermisoId)`, `OnDelete(Cascade)`.
- **`UsuarioRol`** = join N:M con PK compuesta `(UsuarioId, RolId)`, `OnDelete(Cascade)`.

### Cómo se resuelven los permisos

En `GenerateToken.Generate()` se hace **una sola query** que cruza `UsuarioRol → Rol → RolPermiso → Permiso` filtrando `Disabled` en ambos lados, y se inyectan como **claims**:

```csharp
claims.Add(new Claim("Rol",     rol.Codigo));     // 1 claim por rol
claims.Add(new Claim("Permiso", permiso.Codigo)); // 1 claim por permiso
```

Así, el backend principal (`OdontoSoft.API`) puede autorizar sin volver a la DB:

```csharp
User.HasClaim("Permiso", "Paciente.Crear")
User.HasClaim("Rol",     "admin")
```

> **Trade-off documentado**: si cambian los permisos/roles del usuario, debe volver a loguearse para que el JWT refleje los nuevos claims (los tokens ya emitidos no se invalidan).

---

## 6. Capa de datos

### 6.1. DbContexts

| DbContext                  | Base de datos             | Provider                                | Propósito                                         |
| -------------------------- | ------------------------- | --------------------------------------- | ------------------------------------------------- |
| `OdontosoftContext`        | `odontosoft`              | `Npgsql.EntityFrameworkCore.PostgreSQL` | Modelo de negocio: pacientes, turnos, pagos, etc. |
| `ManagerOdontosoftContext` | `MANAGER_ODONTOSOFT`      | `Npgsql.EntityFrameworkCore.PostgreSQL` | Identidad + RBAC: User, Rol, Permiso, joins       |

> **Migración reciente (Fase 1.1)**: la base de negocio se cambió de **SQL Server** a **PostgreSQL** con snake_case naming convention (`Paciente` → tabla `paciente`, `CreatedUserId` → columna `created_user_id`).

### 6.2. Unit of Work + Repository genérico

```csharp
public class UnitOfWork : IUnitOfWork, IDisposable {
    private readonly OdontosoftContext _context;
    public IStoredProcedureRepository StoredProcedureRepository { get; }
    public int  Save()                => _context.SaveChanges();
    public Task SaveAsync(CancellationToken ct = default)  => _context.SaveChangesAsync(ct);
    public IQueryable<BaseEntity> GetAll(Type type) { /* reflexión */ }
}
```

Cada entidad de negocio tiene su `I…Repository : IGenericRepository<T>` (ej. `IPacienteRepository`, `ITurnoRepository`, `IPresupuestoRepository`). `IGenericRepository<T>` expone:

```csharp
IQueryable<T> All();
IQueryable<T> GetAllEnabled();        // excluye Disabled
T GetById(int id);
T GetByIdAsNoTracking(int id);
bool Add(T entity);
Task<bool> Delete(int id);
bool Upsert(T entity);
bool ValidateBeforeSave(T entity);
```

`StoredProcedureRepository` queda en el código pero la base actual es PostgreSQL — no se usa en los servicios poblados. Será removido en una fase futura.

### 6.3. Auditoría automática

`OdontosoftContext.SaveChanges()` y `SaveChangesAsync()` recorren las entidades `IAuditable` y, según su `ObjectState` (Added/Modified), llaman a `SetInsertAuditData` o `SetUpdateAuditData`, completando:

- `CreatedDate / CreatedUserId / CreatedUserName`
- `UpdatedDate / UpdatedUserId / UpdatedUserName`
- `Disabled` (soft-delete lógico)

Los datos del usuario que audita se obtienen de `IAuthenticatedUser`, que en `OdontoSoft.API` está conectado al **claim `Id` del JWT** y en `OdontoSoft.Web` a la cookie de sesión.

### 6.4. Convenciones de modelo

- Herencia: `Entity` → `AuditedEntity` → entidades concretas (`Paciente`, `Turno`, `Presupuesto`, etc.).
- **Snake_case naming** vía `EFCore.NamingConventions` (PostgreSQL es case-sensitive con quoted identifiers; snake_case evita quoted identifiers en queries raw).
- Todas las FKs usan `DeleteBehavior.Restrict` por defecto (override global en `OnModelCreating`).
- Columnas `datetime` configuradas explícitamente; longitudes máximas en strings.
- Índices únicos: `User.Username` (implícito), `User.Email`, `Rol.Codigo`, `Permiso.Codigo`, `RolPermiso(RolId, PermisoId)`, `UsuarioRol(UsuarioId, RolId)`.
- Migrations versionadas en `ApiGetToken\Migrations\` y `OdontoSoft.Data\Migrations\`.
- **Grillas jsonb**: las grillas de la anamnesis (`Dictionary<string, bool?>`) se
  persisten en columnas `jsonb` con un **value converter** (serializa a JSON).
  Sin el converter EF no las mapea: `Dictionary` implementa `IEnumerable`, así
  que por convención se interpretan como navegaciones, y además ningún
  provider lo soporta nativamente (Npgsql exige el opt-in de json dinámico y
  el provider InMemory de los tests no lo soporta).

### 6.5. Modelo de dominio (entidades principales)

`Paciente`, `Profesional`, `Localidad`, `Provincia`, `ObraSocial`, `Tratamiento`, `TratamientoPrecio`, `Ubicacion`, `Turno`, `EstadoTurno`, `FichaTratamiento`, `OdontogramaPieza`, `Periodontograma`, `PeriodontogramaPieza`, `HistoriaClinica`, `Presupuesto`, `PresupuestoDetalle`, `Pago`, `ImagenPaciente`.

`ObraSocial` es el catálogo de obras sociales: `Paciente` la referencia por
`ObraSocialId` (FK nullable, `DeleteBehavior.Restrict`) y además guarda el
nombre desnormalizado en `ObraSocialNombre`, para poder mostrarlo sin
depender de un `Include` de la navegación y para soportar la carga manual(una obra social que el usuario escribe y no existe en el catálogo). El
flag `TieneObraSocial` del paciente indica si tiene o no.

`HistoriaClinica` guarda la anamnesis. Además de los 4 textos libres
(`Alergias`, `Medicamentos`, `AntecedentesMedicos`, `Observaciones`), tiene
las grillas del formulario:

| Columna                          | Tipo   | Contenido                                                        |
| -------------------------------- | ------ | ---------------------------------------------------------------- |
| `antecedentes_medicos_grid`     | jsonb  | grilla de 24 antecedentes (key → marcado)                        |
| `interrogatorio_completo`       | bool   | se repasó la grilla entera con el paciente                      |
| `otros_antecedentes_respuestas` | jsonb  | 6 preguntas sí/no                                                |
| `sintomas`                       | jsonb  | dolor, sangrado de encías, pus                                   |
| `dificultad`                     | jsonb  | hablar / masticar / abrir la boca / tragar                       |
| `anormalidad`                    | jsonb  | labios, lengua, paladar, piso de la boca, carrillos              |
| `lesiones`                       | jsonb  | manchas, abultamientos, ulceraciones, ampollas                   |
| `firma_base64` / `firma_fecha`  | text   | firma del paciente (PNG en base64) y fecha                       |

En las grillas la **key ausente = "sin consignar"**; `true` = Sí / marcado y
`false` = No.

---

## 7. Endpoints principales de la API de negocio (`OdontoSoft.API`)

Todos los controllers están bajo `[Authorize]` y exponen operaciones CRUD + endpoints de consulta específicos:

| Controller                                               | Ruta base                         | Endpoints                                                                                                              |
| -------------------------------------------------------- | --------------------------------- | ---------------------------------------------------------------------------------------------------------------------- |
| `PacienteController`                                     | `/api/paciente`                   | `GetAll` (paginado), `GetById/{id}`, `Create`, `Update/{id}`, `Delete/{id}`, `GetAllByNombreDni`, `GetNombreById/{id}` |
| `ProfesionalController`                                  | `/api/profesional`                | CRUD + búsqueda                                                                                                        |
| `TurnoController`                                        | `/api/turno`                      | CRUD + agenda + `GetCalendario` + `EsSobreturno` (ignora el conflicto de horario)                                     |
| `TratamientoController`                                  | `/api/tratamiento`                | CRUD + `GetAllConPrecios` + upsert/delete de precios por ubicación                                                    |
| `PresupuestoController` / `PresupuestoDetalleController` | `/api/presupuesto[detalle]`       | Confección y cálculo de presupuestos (con auto-flip Pagado/Pendiente)                                                 |
| `PagoController`                                         | `/api/pago`                       | Registro de pagos                                                                                                      |
| `HistoriaClinicaController`                              | `/api/historiaclinica`            | Historia clínica del paciente + piezas del odontograma + fichas de tratamiento + `Pdf/{id}` (descarga el PDF)        |
| `FichaTratamientoController`                             | `/api/fichatratamiento`           | Fichas de tratamiento                                                                                                  |
| `OdontogramaPiezaController`                             | `/api/odontograma`                | Odontograma por pieza dental (upsert por HC + número de pieza)                                                         |
| `PeriodontogramaController`                              | `/api/periodontograma`            | Periodontograma con métricas calculadas (BoP%, placa%, presentes/ausentes)                                             |
| `ImagenPacienteController`                               | `/api/imagenpaciente`             | Archivos del paciente: `Upload/{hcId}` (multipart), `GetByHistoriaClinica/{hcId}`, `Download/{id}`, `Update/{id}`, `Delete/{id}` |
| `LocalidadController` / `ProvinciaController`            | `/api/localidad` `/api/provincia` | Geo-data, con importador externo vía `HttpClient`                                                                      |
| `UbicacionController`                                    | `/api/ubicacion`                  | Ubicaciones del consultorio                                                                                            |
| `EstadoTurnoController`                                  | `/api/estadoturno`                | Estados configurables de un turno                                                                                      |
| `ObraSocialController`                                   | `/api/obrasocial`                 | Catálogo de obras sociales: `GetAll`, `GetById/{id}`, `Create`, `Update/{id}`, `Delete/{id}`                           |
| `NotificacionController`                                 | `/api/notificacion`               | Avisos de WhatsApp del turno: `GetByTurno/{turnoId}`, `Reintentar/{id}`                                             |

> **Fase 4**: la lógica de negocio se movió de los controllers a la capa `OdontoSoft.Services` (`PresupuestoServices`, `TurnoServices`, `PacienteServices`, etc.). Los controllers son ahora "thin" — reciben el VM, llaman al service, traducen el `ServiceResult` a `IActionResult`.

### Historia clínica en PDF

`GET /api/historiaclinica/Pdf/{id}` devuelve el PDF de la historia clínica
(`application/pdf`, con `Content-Disposition` para que el navegador lo baje
como archivo). Opcionalmente acepta `?ubicacionId=` para elegir el consultorio
del encabezado; si no, se usa el primero habilitado.

La maquetación vive en `OdontoSoft.API/Pdf/HistoriaClinicaPdfBuilder.cs` y usa
**QuestPDF** (`LicenseType.Community`, declarada en `Program.cs`): gratuita
mientras los ingresos anuales de la organización sean menores a USD 1M. Si el
proyecto crece hay que pasar a `LicenseType.Organization` — QuestPDF falla al
generar el documento si no se declara el tipo de licencia.

Notas de la maquetación:

- La banda con el título va sólo en la primera página (`ShowOnce`).
- Los bloques que no pueden partirse (examen clínico, firma) usan `ShowEntire`.
- La firma del paciente se guarda como data URL en base64; si el contenido no
  es una imagen decodificable, se muestra el recuadro vacío en vez de romper el
  PDF.
- Los checks de la grilla se imprimen como `[X]` / `[ ]`: la fuente que trae
  QuestPDF (Lato) no tiene los glifos ☑ / ☐.

### Archivos del paciente (radiografías y documentos)

`POST /api/imagenpaciente/Upload/{historiaClinicaId}` acepta uno o varios
archivos en el campo **`archivos`** (multipart/form-data) más dos campos
opcionales: `descripcion` (la nota del usuario) y `categoria`
(`Radiografia` | `FotoClinica` | `Documento` | `Otro`; cualquier valor
desconocido se normaliza a `Otro`).

**El binario se guarda en PostgreSQL** (columna `contenido` tipo `bytea`), no
en el disco del servidor: el disco de Render es efímero y los archivos se
perdían en cada redeploy. La columna `ruta_archivo` quedó nullable y sólo se
usa como fallback de descarga para los registros anteriores a la migración
(`20261206154128_AddImagenContenidoYCategoria`).

Límites:

| Qué                                | Límite                                    | Dónde se define                                        |
| ---------------------------------- | ----------------------------------------- | ------------------------------------------------------ |
| Imagen (JPG/PNG/WEBP)              | 10 MB por archivo                         | `ImagenPacienteController.MaxImageSize`                |
| PDF                                | 30 MB por archivo                         | `ImagenPacienteController.MaxPdfSize`                  |
| Request completo (varios archivos) | 60 MB                                     | `RequestSizeLimit` + `FormOptions.MultipartBodyLengthLimit` |
| Cuota por paciente                 | 200 MB                                    | `Uploads:MaxBytesPorPaciente` en `appsettings*.json`   |

`GET /api/imagenpaciente/Download/{id}` devuelve el archivo con su MIME y su
nombre original (`Content-Disposition`), para que el front lo baje con un
`<a download>` o lo abra en una pestaña nueva. `Delete/{id}` borra el registro
y, si venía del almacenamiento legacy en `wwwroot`, también el archivo físico.

### Recordatorios por WhatsApp

Los turnos se pueden agendar con la opción "Enviar recordatorio por
WhatsApp": el paciente recibe un aviso **24 h antes**.

**No es un microservicio.** Es un *worker* dentro de la misma API, con una
tabla *outbox* en Postgres. La razón: el volumen de un consultorio no lo
justifica, el aviso necesita los datos del turno y del paciente (misma base),
y un servicio aparte agrega deploy, cola y dos puntos de falla. La costura
(`IWhatsAppSender` + tabla `notificacion_turno`) permite extraerlo después
sin tocar el resto.

El flujo:

1. `TurnoServices.Create` (o `Update`) ve `EnviarRecordatorioWhatsApp = true`
   y deja una fila en `notificacion_turno` con `Estado = "Pendiente"` y
   `FechaProgramada = inicio del turno − 24 h`. **No manda nada**: el alta del
   turno nunca depende de que la API de Meta esté sana.
2. `WhatsAppNotificationWorker` (un `BackgroundService` de la API) revisa la
   outbox una vez por minuto, manda lo vencido y deja el resultado
   (`Enviado` / `Error` + `UltimoError`).
3. `NotificacionController` expone el estado por turno y el reintento manual.

El proveedor se elige por configuración (sección `WhatsApp` del
`appsettings`):

| Clave                   | Para qué                                                     |
| ----------------------- | ------------------------------------------------------------ |
| `Provider`              | `Meta` (Cloud API), `Fake` (simula el envío) o `Log` (sólo log, no manda) |
| `Enabled`               | Interruptor general                                           |
| `PhoneNumberId`         | Id del número en Meta                                         |
| `AccessToken`           | Token de la WABA                                               |
| `GraphVersion`          | Versión de la Graph API (`v21.0`)                            |
| `PlantillaRecordatorio` | Nombre de la plantilla aprobada en Meta                       |
| `IdiomaPlantilla`       | `es_AR`                                                       |
| `EnviarBotones`         | Mandar los botones de confirmación (sólo si la plantilla los tiene) |
| `VerifyToken`           | Token con el que Meta valida el webhook (GET de verificación)  |
| `AppSecret`             | App Secret de la app: valida la firma de los webhooks         |

Sin credenciales el `Provider` queda en `Log`: los mensajes se ven en el log
y la notificación queda en `Error` con un mensaje explicativo (se puede
reintentar cuando se cargan las credenciales).

Dos cosas de la Cloud API que conviene tener presentes:

- **La plantilla es obligatoria** fuera de la ventana de 24 h de atención (un
  recordatorio cae casi siempre afuera), y Meta tiene que aprobarla.
- El teléfono se normaliza a E.164 con `TelefonoNormalizer.NormalizarWhatsApp`
  (`11 3333-4444` → `5491133334444`, también acepta `011`, `+54 9` y el
  prefijo móvil legado `15`).
- **El formato del número es el detalle que más hace tropezar.** Meta no
  compara el destinatario por su número "real" sino por la cadena que tiene
  guardada, y para los móviles argentinos guarda una forma distinta a la
  estándar: `54` + área + `15` + local (`54353154256739`), no `54` + `9` +
  área + local (`5493534256739`). Con una cuenta de prueba, mandar el
  formato E.164 estándar da `#131030 Recipient phone number not in allowed
  list` aunque el número esté en la lista.
  Por eso `TelefonoNormalizer.Variantes` arma las formas equivalentes del
  mismo número y `MetaWhatsAppSender` las prueba **sólo** cuando Meta
  rechaza con `#131030` (cualquier otro error no se reintenta). En producción
  (negocio verificado, sin lista de prueba) el primer intento siempre alcanza.
- **El teléfono entrante se compara por su número local**, no por el E.164:
  `TelefonoNormalizer.Local` saca código de país, código de área, el `9` del
  móvil y el `15` legado, así que el `54353154256739` que manda Meta
  empareja con el `3534256739` que tiene cargado el paciente
  (`PacienteRepository.GetByCelular`).
- Los avisos de WhatsApp cuelgan del turno y del paciente con FK **en
  cascada**: borrar un turno borra también sus avisos (si no, el `RESTRICT`
  global de la base impediría borrar el turno).
- `EnviarBotones` queda en `false` si la cuenta no puede usar respuestas
  rápidas (Meta las habilita sólo en algunas cuentas) o si la plantilla no
  tiene los botones: mandar botones a una plantilla que no los tiene
  hace que Meta rechace el mensaje. Sin botones, el paciente confirma
  escribiendo "SI".

#### Cómo tiene que estar armado el cuerpo de la plantilla

El recordatorio se arma con **cuatro variables**, en este orden:

| Placeholder | Contenido                                     | Ejemplo                          |
| ----------- | --------------------------------------------- | -------------------------------- |
| `{{1}}`     | nombre y apellido del paciente                | `Mauro David Perelda`            |
| `{{2}}`     | fecha del turno                                | `08/12/2026`                     |
| `{{3}}`     | hora de inicio                                 | `10:00`                          |
| `{{4}}`     | sede                                           | `Vitalia - Centro Integral de Salud` |

El cuerpo de la plantilla en Meta debería ser:

```
Hola {{1}}. Te recordamos tu turno del {{2}} a las {{3}} en {{4}}.
Respondé este mensaje para confirmar tu asistencia. ¡Gracias!
```

**No pongas el mensaje completo dentro de `{{1}}`**: si la plantilla ya dice
"Hola {{1}}. Te recordamos tu turno..." y la app manda la frase entera en
`{{1}}`, el paciente recibe el texto repetido dos veces.

La app es tolerante con esto: si la plantilla tiene **un solo** placeholder y
la app manda cuatro, Meta responde `#132000 Number of parameters does not
match` y el sender reintenta mandando el texto completo en una sola variable
(así el recordatorio sale igual, sólo que con el texto repetido hasta que la
plantilla se actualice).

Las variables van en una **lista** (`WhatsAppMensaje.Variables`), no en un
diccionario: el orden es parte del contrato con la plantilla.

### Confirmación del turno desde el WhatsApp

El recordatorio no es un mensaje de ida: el paciente lo **responde** y el turno
se confirma solo.

- El recordatorio sale con dos **botones de respuesta rápida** ("Confirmar" /
  "No puedo"), cuyos *payloads* son `confirmar` y `reagendar`. La plantilla en
  Meta tiene que tener esos botones (el API sólo manda el payload de cada uno).
  Si la cuenta no los habilita, van con `WhatsApp:EnviarBotones = false` y el
  paciente confirma escribiendo "SI".
- Cuando el paciente responde, **Meta avisa por webhook**:
  `POST /api/whatsapp/webhook` (`WhatsAppWebhookController`). El endpoint es
  `[AllowAnonymous]` (Meta no manda nuestro JWT) y se protege validando la
  firma `X-Hub-Signature-256` del cuerpo con el **App Secret** de la app
  (`WhatsAppSignatureValidator`) — sin eso, cualquiera podría confirmar
  turnos a nombre de un paciente.
- El webhook entiende las dos formas de respuesta: el **botón**
  (`interactive.button_reply.id`) y el **texto** ("SI", "confirmo", "NO",
  "reagendar"...). Conoce al paciente por el teléfono (comparando el
  **número local**, ver `TelefonoNormalizer.Local`) y le aplica el cambio al
  turno pendiente más próximo: `Confirmado` o `Cancelado`.
- Después le **responde al paciente** con texto libre (se puede porque su
  respuesta abrió la ventana de 24 h de atención).
- Queda la traza: `notificacion_turno.respuesta_paciente` y `confirmado_en`, y
  el front muestra el badge "Confirmó por WhatsApp" en la agenda.

En Meta, el webhook se configuran en **Business Settings → Webhooks**:
callback URL = `https://tu-dominio/api/whatsapp/webhook`, verify token = el de
`WhatsApp:VerifyToken`, y suscribirse al campo `messages` (y `message_template_status_update`
si querés enterarte de las aprobaciones).

### Diagnóstico rápido (`scripts/check-whatsapp.js`)

La integración con Meta se rompe por lados que no son código (el token
caduca, el número de prueba se desregistra, la plantilla queda `PENDING`, la
lista de destinatarios de prueba se vacía). El script chequea todo de una:

```bash
cd OdontoSoftBack
WA_APP_ID=<app id> WA_APP_SECRET=<app secret> \
WA_WABA_ID=<waba id> WA_TEST_RECIPIENT=5493534256739 \
node scripts/check-whatsapp.js
```

Imprime el estado del token, del número, de la WABA, del webhook, de las
plantillas y prueba un envío real (sin imprimir el token ni el app secret).
Si el envío falla con `#131030`, el problema es la lista de destinatarios de
prueba: **sólo se puede cargar desde el panel** (Step 1: Try it out → Recipient
→ Add phone number → verificar con el código), y se vacía cada vez que se
regenera el token.

### Conflictos de horario y sobreturnos

Al agendar o editar un turno, `TurnoServices.ValidarConflictoHorario` revisa
que el profesional **no tenga otro turno en ese rango horario**. La regla mira
el **solapamiento**, no sólo la hora exacta de inicio: un turno de 10:00 a
11:00 se choca con uno de 10:30 a 11:30 del mismo profesional (el paciente no
puede estar en los dos lados a la vez). El error vuelve en el campo
`HoraInicio`:

```
El profesional ya tiene un turno de 17:00 a 17:30 en ese horario.
```

Un **sobreturno** (`EsSobreturno = true`) saltea esa validación: es
justamente para lo que existe. En la agenda se muestra **debajo** del turno
del mismo profesional al que le hace sitio, con su chip "Sobreturno".

Si el turno se crea sin estado, el back le pone **"Pendiente"**: lo
confirma el paciente respondiendo el recordatorio de WhatsApp.

### Quién puede elegir el profesional del turno

Los roles llegan en el claim **"Rol"** del JWT (códigos en `RoleCodes`:
`admin`, `profesional`, `recepcionista`; `ICurrentUser.HasRole` los lee).

- **Administrador** y **recepción** pueden asignar el turno a cualquier
  profesional.
- Un **profesional** agenda **para sí mismo**: el front esconde el select y el
  back lo fuerza en `TurnoServices` (`ForzarProfesionalPropio`), así que un
  request con otro `ProfesionalId` no cambia nada. Al **editar**, un
  profesional sólo puede tocar sus propios turnos (si el turno es de otro,
  la API responde "Sólo podés modificar tus propios turnos.").

El profesional del usuario se resuelve por `profesional.usuario_id` (columna
única que linkea el profesional con el usuario de la base de identidad).

### Estados de turno

La agenda maneja **tres estados**: `Pendiente`, `Confirmado` y `Cancelado`
(los colors son los de la tabla `estado_turno`). Los estados `Ausente`,
`Realizado` y `En curso` **se borraron de la base** con la migración
`20261209140642_RemoveEstadosAusenteRealizadoEnCurso` (la de `Down` los
vuelve a insertar). Antes de borrarlos, los turnos que los usaban pasan a
"Pendiente", así que nunca queda un turno apuntando a un estado inexistente.

El modal de turnos **no manda ni el estado ni el tratamiento** (ya no los
pregunta). Para que una edición no borre el estado que tenía el turno,
`TurnoServices.Update` **conserva** `EstadoTurnoId` y `TratamientoId` cuando
el request no los trae.

### Características transversales

- **Errores uniformes** vía `ApiErrorResponse.FromException(ex, "Paciente")` que traduce `DbUpdateException` (unique violation, FK violation, NULL en columna obligatoria) a mensajes en español.
- **Validación de shape** con **FluentValidation** (9 validators viviendo en `OdontoSoft.API/Validators/`).
- **Paginación** con `PaginationParams` + `PagedResult<T>` + `ToPagedResultAsync` (server-side).
- **JSON** camelCase, case-insensitive, sin ciclos, ignorando `null` al escribir, y con `LenientNullableJsonConverter` para aceptar `""` como `null` en `int?`, `decimal?`, `DateTime?`.
- **CORS por lista blanca** desde `Cors:AllowedOrigins` en `appsettings.json` (en Development incluye `http://localhost:5173`, `http://localhost:3000` y `https://odontosoft-front.vercel.app`).
- **Upload de archivos** con `MultipartBodyLengthLimit = 60 MB` (el límite por tipo de archivo y la cuota por paciente los valida el controller).
- **Documentación** en `/swagger` (UI clásica de Swagger) + spec OpenAPI en `/swagger/v1/swagger.json`.
- **Health checks** en `/health/live` (proceso vivo) y `/health/ready` (incluye ping a PostgreSQL).
- **Rate limiting** nativo: 100 req/min por IP, aplicado con `[EnableRateLimiting("api")]` en endpoints sensibles.

---

## 8. Cómo correrlo localmente

### Requisitos

- .NET 10 SDK.
- PostgreSQL 14+ corriendo local (`localhost:5432` por defecto).
- Acceso al repo hermano `ApiGetToken` para la base de identidad.

### Pasos

```bash
# 1) Base de datos de identidad (en el repo hermano ApiGetToken)
cd ../Apis/ApiGetToken
dotnet ef database update   # crea MANAGER_ODONTOSOFT con tablas User, Rol, Permiso, etc.

# 2) Base de datos de negocio (las migrations se aplican automáticamente
#    al arrancar OdontoSoft.API gracias a db.Database.Migrate() en Program.cs)
#    Sólo necesario si querés crear la DB desde cero sin levantar la API:
cd ../../OdontosoftBack/OdontoSoft.Data
dotnet ef database update   # crea odontosoft con tablas de dominio

# 3) Levantar ApiGetToken (identidad) — puerto 7229
cd ../../Apis/ApiGetToken
dotnet run

# 4) Levantar OdontoSoft.API (negocio) — puerto configurado en launchSettings.json
cd ../../OdontosoftBack/OdontoSoft.API
dotnet run

# 5) Levantar el panel admin MVC (opcional, standalone)
cd ../OdontoSoft.Web
dotnet run
```

Una vez levantada la API:
- Documentación interactiva: `http://localhost:<puerto>/swagger`
- Spec OpenAPI: `http://localhost:<puerto>/swagger/v1/swagger.json`
- Liveness: `GET /health/live`
- Readiness: `GET /health/ready`

### Configuración local

`appsettings.Development.json` ya trae la connection string de PostgreSQL con valores por defecto (`Host=localhost;Port=5432;Database=odontosoft;Username=postgres;Password=…`). Para producción, esos valores se sobrescriben con variables de entorno en Render:

- `ConnectionStrings__DefaultConnection`
- `Jwt__Key`
- `Jwt__Issuer`
- `Jwt__Audience`
- `Cors__AllowedOrigins__0`, `Cors__AllowedOrigins__1`, …

---

## 9. Tests

Hay **120 tests automatizados** distribuidos en dos proyectos:

- **`OdontoSoft.UnitTests`** (xUnit + FluentAssertions + Moq + EF InMemory): cubre helpers, validators, mapping, middleware, repository, y los 8 services de dominio (`PresupuestoServices`, `TurnoServices`, `PacienteServices`, `PresupuestoDetalleServices`, `HistoriaClinicaServices`, `OdontogramaPiezaServices`, `TratamientoServices`, `PeriodontogramaServices`).
- **`OdontoSoft.ArchitectureTests`** (NetArchTest): reglas de capas (Controllers no usan `DbContext` directamente, Services no referencian Controllers, etc.).

Cómo correrlos:

```bash
dotnet test OdontoSoft.sln -c Release
```

Output esperado:
```
Correctas! - Con error:     0, Superado:   115, Omitido:     0, Total:   115
Correctas! - Con error:     0, Superado:     5, Omitido:     0, Total:     5
```

---

## 10. Roadmap

Cosas que aún no se hicieron, anotadas para tracking:

- **Refactor de uploads**: hoy `ImagenPacienteController` escribe a `wwwroot/uploads/pacientes/…` que es **efímero en Render**. Pendiente abstraer `IFileStorage` (S3 / R2 / Supabase Storage) y migrar el código. Marcado con `// TODO` en el controller.
- **Paginación cursor-based**: si las tablas `Turno` o `Pago` superan ~100k filas, migrar `Skip/Take` a keyset (`WHERE id > @lastId LIMIT @pageSize`).
- **API versioning**: agregar `Asp.Versioning.Mvc` y rutas `api/v{version}/…` cuando aparezca un cambio breaking real.
- **Deprecación de `OdontoSoft.Web`**: una vez que el front React cubra todos los flujos del MVC, deprecar el proyecto legacy y eliminar los `MapViewModelToXxx` que sobreviven solo por compatibilidad.

---

## 11. Aprendizajes y logros técnicos destacables

- **Diseño de un sistema de identidad único y desacoplado** consumido por dos frontends distintos (MVC clásico + API REST), compartiendo la misma clave JWT.
- **Patrón Unit of Work + Repositorio genérico** sobre Entity Framework Core, con generación masiva de repositorios específicos por entidad.
- **RBAC completo** modelado en DB (User ↔ Rol ↔ Permiso) y replicado en el JWT como claims, evitando round-trips a la DB en cada request.
- **Auditoría automática** de entidades en `SaveChanges` y `SaveChangesAsync` con datos del usuario autenticado (vía `IAuthenticatedUser`).
- **Migración de contraseñas legadas a BCrypt en el login** (lazy upgrade sin downtime).
- **Manejo de errores uniforme y en español** para toda la API, traduciéndolos desde excepciones crudas (`DbUpdateException`) a respuestas comprensibles.
- **ServiceResult pattern** desacopla la lógica de negocio de HTTP — los services no conocen `IActionResult`, los controllers no contienen reglas de dominio.
- **OpenAPI nativo + Scalar UI** reemplazaron Swashbuckle sin sacrificar la experiencia de docs. *(Revierto a Swashbuckle en fase 6.x — el equipo prefiere la UI clásica de Swagger).*
- **Serilog con `CompactJsonFormatter`** produce logs estructurados listos para ingestión por Datadog/Loki/CloudWatch.
- **Health checks Npgsql** + **rate limiting nativo** de .NET 10 cubren las necesidades de producción sin paquetes externos adicionales.

---

## 12. Licencia

Este proyecto se distribuye bajo los términos del archivo `LICENSE` incluido en el repositorio.

---

**Mauro Perelda** — _Backend .NET Developer_
