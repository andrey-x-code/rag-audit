using System.Net;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using RagAudit.Datasets;
using RagAudit.Evaluation.Metrics;
using RagAudit.Evaluation.Worker.Scoring;
using RagAudit.Rag.V1;
using Xunit;

namespace RagAudit.Evaluation.Tests;

public sealed class OpenAiAnswerJudgeTests
{
    [Fact]
    public async Task SendsPinnedModelAndActualContextAndReadsJudgment()
    {
        const string answer = "Билет оформляется бесплатно.";
        const string quote = "Читательский билет оформляется бесплатно.";
        var response = AssessmentTests.Answer(answer, 5, true);
        response.RankedChunks.Add(new RankedChunk
        {
            Rank = 1,
            Chunk = new Chunk { ChunkId = "outside-context", Markdown = "Другой фрагмент." }
        });
        response.CitedChunkIds.Add("ticket");
        var question = new Question("ticket-cost", "Сколько стоит билет?", true,
            [new Fact("fee_rub", JsonSerializer.SerializeToElement(0))], [new Source("membership", "registration")]);
        using var client = new HttpClient(new StubHandler(async (request, cancellationToken) =>
        {
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(new Uri("https://api.openai.com/v1/chat/completions"), request.RequestUri);
            Assert.Equal("Bearer", request.Headers.Authorization?.Scheme);
            Assert.Equal("test-key", request.Headers.Authorization?.Parameter);
            using var body = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
            Assert.Equal("gpt-4.1-mini-2025-04-14", body.RootElement.GetProperty("model").GetString());
            var messages = body.RootElement.GetProperty("messages");
            using var input = JsonDocument.Parse(messages[1].GetProperty("content").GetString()!);
            var context = Assert.Single(input.RootElement.GetProperty("context").EnumerateArray());
            Assert.Equal("ticket", context.GetProperty("chunkId").GetString());
            Assert.Equal(quote, context.GetProperty("markdown").GetString());
            Assert.Equal(answer, input.RootElement.GetProperty("answer").GetString());
            var fact = Assert.Single(input.RootElement.GetProperty("facts").EnumerateArray());
            Assert.Equal("number", fact.GetProperty("type").GetString());
            Assert.Equal(JsonValueKind.Null, fact.GetProperty("reference").ValueKind);

            var judgment = JsonSerializer.Serialize(new
            {
                facts = new[] { new { key = "fee_rub", observed = 0, matches = true, explanation = "Бесплатно." } },
                claims = new[] { new { text = answer, explanation = "Подтверждено.", evidence = new[] { new { chunkId = "ticket", quote } } } },
                refused = false,
                explanation = "Ответ подтверждён."
            });
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(JsonSerializer.Serialize(new { choices = new[] { new { message = new { content = judgment } } } }),
                    Encoding.UTF8, "application/json")
            };
        }));
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(
            new Dictionary<string, string?> { ["Evaluation:OpenAiApiKey"] = "test-key" }).Build();
        var judge = new OpenAiAnswerJudge(client, configuration);

        var output = await judge.JudgeAsync(question, response, CancellationToken.None);
        var assessment = AnswerScoring.Evaluate(question, response, judge.Version, output);

        Assert.True(Assert.Single(assessment.Facts).Verdict.Passed);
        Assert.True(assessment.Grounding?.Passed);
        Assert.True(assessment.Citations?.Passed);
        Assert.Equal(quote, Assert.Single(assessment.Citations!.Evidence).Quote);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            respond(request, cancellationToken);
    }
}
