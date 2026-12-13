using System.Text.Json;
using Grpc.Core;
using Grpc.Net.Client;
using RagAudit.Rag.V1;
using Xunit;
using Xunit.Abstractions;

namespace RagAudit.RagService.Tests;

public sealed class RagGrpcTests(ITestOutputHelper output)
{
    internal const string GrpcUrl = "RAG_TEST_GRPC_URL";
    internal const string CorpusVersion = "RAG_TEST_CORPUS_VERSION";
    internal const string Experiment400 = "RAG_TEST_EXPERIMENT_400";
    internal const string Experiment800 = "RAG_TEST_EXPERIMENT_800";

    [RagIntegrationFact]
    [Trait("Category", "Integration")]
    public async Task Same_question_returns_cited_context_from_each_published_index()
    {
        var grpcUrl = Require(GrpcUrl);
        var corpus = Require(CorpusVersion);
        var experiment400 = Require(Experiment400);
        var experiment800 = Require(Experiment800);
        using var channel = GrpcChannel.ForAddress(grpcUrl);
        var client = new RagAudit.Rag.V1.Rag.RagClient(channel);
        var deadline = DateTime.UtcNow.AddMinutes(2);
        const string question = "На сколько календарных дней можно продлить срок выдачи книги?";

        var build400 = new BuildIndexRequest { CorpusVersion = corpus, ExperimentVersion = experiment400 };
        var build800 = new BuildIndexRequest { CorpusVersion = corpus, ExperimentVersion = experiment800 };
        var results = await Task.WhenAll(
            client.BuildIndexAsync(build400, deadline: deadline).ResponseAsync,
            client.BuildIndexAsync(build800, deadline: deadline).ResponseAsync,
            client.BuildIndexAsync(build400, deadline: deadline).ResponseAsync);
        Assert.Equal(results[0], results[2]);
        Assert.NotEqual(results[0].IndexVersion, results[1].IndexVersion);
        Assert.True(results[0].ChunkCount > results[1].ChunkCount);

        foreach (var index in results.Take(2))
        {
            var request = new AnswerRequest { IndexVersion = index.IndexVersion, Question = question };
            var answer = await client.AnswerAsync(request, deadline: deadline);
            Assert.Equal(index.IndexVersion, answer.IndexVersion);
            Assert.Equal(5, answer.RankedChunks.Count);
            Assert.Equal(Enumerable.Range(1, 5), answer.RankedChunks.Select(hit => hit.Rank));
            var distances = answer.RankedChunks.Select(hit => hit.CosineDistance).ToArray();
            Assert.Equal(distances.Order(), distances);
            Assert.Equal(answer.RankedChunks.Select(hit => hit.Chunk), answer.ContextChunks);
            using var context = JsonDocument.Parse(answer.ContextJson);
            Assert.Equal(answer.ContextChunks.Count, context.RootElement.GetArrayLength());
            foreach (var (chunk, json) in answer.ContextChunks.Zip(context.RootElement.EnumerateArray()))
            {
                Assert.Equal(chunk.ChunkId, json.GetProperty("id").GetString());
                Assert.Equal(chunk.Markdown, json.GetProperty("markdown").GetString());
            }

            var citation = Assert.Single(answer.CitedChunkIds);
            var citedChunk = Assert.Single(answer.ContextChunks, chunk => chunk.ChunkId == citation);
            Assert.Contains(citedChunk.Sources, source => source is { DocumentId: "loans", SectionId: "renewals" });
            Assert.Contains("14 календарных дней", answer.Answer);
            Assert.True(answer.SearchMs >= 0 && answer.GenerationMs >= 0);
            output.WriteLine($"{index.ChunkCount} chunks / {index.IndexVersion}: {answer.Answer}");
        }

        var missing = new AnswerRequest { IndexVersion = new string('0', 64), Question = question };
        var error = await Assert.ThrowsAsync<RpcException>(() => client.AnswerAsync(missing, deadline: deadline).ResponseAsync);
        Assert.Equal(StatusCode.NotFound, error.StatusCode);
    }

    private static string Require(string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new InvalidOperationException($"Set {name} before running the gRPC integration test.")
            : value;
    }
}

/// <summary>Включает интеграционный тест, когда задан хотя бы один параметр его окружения.</summary>
internal sealed class RagIntegrationFactAttribute : FactAttribute
{
    public RagIntegrationFactAttribute()
    {
        string[] settings = [RagGrpcTests.GrpcUrl, RagGrpcTests.CorpusVersion, RagGrpcTests.Experiment400, RagGrpcTests.Experiment800];
        if (settings.All(name => string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable(name))))
        {
            Skip = "Set RAG_TEST_GRPC_URL, RAG_TEST_CORPUS_VERSION, RAG_TEST_EXPERIMENT_400 and RAG_TEST_EXPERIMENT_800 to enable the gRPC integration test.";
        }
    }
}
