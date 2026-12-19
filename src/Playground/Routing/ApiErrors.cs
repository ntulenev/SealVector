using System.Text.Json;

namespace Playground;

/// <summary>
/// Maps expected request failures without exposing provider response bodies.
/// </summary>
internal static class ApiErrors
{
    internal static async Task HandleAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (context.Request.Path == ResolutionRoutes.PATH
            && ex is System.ClientModel.ClientResultException or HttpRequestException)
        {
            await Results.Problem("Team resolution provider failed.", statusCode: StatusCodes.Status502BadGateway)
                .ExecuteAsync(context);
        }
        catch (OperationCanceledException ex) when (ex.InnerException is TimeoutException
            && !context.RequestAborted.IsCancellationRequested)
        {
            await Results.Problem(EMBEDDING_FAILURE, statusCode: StatusCodes.Status502BadGateway).ExecuteAsync(context);
        }
        catch (Exception ex) when (ex is ArgumentException or KeyNotFoundException or InvalidOperationException
            or HttpRequestException or JsonException or InvalidDataException)
        {
            var (status, detail) = ex switch
            {
                KeyNotFoundException => (StatusCodes.Status404NotFound, "Unknown collection or document."),
                InvalidOperationException => (StatusCodes.Status409Conflict, ex.Message),
                HttpRequestException or InvalidDataException or JsonException =>
                    (StatusCodes.Status502BadGateway, EMBEDDING_FAILURE),
                _ => (StatusCodes.Status400BadRequest, ex.Message)
            };
            await Results.Problem(detail, statusCode: status).ExecuteAsync(context);
        }
    }

    private const string EMBEDDING_FAILURE = "Embedding request failed.";
}
