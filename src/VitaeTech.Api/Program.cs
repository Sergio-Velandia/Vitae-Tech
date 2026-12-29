using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;
using VitaeTech.Api;
using VitaeTech.Api.Acceso;
using VitaeTech.Api.Adjuntos;
using VitaeTech.Api.Autenticacion;
using VitaeTech.Api.Datos;
using VitaeTech.Api.Demo;
using VitaeTech.Api.Documentacion;
using VitaeTech.Api.Historial;
using VitaeTech.Api.Inventario;
using VitaeTech.Api.Privacidad;
using VitaeTech.Api.Usuarios;
using VitaeTech.Api.Validacion;

var builder = WebApplication.CreateBuilder(args);

// Lo primero: si no está claro si esto es la demo, no se arranca.
var esDemo = ModoDemo.Leer(builder.Configuration, builder.Environment);

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<IContextoUsuario, ContextoUsuarioHttp>();
builder.Services.AddScoped<RegistroServicios>();
builder.Services.AddScoped<LectorHistorial>();
builder.Services.AddScoped<LectorEquipos>();
builder.Services.AddScoped<LectorTraslados>();
builder.Services.AddSingleton<PublicadorAvisos>();
builder.Services.AddScoped<ServicioAutorizaciones>();
builder.Services.AddScoped<ServicioSupresiones>();
builder.Services.AddScoped<IAlmacenAdjuntos, AlmacenAdjuntosPostgres>();
builder.Services.AddSingleton<NormalizadorArchivos>();
builder.Services.AddOptions<OpcionesAdjuntos>()
    .Bind(builder.Configuration.GetSection(OpcionesAdjuntos.Seccion))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddDatosVitae();
builder.Services.AddAutenticacionVitae(builder.Configuration);
builder.Services.AddLimiteIntentosVitae(builder.Configuration);
builder.Services.AddOptions<OpcionesApp>()
    .Bind(builder.Configuration.GetSection(OpcionesApp.Seccion))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<OpcionesApp>, ValidacionOpcionesApp>();
builder.Services.AddOptions<OpcionesTecnico>()
    .Bind(builder.Configuration.GetSection(OpcionesTecnico.Seccion))
    .ValidateOnStart();
builder.Services.AddSingleton<IValidateOptions<OpcionesTecnico>, ValidacionOpcionesTecnico>();
builder.Services.AddOptions<OpcionesInvitacion>()
    .Bind(builder.Configuration.GetSection(OpcionesInvitacion.Seccion))
    .ValidateDataAnnotations()
    .ValidateOnStart();
builder.Services.AddCorsVitae();
builder.Services.AddProblemDetails(o => o.CustomizeProblemDetails = MensajesEnEspanol.TraducirTitulo);
builder.Services.AddSwaggerVitae();
builder.Services.AddControllers(o =>
{
    MensajesEnEspanol.Configurar(o);
    o.ModelBinderProviders.Insert(0, new ProveedorEnlaceEnum());
}).AddJsonOptions(o =>
    // Enums en JSON igual que en la base: "persona_natural", "de_baja"…
    o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false)));

if (esDemo)
{
    builder.Services.AddDemo(builder.Configuration);
}

var app = builder.Build();

app.UseCabecerasDeSeguridad();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Configuration.GetValue("Swagger:Habilitado", false))
{
    app.UseSwaggerVitae();
}

// Antes del límite de intentos y la autenticación: una petición de comprobación (OPTIONS) se responde aquí.
app.UseCors(PoliticaCors.Nombre);
app.UseRutaDesconocida();
if (esDemo)
{
    app.UseDemo();
}

app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseExigirAutorizacion();
if (esDemo)
{
    app.UsePermisosDeLaDemo();
    app.MapDemo();
}

app.MapControllers();

await app.PrepararBaseDatosAsync();
await app.RunAsync();

/// <summary>Punto de entrada; expuesto para WebApplicationFactory en las pruebas.</summary>
public partial class Program;
