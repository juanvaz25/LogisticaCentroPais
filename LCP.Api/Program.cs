using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using LCP.Api.Data;
using LCP.Api.Hubs;
using LCP.Api.Services;

var builder = WebApplication.CreateBuilder(args);

// 1. Add services to the container.
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();

// Swagger with JWT support
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "Logística Centro País (LCP) API",
        Version = "v1",
        Description = "Backend unificado para el Nodo Logístico de Santa Rosa, La Pampa. Expone endpoints REST y SignalR Hubs."
    });

    c.CustomSchemaIds(type => type.FullName ?? type.Name);

    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "Encabezado de autorización JWT. Formato: 'Bearer {token}'",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            Array.Empty<string>()
        }
    });
});

// 2. Database Context setup (Sqlite by default or SqlServer via appsettings.json)
var provider = builder.Configuration["DatabaseProvider"] ?? "Sqlite";
if (provider.Equals("SqlServer", StringComparison.OrdinalIgnoreCase))
{
    var conn = builder.Configuration.GetConnectionString("SqlServerConnection");
    builder.Services.AddDbContext<LcpDbContext>(options => options.UseSqlServer(conn, sqlOptions =>
    {
        sqlOptions.EnableRetryOnFailure(maxRetryCount: 3, maxRetryDelay: TimeSpan.FromSeconds(5), errorNumbersToAdd: null);
    }));
}
else
{
    var conn = builder.Configuration.GetConnectionString("SqliteConnection") ?? "Data Source=LogisticaCentroPais.db";
    builder.Services.AddDbContext<LcpDbContext>(options => options.UseSqlite(conn));
}

// 3. Domain and Application Services
builder.Services.AddScoped<ITokenService, TokenService>();
builder.Services.AddScoped<ILiquidacionService, LiquidacionService>();
builder.Services.AddScoped<IFileStorageService, FileStorageService>();
builder.Services.AddScoped<IEmailService, EmailService>();
builder.Services.AddScoped<IChatAuthorizationService, ChatAuthorizationService>();

// 4. SignalR Real-time communication
builder.Services.AddSignalR();

// 5. JWT Authentication
var secretKey = builder.Configuration["Jwt:Key"] ?? "LCP_SuperSecret_Jwt_Key_Nodo_Logistico_Centro_Pais_2026_Santa_Rosa!";
var issuer = builder.Configuration["Jwt:Issuer"] ?? "LogisticaCentroPais";
var audience = builder.Configuration["Jwt:Audience"] ?? "LogisticaCentroPaisClients";

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey)),
        ValidateIssuer = true,
        ValidIssuer = issuer,
        ValidateAudience = true,
        ValidAudience = audience,
        ClockSkew = TimeSpan.Zero
    };

    // Support JWT passing for SignalR WebSockets via query string
    options.Events = new JwtBearerEvents
    {
        OnMessageReceived = context =>
        {
            var accessToken = context.Request.Query["access_token"];
            var path = context.HttpContext.Request.Path;
            if (!string.IsNullOrEmpty(accessToken) && path.StartsWithSegments("/hubs"))
            {
                context.Token = accessToken;
            }
            return Task.CompletedTask;
        }
    };
});

// 6. CORS Policy for MVC and Mobile apps
builder.Services.AddCors(options =>
{
    options.AddPolicy("LcpCorsPolicy", policy =>
    {
        policy.SetIsOriginAllowed(_ => true)
              .AllowAnyMethod()
              .AllowAnyHeader()
              .AllowCredentials();
    });
});

var app = builder.Build();

// 7. Seed Database automatically on startup con proteccion contra caidas de inicio (500.30)
string? startupDbError = null;
using (var scope = app.Services.CreateScope())
{
    try
    {
        var db = scope.ServiceProvider.GetRequiredService<LcpDbContext>();
        if (args.Contains("--reset-db"))
        {
            await DbInitializer.ResetDatabaseToDemoAsync(db);
            if (args.Contains("--exit"))
            {
                Console.WriteLine("RESET_DB_COMPLETED_SUCCESSFULLY");
                return;
            }
        }
        else
        {
            await DbInitializer.SeedAsync(db);
        }
    }
    catch (Exception ex)
    {
        startupDbError = ex.Message + (ex.InnerException != null ? " (" + ex.InnerException.Message + ")" : "");
        var logger = scope.ServiceProvider.GetRequiredService<ILogger<Program>>();
        logger.LogError(ex, "Error al inicializar la base de datos en el arranque del servicio.");
    }
}

// 8. Configure HTTP pipeline (Swagger habilitado tanto en Desarrollo como en Produccion)
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "Logística Centro País API v1");
    c.RoutePrefix = "swagger";
});

// Middleware de Seguridad HTTP (Hardening de encabezados)
app.Use(async (context, next) =>
{
    context.Response.Headers.Append("X-Content-Type-Options", "nosniff");
    context.Response.Headers.Append("X-Frame-Options", "SAMEORIGIN");
    context.Response.Headers.Append("Referrer-Policy", "strict-origin-when-cross-origin");
    context.Response.Headers.Append("X-XSS-Protection", "1; mode=block");
    await next();
});

// Garantizar existencia de wwwroot/uploads al iniciar para servir comprobantes, facturas e imágenes adjuntas
var webRoot = app.Environment.WebRootPath ?? Path.Combine(app.Environment.ContentRootPath, "wwwroot");
var uploadsRoot = Path.Combine(webRoot, "uploads");
if (!Directory.Exists(uploadsRoot))
{
    Directory.CreateDirectory(uploadsRoot);
}

app.UseStaticFiles();
app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new Microsoft.Extensions.FileProviders.PhysicalFileProvider(uploadsRoot),
    RequestPath = "/uploads"
});
app.UseRouting();

app.UseCors("LcpCorsPolicy");

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

// Pagina de estado y diagnostico inicial en la raiz del servidor
app.MapGet("/", () => Results.Content($@"<!DOCTYPE html>
<html>
<head>
    <meta charset='utf-8'/>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'/>
    <title>LCP API - Logística Centro País</title>
    <style>
        body {{ font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; margin: 0; padding: 2rem; background: #0F172A; color: #F8FAFC; }}
        .card {{ background: #1E293B; border-radius: 12px; padding: 2rem; max-width: 680px; margin: 2rem auto; border: 1px solid #334155; box-shadow: 0 10px 25px rgba(0,0,0,0.5); }}
        h1 {{ color: #38BDF8; margin-top: 0; font-size: 1.8rem; border-bottom: 2px solid #0D9488; padding-bottom: 0.5rem; }}
        .badge {{ display: inline-block; padding: 0.4rem 0.9rem; border-radius: 9999px; font-weight: bold; font-size: 0.85rem; }}
        .badge-ok {{ background: #065F46; color: #34D399; border: 1px solid #059669; }}
        .badge-err {{ background: #881337; color: #FDA4AF; border: 1px solid #E11D48; }}
        .btn {{ display: inline-block; background: #0284C7; color: white; text-decoration: none; padding: 0.75rem 1.5rem; border-radius: 6px; font-weight: bold; margin-top: 1rem; transition: background 0.2s; }}
        .btn:hover {{ background: #0369A1; }}
        .alert {{ background: #450A0A; border: 1px solid #B91C1C; padding: 1.2rem; border-radius: 8px; margin-top: 1.5rem; color: #FCA5A5; font-size: 0.95rem; line-height: 1.5; }}
        code {{ background: #0F172A; padding: 2px 6px; border-radius: 4px; color: #FDE047; font-family: Consolas, monospace; }}
    </style>
</head>
<body>
    <div class='card'>
        <h1>Logística Centro País (LCP)</h1>
        <p>Servidor Web API y SignalR Hubs en ejecución (.NET 8).</p>
        <p>Estado del servicio: <span class='badge {(startupDbError == null ? "badge-ok" : "badge-err")}'>{(startupDbError == null ? "En línea / Base de datos conectada" : "En línea / Error de conexión a Base de Datos")}</span></p>
        <p><a class='btn' href='/swagger'>Abrir Documentación Swagger (/swagger)</a></p>
        {(startupDbError != null ? $@"<div class='alert'>
            <strong>Diagnóstico de Base de Datos:</strong>
            <p style='margin: 0.5rem 0;'>{startupDbError}</p>
            <p style='font-size: 0.85rem; color: #CBD5E1; margin-bottom: 0;'>
                <strong>Solución:</strong> Abra el archivo <code>appsettings.Production.json</code> y asegúrese de que el campo <code>Password=...</code> tenga su contraseña real de MonsterASP (no los asteriscos '********' que muestra el panel por privacidad).
            </p>
        </div>" : "")}
    </div>
</body>
</html>", "text/html"));

// Endpoint de mantenimiento administrativo protegido contra accesos no autorizados.
// Requiere autenticación con rol Administrador O proveer el encabezado seguro 'X-Admin-Secret-Key'.
app.MapPost("/api/dev/reset-db", async (HttpContext httpContext, LcpDbContext db, IConfiguration config) =>
{
    var expectedSecret = config["AdminSecretKey"] ?? "LCP_Deploy_Secret_2026!";
    var providedSecret = httpContext.Request.Headers["X-Admin-Secret-Key"].ToString();
    var isUserAdmin = httpContext.User.IsInRole("Administrador");

    if (!isUserAdmin && !string.Equals(providedSecret, expectedSecret, StringComparison.Ordinal))
    {
        return Results.Json(new { Mensaje = "Acceso denegado: Se requiere rol de Administrador o clave de despliegue válida." }, statusCode: StatusCodes.Status403Forbidden);
    }

    await DbInitializer.ResetDatabaseToDemoAsync(db);
    return Results.Ok(new { Mensaje = "Base de datos inicializada limpiamente. Solo usuario Administrador, 6 dársenas libres y tarifas configuradas." });
});

// SignalR Hub endpoints
app.MapHub<PatioHub>("/hubs/patio");
app.MapHub<ChatIncidentesHub>("/hubs/chat");

app.Run();
