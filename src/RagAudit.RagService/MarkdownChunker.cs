using RagAudit.Datasets;
using RagAudit.RagService.Models;
using SharpToken;

namespace RagAudit.RagService;

/// <summary>Разбивает корпус на фрагменты с учётом лимита токенов.</summary>
internal sealed class MarkdownChunker
{
    /// <summary>Версия алгоритма разбиения, входящая в идентификатор индекса.</summary>
    public const string Revision = "markdown-cl100k-v1";
    private static readonly HashSet<string> NoSpecialTokens = new(StringComparer.Ordinal);
    private readonly GptEncoding _encoding = GptEncoding.GetEncoding("cl100k_base");

    /// <summary>Разбивает документы по порядку и сохраняет ссылки на их разделы.</summary>
    /// <param name="corpus">Снимок Markdown-корпуса.</param>
    /// <param name="tokenLimit">Максимальное число токенов во фрагменте.</param>
    public IEnumerable<CorpusChunk> Split(Corpus corpus, int tokenLimit)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(tokenLimit);
        foreach (var document in corpus.Documents)
        {
            var pending = string.Empty;
            var sources = new List<string>();
            var ordinal = 0;
            foreach (var section in document.Sections)
            {
                var markdown = $"## {section.Title}\n\n{section.Markdown}";
                if (pending.Length > 0)
                {
                    var combined = pending + "\n\n" + markdown;
                    if (Count(combined) <= tokenLimit)
                    {
                        pending = combined;
                        sources.Add(section.SectionId);
                        continue;
                    }

                    yield return new CorpusChunk($"{document.DocumentId}/{++ordinal}", pending, document.DocumentId, [.. sources]);
                    sources.Clear();
                }

                while (Count(markdown) > tokenLimit)
                {
                    var length = FindBoundary(markdown, tokenLimit);
                    yield return new CorpusChunk($"{document.DocumentId}/{++ordinal}", markdown[..length],
                        document.DocumentId, [section.SectionId]);
                    markdown = markdown[length..];
                }

                pending = markdown;
                sources.Add(section.SectionId);
            }

            if (pending.Length > 0)
                yield return new CorpusChunk($"{document.DocumentId}/{++ordinal}", pending, document.DocumentId, [.. sources]);
        }
    }

    /// <summary>Выбирает границу фрагмента внутри длинного раздела, сохраняя пары суррогатов UTF-16.</summary>
    /// <param name="text">Текст оставшейся части раздела.</param>
    /// <param name="tokenLimit">Максимальное число токенов во фрагменте.</param>
    private int FindBoundary(string text, int tokenLimit)
    {
        var length = text.Length;
        do
        {
            length /= 2;
            if (length > 0 && char.IsHighSurrogate(text[length - 1]))
                length--;
            if (length == 0)
                throw new InvalidDataException("Chunk size is too small to split the text without losing characters.");
        } while (Count(text[..length]) > tokenLimit);

        var whitespace = text.AsSpan(0, length).LastIndexOfAny(' ', '\n', '\t');
        return whitespace >= length / 2 && Count(text[..(whitespace + 1)]) <= tokenLimit ? whitespace + 1 : length;
    }

    /// <summary>Подсчитывает токены текста с кодировкой cl100k_base.</summary>
    /// <param name="text">Текст для подсчёта токенов.</param>
    private int Count(string text) => _encoding.CountTokens(text, disallowedSpecial: NoSpecialTokens);
}
