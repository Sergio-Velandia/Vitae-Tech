var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers();

var app = builder.Build();

app.MapControllers();

app.Run();

/// <summary>Punto de entrada; expuesto para WebApplicationFactory en las pruebas.</summary>
public partial class Program;
