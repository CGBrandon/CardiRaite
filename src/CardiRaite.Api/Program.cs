using System.Text;
using System.Threading.RateLimiting;
using System.Net;
using System.IO.Compression;
using CardiRaite.Api.Data;
using CardiRaite.Api.Hubs;
using CardiRaite.Api.Health;
using CardiRaite.Api.Middlewares;
using CardiRaite.Api.Services;
using CardiRaite.Api.Validators;
using FluentValidation;
using FluentValidation.AspNetCore;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.ResponseCompression;
using Serilog;
using Serilog.Events;

// ============================================================================
// Cardi Raite — Program.cs (Fase 0 — Cimientos)
// ============================================================================

// --- Logs con Serilog (Fase 0) ---
// Consola + archivo logs/cardi-raite-YYYY-MM-DD.log (un archivo por día,
// se guardan 14 días). Nivel Information en general y Warning para
// Microsoft.AspNetCore, para que el log no se llene de ruido.
// NUNCA se loguean contraseñas, tokens ni cadenas de conexión.
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .Enrich.WithProperty("Aplicacion", "CardiRaite")
    .WriteTo.Console()
    .WriteTo.File("logs/cardi-raite-.log",
        rollingInterval: RollingInterval.Day,
        retainedFileCountLimit: 14)
    .CreateLogger();

var builder = WebApplication.CreateBuilder(args);
builder.Host.UseSerilog();

// En Azure App Service el proxy de entrada es administrado por la plataforma
// y sus IPs pueden cambiar. Fuera de Azure se aceptan encabezados reenviados
// únicamente desde las IPs configuradas explícitamente.
var proxiesConfigurados = builder.Configuration.GetSection("ForwardedHeaders:KnownProxies").Get<string[]>()
    ?? Array.Empty<string>();
var ipsProxyConfiables = proxiesConfigurados.Select(valor =>
{
    if (!IPAddress.TryParse(valor, out var ip))
        throw new InvalidOperationException($"ForwardedHeaders:KnownProxies contiene una IP inválida: {valor}");
    return ip;
}).ToArray();
var ejecutandoEnAzureAppService = !string.IsNullOrWhiteSpace(
    Environment.GetEnvironmentVariable("WEBSITE_INSTANCE_ID"));

builder.Services.Configure<ForwardedHeadersOptions>(opciones =>
{
    var aceptarProxyAdministradoDeAzure = ejecutandoEnAzureAppService && ipsProxyConfiables.Length == 0;
    opciones.ForwardedHeaders = ipsProxyConfiables.Length > 0 || aceptarProxyAdministradoDeAzure
        ? ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto
        : ForwardedHeaders.None;
    opciones.KnownProxies.Clear();
    opciones.KnownIPNetworks.Clear();
    foreach (var ip in ipsProxyConfiables) opciones.KnownProxies.Add(ip);
    // App Service termina TLS y reenvía la solicitud desde su propia entrada.
    // Sus IPs no son una configuración estable de la aplicación; el límite de
    // un salto evita aceptar una cadena arbitrariamente larga de proxies.
    opciones.ForwardLimit = 1;
    opciones.RequireHeaderSymmetry = true;
});

// --- Guarda de la clave JWT (Fase 0) ---
// En Development se permite la clave de ejemplo de appsettings.json.
// Fuera de Development, la clave DEBE venir de User Secrets, variables
// de entorno o Key Vault, medir al menos 32 caracteres y NO ser la de
// ejemplo. Si no, la app no arranca: mejor fallar al arrancar que
// permitir que cualquiera falsifique tokens en producción.
const string claveJwtEjemplo = "ESTA-ES-UNA-CLAVE-DE-EJEMPLO-PARA-DESARROLLO-LOCAL-NO-USAR-EN-PRODUCCION-123456";
var claveJwt = builder.Configuration["Jwt:Key"];
if (!builder.Environment.IsDevelopment())
{
    if (string.IsNullOrWhiteSpace(claveJwt) || claveJwt.Length < 32 || claveJwt == claveJwtEjemplo)
        throw new InvalidOperationException(
            "La clave JWT no es válida para producción: configura una clave aleatoria de al menos " +
            "32 caracteres en User Secrets, variables de entorno o Key Vault (Jwt:Key).");

    if (string.IsNullOrWhiteSpace(builder.Configuration.GetConnectionString("DefaultConnection")))
        throw new InvalidOperationException(
            "Falta ConnectionStrings:DefaultConnection. Configúrala mediante App Settings o Key Vault en Azure.");

    var allowedHosts = builder.Configuration["AllowedHosts"];
    if (string.IsNullOrWhiteSpace(allowedHosts) || allowedHosts == "*" ||
        allowedHosts.Contains("localhost", StringComparison.OrdinalIgnoreCase))
        throw new InvalidOperationException(
            "Configura AllowedHosts con los hostnames HTTPS reales de producción; no uses * ni localhost.");

    if (string.IsNullOrWhiteSpace(builder.Configuration["Smtp:Host"]) ||
        string.IsNullOrWhiteSpace(builder.Configuration["Smtp:Usuario"]) ||
        string.IsNullOrWhiteSpace(builder.Configuration["Smtp:Clave"]))
        throw new InvalidOperationException(
            "Falta la configuración SMTP de producción. El registro requiere correo institucional verificable.");

    var origenesProduccion = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
        ?? Array.Empty<string>();
    if (origenesProduccion.Length == 0 || origenesProduccion.Any(o =>
        o.Contains("localhost", StringComparison.OrdinalIgnoreCase)))
        throw new InvalidOperationException(
            "Configura Cors:AllowedOrigins con el dominio HTTPS real de producción antes de arrancar.");
}

// --- Base de datos: SQL Server local ---
// La cadena está en appsettings.json / appsettings.Development.json
// (o en User Secrets en desarrollo). Azure vendrá después;
// por ahora NO se usa Azure.
builder.Services.AddDbContext<CardiRaiteDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        sql => sql
            .CommandTimeout(30)
            .EnableRetryOnFailure(5, TimeSpan.FromSeconds(10), null)));

// --- JWT: inicio de sesión con token ---
builder.Services.AddScoped<JwtService>();

// --- Correo de verificación (Fase 1) ---
// Envía el código de 6 dígitos con SmtpClient. Sin SMTP configurado,
// en Development el código se escribe en el log; fuera de Development
// devuelve false y el controlador responde 503.
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opciones =>
    {
        opciones.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(
                Encoding.UTF8.GetBytes(claveJwt
                    ?? throw new InvalidOperationException("Falta Jwt:Key en appsettings.")))
        };
        // La sesión viaja en una cookie HttpOnly. SignalR usa esa misma
        // cookie durante la negociación y el WebSocket, sin exponer el
        // JWT en localStorage ni en la URL: la sesión usa cookie HttpOnly.
        opciones.Events = new JwtBearerEvents
        {
            OnMessageReceived = contexto =>
            {
                var token = contexto.Request.Cookies["cr_session"];
                if (!string.IsNullOrEmpty(token))
                    contexto.Token = token;
                return Task.CompletedTask;
            },
            OnTokenValidated = async contexto =>
            {
                var idClaim = contexto.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!int.TryParse(idClaim, out var usuarioId))
                {
                    contexto.Fail("Token inválido.");
                    return;
                }
                var db = contexto.HttpContext.RequestServices.GetRequiredService<CardiRaiteDbContext>();
                var estado = await db.Usuarios
                    .AsNoTracking()
                    .Where(u => u.Id == usuarioId)
                    .Select(u => new { u.Suspendido, u.CorreoVerificado })
                    .FirstOrDefaultAsync();
                if (estado == null || estado.Suspendido || !estado.CorreoVerificado)
                {
                    contexto.Fail("Cuenta suspendida o no verificada.");
                }
            }
        };
    });
builder.Services.AddAuthorization(opciones =>
{
    // El administrador tiene un espacio de trabajo separado: puede
    // supervisar y moderar, pero nunca operar como pasajero/conductor.
    opciones.AddPolicy("UsuarioNoAdministrador", politica =>
        politica.RequireAssertion(contexto => !contexto.User.IsInRole("Administrador")));
});

// --- CORS cerrado (Fase 0) ---
// Antes: AllowAnyOrigin + AllowAnyHeader + AllowAnyMethod, es decir,
// CUALQUIER página web podía llamar a la API desde el navegador de un
// alumno. Eso no se hace nunca: un sitio malicioso podría usar la
// sesión del alumno. Ahora solo se permiten los orígenes de la lista
// "Cors:AllowedOrigins" de appsettings.json. En Development, además,
// se permite cualquier puerto de localhost (http y https) para probar
// desde el emulador o el navegador. Para probar desde el celular en
// la red local, añade la IP de tu PC a AllowedOrigins en
// appsettings.Development.json, por ejemplo "http://192.168.1.50:5160"
// (esa IP la ves con `ipconfig` en Windows). En Production solo
// valen los orígenes listados, sin excepciones.
var origenesPermitidos = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>()
    ?? Array.Empty<string>();
builder.Services.AddCors(opciones =>
{
    opciones.AddDefaultPolicy(politica =>
    {
        politica
            .WithOrigins(origenesPermitidos)
            .SetIsOriginAllowed(origen =>
            {
                // En Development: localhost en cualquier puerto.
                if (!builder.Environment.IsDevelopment()) return false;
                if (!Uri.TryCreate(origen, UriKind.Absolute, out var uri)) return false;
                return uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                    && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
            })
            .AllowAnyHeader()
            .AllowAnyMethod()
            // SignalR (tiempo real) necesita credenciales: el navegador
            // solo mantiene la conexión si el origen está permitido de
            // forma explícita. Con orígenes específicos, como aquí,
            // AllowCredentials es seguro. NUNCA se combina con
            // AllowAnyOrigin.
            .AllowCredentials();
    });
});

// --- Tiempo real con SignalR (sin paquetes extra) ---
builder.Services.AddSignalR();

// Compresión para JSON y recursos estáticos. Reduce ancho de banda durante
// los cambios de turno sin comprimir respuestas ya comprimidas.
builder.Services.AddResponseCompression(opciones =>
{
    opciones.EnableForHttps = true;
    opciones.Providers.Add<BrotliCompressionProvider>();
    opciones.Providers.Add<GzipCompressionProvider>();
});
builder.Services.Configure<BrotliCompressionProviderOptions>(opciones =>
    opciones.Level = CompressionLevel.Fastest);
builder.Services.Configure<GzipCompressionProviderOptions>(opciones =>
    opciones.Level = CompressionLevel.Fastest);

// Protección contra abuso de autenticación. Los endpoints de login,
// registro y verificación no deben aceptar intentos ilimitados desde
// una misma IP.
builder.Services.AddRateLimiter(opciones =>
{
    opciones.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    // Límite global para toda la API. Se particiona por IP porque el
    // middleware de rate limiting corre antes de autenticación; el límite
    // específico de auth se suma para proteger login y registro.
    opciones.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(contexto =>
    {
        if (!contexto.Request.Path.StartsWithSegments("/api"))
            return RateLimitPartition.GetNoLimiter("no-api");

        var ip = contexto.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(
            $"api:{ip}",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 300,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            });
    });
    opciones.AddPolicy("auth", contexto =>
        RateLimitPartition.GetFixedWindowLimiter(
            contexto.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 30,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
    opciones.AddPolicy("uploads", contexto =>
        RateLimitPartition.GetFixedWindowLimiter(
            contexto.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = 20,
                Window = TimeSpan.FromHours(1),
                QueueLimit = 0,
                AutoReplenishment = true
            }));
});

builder.Services.AddHealthChecks()
    .AddCheck<DatabaseHealthCheck>("database");

// --- Validación con FluentValidation (Fase 0) ---
// Los validadores viven en Validators/ y se ejecutan automáticamente
// antes de cada controlador, con mensajes en español. Conviven con
// las DataAnnotations de los DTOs (que se mantienen).
builder.Services.AddValidatorsFromAssemblyContaining<RegistroDtoValidator>();
builder.Services.AddFluentValidationAutoValidation();

builder.Services.AddControllers();

// --- Swagger con botón "Authorize" para pegar el token JWT ---
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opciones =>
{
    opciones.SwaggerDoc("v1", new OpenApiInfo { Title = "CardiRaite.Api", Version = "v1" });
    opciones.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "Escribe: Bearer <tu token>"
    });
    opciones.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { new OpenApiSecurityScheme { Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" } },
          Array.Empty<string>() }
    });
});

var app = builder.Build();

app.UseForwardedHeaders();

// --- Manejo global de errores (Fase 0) — LO PRIMERO del pipeline ---
// Atrapa las excepciones no controladas y devuelve siempre
// { codigo, mensaje, correlationId } en español, con el header
// X-Correlation-Id. Va antes que Swagger y que todo lo demás para
// que ningún error se escape sin ese formato.
app.UseMiddleware<ManejadorErroresMiddleware>();

// Log de cada petición HTTP (método, ruta, status y tiempo).
app.UseSerilogRequestLogging();

// Cabeceras mínimas de seguridad para navegador y PWA.
app.Use(async (contexto, siguiente) =>
{
    contexto.Response.Headers["X-Content-Type-Options"] = "nosniff";
    contexto.Response.Headers["X-Frame-Options"] = "DENY";
    contexto.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    contexto.Response.Headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
    contexto.Response.Headers["Content-Security-Policy"] =
        "default-src 'self'; " +
        "base-uri 'self'; object-src 'none'; frame-ancestors 'none'; form-action 'self'; " +
        "img-src 'self' data: blob:; " +
        "script-src 'self' https://cdn.jsdelivr.net; " +
        "style-src 'self' 'unsafe-inline' https://fonts.googleapis.com; " +
        "font-src 'self' https://fonts.gstatic.com; " +
        "connect-src 'self' https: wss:;";
    await siguiente();
});

if (!app.Environment.IsDevelopment())
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

// --- Swagger nunca debe quedar en caché del navegador ---
// Si el navegador guarda una copia vieja/fallida de swagger.json,
// Swagger UI muestra "Unable to render this definition" aunque
// el JSON actual sea válido. Por eso se marca no-store aquí.
app.Use(async (contexto, siguiente) =>
{
    if (contexto.Request.Path.StartsWithSegments("/swagger"))
    {
        contexto.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        contexto.Response.Headers.Pragma = "no-cache";
    }
    await siguiente();
});

// --- Migraciones al arrancar (Fase 0) ---
// ANTES: EnsureCreated() creaba las tablas sin registrar las
// migraciones en __EFMigrationsHistory. Eso rompía el camino de
// migraciones: después, Update-Database intentaba crear tablas que
// ya existían. EnsureCreated ya NO se usa.
// AHORA, solo en Development: se aplican las migraciones pendientes
// con Migrate() y después se siembra la demo si la base está vacía.
// En Production NO se migra automáticamente: ahí se usa
// Update-Database o el script SQL revisado (database/CardiRaite.sql).
// Nota: si tu base local se creó con el EnsureCreated viejo, Migrate()
// va a fallar porque las tablas ya existen sin historial. En ese caso
// borra la base (DROP DATABASE CardiRaiteDb) y deja que Migrate()
// la cree de nuevo, o corre el script database/CardiRaite.sql en
// una base vacía.
// IsRelational(): con proveedores en memoria (pruebas) no hay
// migraciones que aplicar, así que se salta este paso.
using (var alcance = app.Services.CreateScope())
{
    var db = alcance.ServiceProvider.GetRequiredService<CardiRaiteDbContext>();
    if (app.Environment.IsDevelopment() && db.Database.IsRelational())
    {
        db.Database.Migrate();
    }
    // Las cuentas demo solo pueden existir en desarrollo. Nunca sembrar
    // usuarios ni contraseñas conocidas en una base de producción.
    if (app.Environment.IsDevelopment())
    {
        CardiRaiteDbContext.Seed(db);
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "CardiRaite.Api v1");
    });
}

app.UseCors();
app.UseResponseCompression();
app.UseRateLimiter();

// --- Servir la PWA desde wwwroot ---
// UseDefaultFiles busca index.html y UseStaticFiles sirve css/js/manifest.
// Así la API y la PWA salen del mismo puerto: la API en /api/... y la app en /.
app.UseDefaultFiles();
app.UseStaticFiles();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");
app.MapHealthChecks("/health/live", new Microsoft.AspNetCore.Diagnostics.HealthChecks.HealthCheckOptions
{
    Predicate = _ => false
});

// --- Hub de tiempo real ---
// El cliente se conecta a /hubs/cardi-raite con la cookie HttpOnly de sesión.
// (Ver Hubs/CardiRaiteHub.cs y README, sección de tiempo real.)
app.MapHub<CardiRaiteHub>("/hubs/cardi-raite");

Log.Information("Cardi Raite iniciando en el ambiente {Entorno}", app.Environment.EnvironmentName);

app.Run();
