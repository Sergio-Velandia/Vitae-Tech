using VitaeTech.Api.Datos;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDatosVitae();
builder.Services.AddControllers();

var app = builder.Build();

app.MapControllers();

await app.PrepararBaseDatosAsync();
await app.RunAsync();

/// <summary>Punto de entrada; expuesto para WebApplicationFactory en las pruebas.</summary>
public partial class Program;
