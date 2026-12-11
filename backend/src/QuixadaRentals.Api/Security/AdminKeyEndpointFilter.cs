namespace QuixadaRentals.Api.Security;

/// <summary>
/// Exige o header X-Admin-Key nas rotas administrativas.
/// 503 quando a chave não está configurada no servidor; 401 quando ausente ou inválida.
/// </summary>
public sealed class AdminKeyEndpointFilter : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(
        EndpointFilterInvocationContext context,
        EndpointFilterDelegate next)
    {
        var validator = context.HttpContext.RequestServices.GetRequiredService<AdminKeyValidator>();
        var providedKey = context.HttpContext.Request.Headers[AdminKeyValidator.HeaderName].FirstOrDefault();

        switch (validator.Validate(providedKey))
        {
            case AdminKeyValidationResult.NotConfigured:
                return Results.Json(
                    new
                    {
                        message = "A chave administrativa não está configurada no servidor. " +
                                  "Defina 'AdminAuth:ApiKey' no appsettings.Development.json ou na variável de ambiente 'AdminAuth__ApiKey'."
                    },
                    statusCode: StatusCodes.Status503ServiceUnavailable);

            case AdminKeyValidationResult.Missing:
                return Results.Json(
                    new
                    {
                        message = $"Acesso não autorizado: informe a chave administrativa no cabeçalho '{AdminKeyValidator.HeaderName}'."
                    },
                    statusCode: StatusCodes.Status401Unauthorized);

            case AdminKeyValidationResult.Invalid:
                return Results.Json(
                    new { message = "Acesso não autorizado: chave administrativa inválida." },
                    statusCode: StatusCodes.Status401Unauthorized);

            default:
                return await next(context);
        }
    }
}
