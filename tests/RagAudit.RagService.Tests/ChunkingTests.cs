using CsCheck;
using RagAudit.Datasets;
using RagAudit.RagService;
using SharpToken;
using Xunit;

namespace RagAudit.RagService.Tests;

public sealed class ChunkingTests
{
    [Fact]
    public void Chunking_preserves_section_text_and_respects_the_token_budget()
    {
        var chunker = new MarkdownChunker();
        var encoding = GptEncoding.GetEncoding("cl100k_base");
        var inputs = from size in Gen.Int[16, 120]
                     from words in Gen.Int[0, 5].Array[1, 300]
                     select (size, words);
        string[] vocabulary = ["каталог ", "📚 ", "café ", "тариф\n", "源", "abc-def "];

        inputs.Sample(input =>
        {
            var (size, words) = input;
            var body = string.Concat(words.Select(word => vocabulary[word]));
            var corpus = new Corpus([new Document("doc", "Document", [new Section("source", "Title", body)])]);
            var chunks = chunker.Split(corpus, size).ToArray();

            Assert.Equal("## Title\n\n" + body, string.Concat(chunks.Select(chunk => chunk.Markdown)));
            Assert.Equal(chunks.Length, chunks.Select(chunk => chunk.Id).Distinct().Count());
            Assert.Equal(chunks.Select(chunk => chunk.Id), chunker.Split(corpus, size).Select(chunk => chunk.Id));
            Assert.All(chunks, chunk =>
            {
                Assert.Equal("doc", chunk.DocumentId);
                Assert.Equal("source", Assert.Single(chunk.SectionIds));
                Assert.InRange(encoding.CountTokens(chunk.Markdown), 1, size);
            });
        }, iter: 200);
    }

    [Fact]
    public void Combined_sections_keep_both_source_ids()
    {
        var corpus = new Corpus([new Document("doc", "Document", [
            new Section("first", "First", "One."), new Section("second", "Second", "Two.")])]);
        var chunk = Assert.Single(new MarkdownChunker().Split(corpus, 400));
        Assert.Equal(new[] { "first", "second" }, chunk.SectionIds);
        Assert.Equal("## First\n\nOne.\n\n## Second\n\nTwo.", chunk.Markdown);
    }
}
