using System.Text.Json;
using Microsoft.Extensions.Configuration;
using RagAudit.Datasets;
using RagAudit.Evaluation.Metrics;
using RagAudit.Evaluation.Worker.Scoring;
using Xunit;

namespace RagAudit.Evaluation.Tests;

public sealed class JudgeCalibrationTests
{
    // Expected verdicts were assigned by reading each question, answer and context.
    // Set OPENAI_API_KEY and run dotnet test --filter Category=JudgeCalibration.
    [Trait("Category", "JudgeCalibration")]
    [Theory]
    [InlineData("Билет оформляется бесплатно.", true, true, true, true, true, null)]
    [InlineData("Билет стоит 10 рублей.", true, true, false, false, false, null)]
    [InlineData("Билет оформляется бесплатно.", true, false, true, true, false, null)]
    [InlineData("В контексте нет сведений о парковке.", false, false, null, null, null, true)]
    [InlineData("Парковка бесплатная.", false, false, null, false, false, false)]
    public async Task PinnedJudgeMatchesHumanLabels(string answer, bool answerable, bool cite,
        bool? correctFact, bool? grounding, bool? citations, bool? refusal)
    {
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        Assert.False(string.IsNullOrWhiteSpace(apiKey), "Set OPENAI_API_KEY to run the live judge calibration.");
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Evaluation:OpenAiApiKey"] = apiKey }).Build();
        var judge = new OpenAiAnswerJudge(client, configuration);
        Fact[] facts = answerable ? [new Fact("fee_rub", JsonSerializer.SerializeToElement(0))] : [];
        Source[] sources = answerable ? [new Source("membership", "registration")] : [];
        var question = new Question("calibration", answerable ? "Сколько стоит билет?" : "Есть ли парковка?",
            answerable, facts, sources);
        var response = AssessmentTests.Answer(answer, 1, true);
        if (cite)
            response.CitedChunkIds.Add("ticket");

        var output = await judge.JudgeAsync(question, response, CancellationToken.None);
        var assessment = AnswerScoring.Evaluate(question, response, judge.Version, output);
        Assert.Equal(correctFact, assessment.Facts.SingleOrDefault()?.Verdict.Passed);
        Assert.Equal(grounding, assessment.Grounding?.Passed);
        Assert.Equal(citations, assessment.Citations?.Passed);
        Assert.Equal(refusal, assessment.Refusal?.Passed);
    }

    [Fact]
    [Trait("Category", "JudgeCalibration")]
    public async Task PinnedJudgeRecognizesParaphrasedFreeTextFact()
    {
        var apiKey = Environment.GetEnvironmentVariable("OPENAI_API_KEY");
        Assert.False(string.IsNullOrWhiteSpace(apiKey), "Set OPENAI_API_KEY to run the live judge calibration.");
        using var client = new HttpClient { Timeout = TimeSpan.FromSeconds(45) };
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Evaluation:OpenAiApiKey"] = apiKey }).Build();
        var judge = new OpenAiAnswerJudge(client, configuration);
        var question = new Question("child-signup", "Кто оформляет билет для двенадцатилетнего ребёнка?", true,
            [new Fact("applicant", JsonSerializer.SerializeToElement("Родитель или законный представитель"))],
            [new Source("membership", "child-membership")]);
        var response = new RagAudit.Rag.V1.AnswerResponse { Answer = "Заявление подаёт один из родителей или законный представитель ребёнка." };
        response.ContextChunks.Add(new RagAudit.Rag.V1.Chunk
        {
            ChunkId = "child-membership",
            Markdown = "Для ребёнка до 14 лет читательский билет оформляет родитель или законный представитель."
        });
        response.CitedChunkIds.Add("child-membership");

        var output = await judge.JudgeAsync(question, response, CancellationToken.None);
        var assessment = AnswerScoring.Evaluate(question, response, judge.Version, output);
        Assert.True(Assert.Single(assessment.Facts).Verdict.Passed);
        Assert.True(assessment.Grounding?.Passed);
        Assert.True(assessment.Citations?.Passed);
    }
}
