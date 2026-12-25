using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using VoiceCloning.Application.Common;
using VoiceCloning.Application.Gateway;

namespace VoiceCloning.Api.Infrastructure;

/// <summary>Turns expected failures into problem details with a stable code for the client to translate.</summary>
internal sealed class AppExceptionHandler(IProblemDetailsService problemDetails) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        (int Status, string Code, string Detail)? problem = exception switch
        {
            AppException app => (ToStatus(app.Kind), app.Code, app.Message),
            VoiceGatewayException => (StatusCodes.Status503ServiceUnavailable, "service_unavailable", "Try again later."),
            _ => null,
        };
        if (problem is not { } known)
        {
            return false;
        }

        context.Response.StatusCode = known.Status;
        return await problemDetails.TryWriteAsync(new ProblemDetailsContext
        {
            HttpContext = context,
            ProblemDetails = new ProblemDetails
            {
                Status = known.Status,
                Detail = known.Detail,
                Extensions = { ["code"] = known.Code },
            },
        });
    }

    private static int ToStatus(ErrorKind kind) => kind switch
    {
        ErrorKind.Validation => StatusCodes.Status400BadRequest,
        ErrorKind.Unauthorized => StatusCodes.Status401Unauthorized,
        ErrorKind.PaymentRequired => StatusCodes.Status402PaymentRequired,
        ErrorKind.Forbidden => StatusCodes.Status403Forbidden,
        ErrorKind.NotFound => StatusCodes.Status404NotFound,
        ErrorKind.Conflict => StatusCodes.Status409Conflict,
        ErrorKind.Unavailable => StatusCodes.Status503ServiceUnavailable,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
