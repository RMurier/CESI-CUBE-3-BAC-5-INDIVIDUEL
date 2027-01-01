using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Catalog.Api.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace Catalog.Api.Endpoints;

/// <summary>Refuse de vendre ou d'acheter avec le jeton encore valable d'un compte supprimé.</summary>
public sealed class ActiveAccountFilter(CatalogDbContext db) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        Guid userId = Guid.Parse(context.HttpContext.User.FindFirstValue(JwtRegisteredClaimNames.Sub)!);
        return await db.DeletedUsers.AnyAsync(u => u.UserId == userId, context.HttpContext.RequestAborted)
            ? Results.Json(new { message = "Ce compte est supprimé." }, statusCode: StatusCodes.Status403Forbidden)
            : await next(context);
    }
}
