using Grpc.Core;
using Microsoft.AspNetCore.Http.HttpResults;
using RagAudit.Evaluation.Api.Models;

namespace RagAudit.Evaluation.Api;

internal static class RunEndpoints
{
    /// <summary>Регистрирует HTTP-маршруты Evaluation API.</summary>
    /// <param name="app">Приложение, в котором регистрируются маршруты.</param>
    public static void MapRuns(this WebApplication app)
    {
        var runs = app.MapGroup("/api/runs").WithTags("Evaluation runs");
        
        runs.MapPost("", CreateAsync)
            .WithName("CreateRun")
            .WithSummary("Запустить прогон")
            .WithDescription("Закрепляет версии и ставит вопросы в очередь.")
            .ProducesValidationProblem()
            .ProducesProblem(400)
            .ProducesProblem(503);
        
        runs.MapGet("/{id:guid}", GetAsync)
            .WithName("GetRun")
            .WithSummary("Получить статус прогона")
            .WithDescription("Возвращает версии и счётчики вопросов.");
        
        runs.MapGet("/{id:guid}/results", GetResultsAsync)
            .WithName("GetRunResults")
            .WithSummary("Получить результаты")
            .WithDescription("Возвращает состояние и итог каждого вопроса.");

        runs.MapGet("/{id:guid}/metrics", GetMetricsAsync)
            .WithName("GetRunMetrics")
            .WithSummary("Получить метрики прогона")
            .WithDescription("Возвращает значения и размеры выборок по завершённым кейсам.");
    }

    /// <summary>Проверяет версии и создаёт прогон.</summary>
    /// <param name="request">Версии корпуса, набора вопросов и эксперимента.</param>
    /// <param name="service">Сервис управления прогонами.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private static async Task<Results<Created<RunResponse>, ValidationProblem, ProblemHttpResult>> CreateAsync(
        CreateRunRequest request, IRunService service, CancellationToken cancellationToken)
    {
        var versions = new Dictionary<string, string?>
        {
            ["corpusVersion"] = request.CorpusVersion,
            ["questionSetVersion"] = request.QuestionSetVersion,
            ["experimentVersion"] = request.ExperimentVersion
        };
        var errors = versions
            .Where(pair => pair.Value is not { Length: 64 } value || !value.All(char.IsAsciiHexDigitLower))
            .ToDictionary(pair => pair.Key, _ => new[] { "Expected a lowercase SHA-256 digest." });
        if (errors.Count > 0)
            return TypedResults.ValidationProblem(errors);

        try
        {
            var run = await service.CreateAsync(request, cancellationToken);
            return TypedResults.Created("/api/runs/" + run.RunId, run);
        }
        catch (Exception error) when (error is FileNotFoundException or DirectoryNotFoundException or InvalidDataException)
        {
            return TypedResults.Problem(statusCode: 400, detail: "The requested dataset versions are missing or incompatible.");
        }
        catch (RpcException error) when (!cancellationToken.IsCancellationRequested)
        {
            return TypedResults.Problem(statusCode: 503, detail: "The RAG index could not be prepared: " + error.StatusCode);
        }
    }

    /// <summary>Возвращает статус прогона или ответ 404.</summary>
    /// <param name="id">Идентификатор прогона.</param>
    /// <param name="service">Сервис управления прогонами.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private static async Task<Results<Ok<RunResponse>, NotFound>> GetAsync(Guid id, IRunService service,
        CancellationToken cancellationToken) => 
        await service.GetAsync(id, cancellationToken) is { } run 
            ? TypedResults.Ok(run) 
            : TypedResults.NotFound();

    /// <summary>Возвращает результаты вопросов или ответ 404.</summary>
    /// <param name="id">Идентификатор прогона.</param>
    /// <param name="service">Сервис управления прогонами.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    private static async Task<Results<Ok<CaseResponse[]>, NotFound>> GetResultsAsync(Guid id, IRunService service,
        CancellationToken cancellationToken) => 
        await service.GetResultsAsync(id, cancellationToken) is { } results 
            ? TypedResults.Ok(results) 
            : TypedResults.NotFound();

    private static async Task<Results<Ok<RunMetrics>, NotFound>> GetMetricsAsync(Guid id, IRunService service,
        CancellationToken cancellationToken) =>
        await service.GetMetricsAsync(id, cancellationToken) is { } metrics
            ? TypedResults.Ok(metrics)
            : TypedResults.NotFound();
}