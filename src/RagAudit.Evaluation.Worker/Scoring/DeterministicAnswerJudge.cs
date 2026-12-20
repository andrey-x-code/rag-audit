using System.Text.Json;
using RagAudit.Datasets;
using RagAudit.Evaluation.Metrics;
using RagAudit.Rag.V1;

namespace RagAudit.Evaluation.Worker.Scoring;

/// <summary>Оценивает ответ локально по дословным совпадениям с контекстом.</summary>
internal sealed class DeterministicAnswerJudge : IAnswerJudge
{
    /// <inheritdoc/>
    public string Version => "deterministic-judge-v1";

    /// <inheritdoc/>
    public Task<JudgeOutput> JudgeAsync(Question question, AnswerResponse response, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var refused = response.Answer == "В предоставленном контексте нет сведений для ответа.";
        var facts = question.ExpectedFacts.Select(fact =>
            new JudgedFact(fact.Key, JsonSerializer.SerializeToElement<object?>(null), false,
                "This local test judge leaves fact extraction empty.")).ToArray();
        var evidence = response.ContextChunks.Where(chunk => chunk.Markdown.Contains(response.Answer, StringComparison.Ordinal))
            .Select(chunk => new Evidence(chunk.ChunkId, response.Answer)).ToArray();
        var explanation = refused ? "The deterministic model returned its standard refusal."
            : evidence.Length > 0 ? "The answer appears verbatim in the context." : "No verbatim match in the context.";
        JudgedClaim[] claims = refused ? [] : [new JudgedClaim(response.Answer, explanation, evidence)];
        return Task.FromResult(new JudgeOutput(facts, claims, refused, explanation));
    }
}
