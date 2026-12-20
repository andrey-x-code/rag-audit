using System.Text.Json;
using Google.Protobuf;
using Microsoft.EntityFrameworkCore;
using RagAudit.Datasets;
using RagAudit.Evaluation.Api.Models;
using RagAudit.Evaluation.Metrics;
using RagAudit.Evaluation.Store;
using RagAudit.Evaluation.Store.Entities;
using RagAudit.Evaluation.Store.Entities.Enums;
using RagAudit.Rag.V1;

namespace RagAudit.Evaluation.Api;

/// <summary>Управляет созданием и чтением прогонов.</summary>
internal interface IRunService
{
    /// <summary>Создаёт прогон и ставит его вопросы в очередь.</summary>
    /// <param name="request">Версии корпуса, набора вопросов и эксперимента.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task<RunResponse> CreateAsync(CreateRunRequest request, CancellationToken cancellationToken);
    
    /// <summary>Читает версии и текущий статус прогона.</summary>
    /// <param name="id">Идентификатор прогона.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task<RunResponse?> GetAsync(Guid id, CancellationToken cancellationToken);
    
    /// <summary>Читает состояние и результат каждого вопроса.</summary>
    /// <param name="id">Идентификатор прогона.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task<CaseResponse[]?> GetResultsAsync(Guid id, CancellationToken cancellationToken);

    Task<RunMetrics?> GetMetricsAsync(Guid id, CancellationToken cancellationToken);
}

/// <inheritdoc/>
internal sealed class RunService(EvaluationDbContext dbContext, DatasetSnapshots snapshots, Rag.V1.Rag.RagClient rag,
    ILogger<RunService> logger) : IRunService
{
    private static readonly JsonSerializerOptions AssessmentJson = new(JsonSerializerDefaults.Web);

    /// <inheritdoc/>
    public async Task<RunResponse> CreateAsync(CreateRunRequest request, CancellationToken cancellationToken)
    {
        var cases = await snapshots.ReadCasesAsync(request.CorpusVersion, request.QuestionSetVersion, cancellationToken);
        await snapshots.ReadExperimentAsync(request.ExperimentVersion, cancellationToken);
        var index = await rag.BuildIndexAsync(
            new BuildIndexRequest
            {
                CorpusVersion = request.CorpusVersion, 
                ExperimentVersion = request.ExperimentVersion
            },
            deadline: DateTime.UtcNow.AddMinutes(5),
            cancellationToken: cancellationToken);
        var run = new EvaluationRun(Guid.NewGuid(), request.CorpusVersion, request.QuestionSetVersion,
            request.ExperimentVersion, index.IndexVersion, DateTimeOffset.UtcNow);
        dbContext.Runs.Add(run);
        foreach (var item in cases)
        {
            dbContext.Cases.Add(new EvaluationCase { RunId = run.Id, CaseId = item.Id, Question = item.Text });
            dbContext.Outbox.Add(new OutboxMessage { RunId = run.Id, CaseId = item.Id, Attempt = 1, AvailableAt = run.CreatedAt });
        }
        await dbContext.SaveChangesAsync(cancellationToken);
        
        return Describe(run, cases.Count, 0, 0);
    }

    /// <inheritdoc/>
    public async Task<RunResponse?> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await dbContext.Runs.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (run is null)
            return null;

        var counts = await dbContext.Cases.Where(item => item.RunId == id).GroupBy(item => item.State)
            .Select(group => new
            {
                State = group.Key,
                Count = group.Count()
            })
            .ToDictionaryAsync(row => row.State, row => row.Count, cancellationToken);
        return Describe(run, counts.GetValueOrDefault(CaseState.Pending), counts.GetValueOrDefault(CaseState.Succeeded),
            counts.GetValueOrDefault(CaseState.Failed));
    }

    /// <inheritdoc/>
    public async Task<CaseResponse[]?> GetResultsAsync(Guid id, CancellationToken cancellationToken)
    {
        var run = await dbContext.Runs.SingleOrDefaultAsync(row => row.Id == id, cancellationToken);
        if (run is null)
            return null;

        var items = await dbContext.Cases
            .Where(item => item.RunId == id)
            .OrderBy(item => item.CaseId)
            .ToArrayAsync(cancellationToken);
        Dictionary<string, Question>? questions = null;
        if (items.Any(item => item.ResultJson is not null && item.AssessmentJson is null))
        {
            try
            {
                questions = (await snapshots.ReadQuestionsAsync(run.CorpusVersion, run.QuestionSetVersion, cancellationToken))
                    .ToDictionary(question => question.CaseId, StringComparer.Ordinal);
            }
            catch (Exception error) when (error is IOException or InvalidDataException or JsonException)
            {
                logger.LogWarning(error, "Reference data unavailable for historical run {RunId}.", run.Id);
            }
        }

        return items.Select(item =>
        {
            var response = item.ResultJson is { } result ? AnswerResponse.Parser.ParseJson(result) : null;
            var assessment = item.AssessmentJson is { } saved ? JsonSerializer.Deserialize<SavedAssessment>(saved, AssessmentJson) : null;
            var retrieval = assessment?.Retrieval;
            if (assessment is null && response is not null && questions is not null && questions.TryGetValue(item.CaseId, out var question))
                retrieval = RetrievalAssessment.Evaluate(question, response);

            return new CaseResponse(item.CaseId, item.Question, item.State, item.Attempt,
                item.ResultJson is { } json ? JsonSerializer.Deserialize<JsonElement>(json) : null,
                item.ErrorCode, item.CompletedAt, retrieval, assessment,
                CaseDiagnostics.Classify(item.State, retrieval, assessment?.Answer), response?.SearchMs, response?.GenerationMs);
        }).ToArray();
    }

    public async Task<RunMetrics?> GetMetricsAsync(Guid id, CancellationToken cancellationToken) =>
        await GetResultsAsync(id, cancellationToken) is { } results ? RunMetrics.Calculate(results) : null;

    /// <summary>Формирует ответ API и определяет статус прогона.</summary>
    /// <param name="run">Прогон с закреплёнными версиями.</param>
    /// <param name="pending">Число незавершённых заданий.</param>
    /// <param name="succeeded">Число успешных заданий.</param>
    /// <param name="failed">Число заданий с окончательной ошибкой.</param>
    private static RunResponse Describe(EvaluationRun run, int pending, int succeeded, int failed) =>
        new(run.Id, run.CorpusVersion, run.QuestionSetVersion, run.ExperimentVersion, run.IndexVersion, run.CreatedAt,
            pending > 0 ? "Running" : failed > 0 ? "CompletedWithErrors" : "Completed", pending, succeeded, failed);
}