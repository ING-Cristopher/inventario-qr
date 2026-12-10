using System.Text.Json;
using Inventory.Domain.Exceptions;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Inventory.Api.Middleware;

public sealed class GlobalExceptionMiddleware(
    RequestDelegate next,
    IHostEnvironment env,
    ILogger<GlobalExceptionMiddleware> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            await HandleExceptionAsync(context, ex);
        }
    }

    private async Task HandleExceptionAsync(HttpContext context, Exception ex)
    {
        if (context.Response.HasStarted)
        {
            logger.LogWarning(ex, "La respuesta ya había comenzado antes de capturar la excepción.");
            return;
        }

        ProblemDetails problem;
        int statusCode;

        switch (ex)
        {
            case ValidationAppException valEx:
                statusCode = StatusCodes.Status400BadRequest;
                problem = new ValidationProblemDetails(new Dictionary<string, string[]>(valEx.Errors))
                {
                    Status = statusCode,
                    Title = "Error de validación",
                    Detail = valEx.Message,
                    Instance = context.Request.Path
                };
                break;

            case DomainException domainEx:
                statusCode = StatusCodes.Status400BadRequest;
                problem = CreateProblem(statusCode, "Regla de negocio", domainEx.Message, context.Request.Path);
                break;

            case NotFoundException notFoundEx:
                statusCode = StatusCodes.Status404NotFound;
                problem = CreateProblem(statusCode, "Recurso no encontrado", notFoundEx.Message, context.Request.Path);
                break;

            case ConflictException conflictEx:
                statusCode = StatusCodes.Status409Conflict;
                problem = CreateProblem(statusCode, "Conflicto de estado", conflictEx.Message, context.Request.Path);
                break;

            case DbUpdateConcurrencyException:
                statusCode = StatusCodes.Status409Conflict;
                problem = CreateProblem(statusCode, "Conflicto de concurrencia",
                    "El registro fue modificado por otro usuario. Recargue e intente nuevamente.", context.Request.Path);
                break;

            case DbUpdateException dbEx when dbEx.InnerException is PostgresException pg && pg.SqlState == PostgresErrorCodes.UniqueViolation:
                statusCode = StatusCodes.Status409Conflict;
                var conflictMessage = pg.ConstraintName == "ux_assignments_active_asset"
                    ? "El activo ya tiene una asignación vigente."
                    : "Ya existe un registro con el mismo valor único.";
                problem = CreateProblem(statusCode, "Conflicto de unicidad", conflictMessage, context.Request.Path);
                break;

            case ForbiddenException forbiddenEx:
                statusCode = StatusCodes.Status403Forbidden;
                problem = CreateProblem(statusCode, "Acceso denegado", forbiddenEx.Message, context.Request.Path);
                break;

            default:
                logger.LogError(ex, "Excepción no controlada en {Method} {Path}", context.Request.Method, context.Request.Path);
                statusCode = StatusCodes.Status500InternalServerError;
                problem = CreateProblem(
                    statusCode,
                    "Error interno del servidor",
                    env.IsDevelopment() ? ex.Message : "Ocurrió un error interno inesperado.",
                    context.Request.Path);
                break;
        }

        context.Response.StatusCode = statusCode;
        context.Response.ContentType = "application/problem+json";
        await context.Response.WriteAsync(JsonSerializer.Serialize(problem, problem.GetType(), JsonOptions));
    }

    private static ProblemDetails CreateProblem(int status, string title, string detail, string instance) => new()
    {
        Status = status,
        Title = title,
        Detail = detail,
        Instance = instance
    };
}
