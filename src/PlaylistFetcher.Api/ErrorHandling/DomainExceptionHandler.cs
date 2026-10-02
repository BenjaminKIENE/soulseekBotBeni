using Microsoft.AspNetCore.Diagnostics;
using PlaylistFetcher.Core.Sources;

namespace PlaylistFetcher.Api.ErrorHandling;

/// <summary>Traduit les exceptions métier en ProblemDetails avec un message lisible par l'utilisateur.</summary>
public sealed class DomainExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        var (status, code) = exception switch
        {
            UnsupportedPlaylistLinkException => (StatusCodes.Status400BadRequest, "unsupported-link"),
            SourceAuthenticationRequiredException => (StatusCodes.Status401Unauthorized, "auth-required"),
            PlaylistAccessDeniedException => (StatusCodes.Status403Forbidden, "playlist-access-denied"),
            PlaylistNotFoundException => (StatusCodes.Status404NotFound, "playlist-not-found"),
            _ => (0, null),
        };
        if (code is null)
            return false;

        context.Response.StatusCode = status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            Exception = exception,
            ProblemDetails =
            {
                Status = status,
                Title = exception.Message,
                Type = code,
            },
        });
    }
}
