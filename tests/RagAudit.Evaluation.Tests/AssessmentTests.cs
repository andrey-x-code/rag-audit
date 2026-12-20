using System.Text.Json;
using RagAudit.Datasets;
using RagAudit.Evaluation.Api.Models;
using RagAudit.Evaluation.Metrics;
using RagAudit.Evaluation.Store.Entities.Enums;
using RagAudit.Rag.V1;
using Xunit;

namespace RagAudit.Evaluation.Tests;

public sealed class AssessmentTests
{
    private const string SourceText = "Читательский билет оформляется бесплатно.";
    private static readonly Question Answerable = new("ticket-cost", "Сколько стоит билет?", true,
        [new Fact("fee_rub", JsonSerializer.SerializeToElement(0))], [new Source("membership", "registration")]);

    [Theory]
    [InlineData(6, false, CaseDiagnosis.SearchMiss)]
    [InlineData(5, false, CaseDiagnosis.ContextLoss)]
    [InlineData(5, true, CaseDiagnosis.GenerationError)]
    [InlineData(6, true, CaseDiagnosis.GenerationError)]
    public void FindsFailureStage(int rank, bool inContext, CaseDiagnosis expected)
    {
        var response = Answer("Билет стоит 10 рублей.", rank, inContext);
        var retrieval = RetrievalAssessment.Evaluate(Answerable, response);
        var output = new JudgeOutput([new JudgedFact("fee_rub", JsonSerializer.SerializeToElement(10), true, "Указано 10 рублей.")],
            [new JudgedClaim(response.Answer, "Контекст не подтверждает сумму.", [])], false, "Ответ неверный.");
        var assessment = AnswerScoring.Evaluate(Answerable, response, "test", output);

        Assert.Equal(rank <= 5, retrieval!.HitAt5);
        Assert.Equal(inContext, retrieval.SourceInContext);
        Assert.False(Assert.Single(assessment.Facts).Verdict.Passed);
        Assert.Equal(expected, CaseDiagnostics.Classify(CaseState.Succeeded, retrieval, assessment));
    }

    [Fact]
    public void ChecksEvidenceAndCitationIndependently()
    {
        var response = Answer(SourceText, 1, true);
        var output = new JudgeOutput([new JudgedFact("fee_rub", JsonSerializer.SerializeToElement(0), false, "Бесплатно.")],
            [new JudgedClaim(SourceText, "Есть подтверждение.", [new Evidence("ticket", SourceText)])], false, "Ответ подтверждён.");
        var assessment = AnswerScoring.Evaluate(Answerable, response, "test", output);
        Assert.True(Assert.Single(assessment.Facts).Verdict.Passed);
        Assert.True(assessment.Grounding!.Passed);
        Assert.False(assessment.Citations!.Passed);
        response.CitedChunkIds.Add("ticket");

        var cited = AnswerScoring.Evaluate(Answerable, response, "test", output);
        Assert.True(cited.Citations!.Passed);
        Assert.Equal(SourceText, Assert.Single(cited.Citations.Evidence).Quote);

        response.CitedChunkIds.Add("unknown");
        var invalid = AnswerScoring.Evaluate(Answerable, response, "test", output);
        Assert.False(invalid.Citations!.Passed);
        Assert.Contains("unknown", invalid.Citations.Explanation);
        Assert.Throws<InvalidDataException>(() => AnswerScoring.Evaluate(Answerable, response, "test", output with
        {
            Claims = [new JudgedClaim(SourceText, "Нет такой цитаты.", [new Evidence("ticket", "Выдуманная цитата")])]
        }));
    }

    [Fact]
    public void ScoresExplicitRefusalForUnanswerableQuestion()
    {
        var question = new Question("parking", "Есть ли парковка?", false, [], []);
        var response = Answer("В контексте нет сведений о парковке.", 1, true);
        var output = new JudgeOutput([], [], true, "В ответе указано, что сведений нет.");
        var assessment = AnswerScoring.Evaluate(question, response, "test", output);

        Assert.Null(RetrievalAssessment.Evaluate(question, response));
        Assert.True(assessment.Refusal!.Passed);
        Assert.Equal(CaseDiagnosis.CorrectRefusal, CaseDiagnostics.Classify(CaseState.Succeeded, null, assessment));
    }

    [Fact]
    public void AggregatesWithExplicitDenominatorsAndNearestRankP95()
    {
        var retrieval = new RetrievalAssessment(["ticket"], []);
        using var result = JsonDocument.Parse("{}");
        var answered = Enumerable.Range(1, 20).Select(i => new CaseResponse(i.ToString(), "Вопрос", CaseState.Succeeded, 1,
            result.RootElement, null, null, i == 1 ? retrieval : null, null, CaseDiagnosis.ContextLoss, i, i * 2));
        CaseResponse[] cases = [.. answered,
            new("failed", "Вопрос", CaseState.Failed, 3, null, "Unavailable", null, null, null, CaseDiagnosis.TechnicalFailure, null, null),
            new("pending", "Вопрос", CaseState.Pending, 1, null, null, null, null, null, null, null, null)];
        var metrics = RunMetrics.Calculate(cases);

        Assert.Equal(new RateMetric(1, 1), metrics.HitAt5);
        Assert.Equal(new RateMetric(0, 1), metrics.SourceInContext);
        Assert.Null(metrics.Refusal.Value);
        Assert.Equal(new CountMetric(1, 21), metrics.TechnicalFailures);
        Assert.Equal(new LatencyMetric(19, 20), metrics.SearchLatency);
        Assert.Equal(new LatencyMetric(38, 20), metrics.GenerationLatency);
    }

    internal static AnswerResponse Answer(string answer, int rank, bool inContext)
    {
        var source = new Chunk { ChunkId = "ticket", Markdown = SourceText };
        source.Sources.Add(new SourceSection { DocumentId = "membership", SectionId = "registration" });
        var response = new AnswerResponse { Answer = answer };
        response.RankedChunks.Add(new RankedChunk { Rank = rank, Chunk = source });
        if (inContext)
            response.ContextChunks.Add(source);
        return response;
    }
}
