using System.Reflection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace VitaeTech.Api.Documentacion;

/// <summary>Swagger: documentación interactiva de la API, en español y con el botón Authorize para JWT.</summary>
public static class ConfiguracionSwagger
{
    private const string Esquema = "Bearer";

    public static IServiceCollection AddSwaggerVitae(this IServiceCollection services)
    {
        var version = typeof(ConfiguracionSwagger).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion.Split('+')[0] ?? "0.0.0";

        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(o =>
        {
            o.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "Vitae Tech API",
                Version = version,
                Description = """
                    Hoja de vida digital de los equipos de cómputo que atiende un técnico independiente.

                    **Fase 5 de 8:** legal y pulido. Traslado de equipos entre empresas, aviso y autorización de datos
                    personales, borrado a pedido de la persona y una demo aparte que se reinicia sola.

                    **Cómo probarla**
                    1. `POST /api/auth/login` con un usuario del seed de desarrollo.
                    2. Copia `tokenAcceso` y pulsa **Authorize** (sin escribir "Bearer").
                    3. El admin ve y gestiona todo, incluida la parte interna. Un cliente solo consulta los equipos de
                       sus empresas y su historial.
                    """,
            });

            o.AddSecurityDefinition(Esquema, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                BearerFormat = "JWT",
                Description = "Pega aquí el `tokenAcceso` que devuelve el login.",
            });
            o.OperationFilter<CandadoSoloEnRutasProtegidas>();
            o.DocumentFilter<DescripcionDeGrupos>();

            o.IncludeXmlComments(Path.Combine(AppContext.BaseDirectory, $"{typeof(ConfiguracionSwagger).Assembly.GetName().Name}.xml"));
            o.SupportNonNullableReferenceTypes();
            // Sin esto, un objeto anidado que puede venir vacío ("ficha") se documenta como si siempre viniera. El contrato
            // del frontend (web/src/api/contrato.gen.ts) sale de aquí y necesita saberlo.
            o.UseAllOfToExtendReferenceSchemas();
        });
        return services;
    }

    public static WebApplication UseSwaggerVitae(this WebApplication app)
    {
        app.UseStaticFiles();
        app.UseSwagger();
        app.UseSwaggerUI(ui =>
        {
            ui.DocumentTitle = "Vitae Tech API";
            ui.SwaggerEndpoint("/swagger/v1/swagger.json", "Vitae Tech API");
            ui.InjectStylesheet("/swagger-ui/vitae.css");
            ui.InjectJavascript("/swagger-ui/vitae.js");
            ui.EnableDeepLinking();
            ui.EnablePersistAuthorization();
            ui.EnableTryItOutByDefault();
            ui.DisplayRequestDuration();
            ui.DefaultModelsExpandDepth(-1);
            ui.DocExpansion(Swashbuckle.AspNetCore.SwaggerUI.DocExpansion.List);

            // Tema de resaltado sin rojo: en Vitae Tech el rojo es solo del número consecutivo.
            ui.ConfigObject.AdditionalItems["syntaxHighlight"] = new Dictionary<string, object>
            {
                ["activated"] = true,
                ["theme"] = "nord",
            };
        });
        return app;
    }

    /// <summary>Muestra el candado solo en los endpoints que exigen sesión (no en login ni refresh).</summary>
    private sealed class CandadoSoloEnRutasProtegidas : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            var anonimo = context.ApiDescription.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any();
            if (anonimo)
            {
                return;
            }

            operation.Security ??= [];
            operation.Security.Add(new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(Esquema, context.Document)] = [],
            });
        }
    }

    /// <summary>Grupos de Swagger = componentes del diagrama C4, en el mismo orden.</summary>
    private sealed class DescripcionDeGrupos : IDocumentFilter
    {
        public void Apply(OpenApiDocument swaggerDoc, DocumentFilterContext context)
        {
            swaggerDoc.Tags = new HashSet<OpenApiTag>
            {
                new() { Name = "Autenticación", Description = "Inicio de sesión con JWT, renovación con refresh token rotativo en una cookie HttpOnly, cierre de sesión y datos del usuario actual." },
                new() { Name = "Empresas y usuarios", Description = "Solo admin. Empresas, cuentas de clientes y membresías (qué cliente pertenece a qué empresa)." },
                new() { Name = "Inventario", Description = "Equipos de cómputo. El admin gestiona todos; cada cliente consulta solo los de sus empresas." },
                new() { Name = "Historial", Description = "Línea de vida de cada equipo: servicios por etapas (Ingreso, Diagnóstico, Tratamiento y Entrega), cambios de componente y correcciones. El admin registra; el cliente consulta los de sus empresas." },
                new() { Name = "Informes", Description = "PDF del historial de un equipo y de la orden de servicio, para imprimir o enviar. Los dos roles los descargan; nunca llevan la parte interna." },
                new() { Name = "Privacidad", Description = "Aviso y política de tratamiento de datos personales (públicos) y autorización de cada cliente. Sin ella, las demás rutas le responden 403. Borrado de datos personales con su constancia (solo admin)." },
                new() { Name = "Parte interna", Description = "Solo admin: notas, precio en pesos y tiempo invertido de cada evento. El cliente nunca la ve. Cada cambio guarda una versión nueva y conserva la anterior." },
            };
        }
    }
}
