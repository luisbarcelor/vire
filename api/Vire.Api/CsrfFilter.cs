using Microsoft.AspNetCore.Antiforgery;

namespace Vire.Api;

/// <summary>
/// Rejects cross-site requests that change data. The framework only enforces its own check on form posts, not JSON.
/// </summary>
public class CsrfFilter(ICsrfProtection protection) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var result = await protection.ValidateAsync(context.HttpContext);

        return result.IsAllowed
            ? await next(context)
            : TypedResults.Problem("Cross-site requests are not allowed.", statusCode: StatusCodes.Status400BadRequest);
    }
}
