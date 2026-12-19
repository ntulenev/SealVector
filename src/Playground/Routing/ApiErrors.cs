using System.Text.Json;

namespace Playground;

/// <summary>Maps expected request failures without exposing provider response bodies.</summary>
internal static class ApiErrors
{
    internal static async Task HandleAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException
            or HttpRequestException or JsonException or InvalidDataException)
        {
            var (status, detail) = ex switch
            {
                KeyNotFoundException => (StatusCodes.Status404NotFound, "Unknown collection or document."),
                InvalidOperationException => (StatusCodes.Status409Conflict, ex.Message),
                HttpRequestException or InvalidDataException or JsonException =>
                    (StatusCodes.Status502BadGateway, "Embedding request failed."),
                _ => (StatusCodes.Status400BadRequest, ex.Message)
            };
            await Results.Problem(detail, statusCode: status).ExecuteAsync(context);
        }
    }
}
