using Microsoft.AspNetCore.Mvc.ModelBinding;
using VitaeTech.Api.Datos;

namespace VitaeTech.Api.Validacion;

/// <summary>
/// Lee los enums de la URL igual que en el JSON y en la base: <c>?estado=de_baja</c>. El enlace de ASP.NET Core solo
/// entiende el nombre de C# ("DeBaja"). Un valor desconocido responde 400.
/// </summary>
internal sealed class EnlaceEnumSnakeCase<TEnum> : IModelBinder where TEnum : struct, Enum
{
    public Task BindModelAsync(ModelBindingContext contexto)
    {
        var valor = contexto.ValueProvider.GetValue(contexto.ModelName);
        var texto = valor.FirstValue?.Trim();
        if (string.IsNullOrEmpty(texto))
        {
            return Task.CompletedTask;
        }

        contexto.ModelState.SetModelValue(contexto.ModelName, valor);
        if (ConvertidorEnumSnakeCase<TEnum>.Valores.Contains(texto))
        {
            contexto.Result = ModelBindingResult.Success(ConvertidorEnumSnakeCase<TEnum>.DesdeTexto(texto));
        }
        else
        {
            contexto.ModelState.TryAddModelError(contexto.ModelName,
                $"Usa uno de estos valores: {string.Join(", ", ConvertidorEnumSnakeCase<TEnum>.Valores)}.");
        }

        return Task.CompletedTask;
    }
}

/// <summary>Aplica <see cref="EnlaceEnumSnakeCase{TEnum}"/> a todo enum que llega por la URL.</summary>
internal sealed class ProveedorEnlaceEnum : IModelBinderProvider
{
    public IModelBinder? GetBinder(ModelBinderProviderContext contexto)
    {
        var tipo = contexto.Metadata.UnderlyingOrModelType;
        return tipo.IsEnum
            ? (IModelBinder)Activator.CreateInstance(typeof(EnlaceEnumSnakeCase<>).MakeGenericType(tipo))!
            : null;
    }
}
