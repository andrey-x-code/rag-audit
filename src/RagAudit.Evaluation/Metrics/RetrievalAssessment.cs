using RagAudit.Datasets;
using RagAudit.Rag.V1;

namespace RagAudit.Evaluation.Metrics;

/// <summary>Совпадения с эталонными разделами в первых пяти результатах и в контексте.</summary>
/// <param name="TopFiveEvidence">Идентификаторы совпавших фрагментов в первых пяти результатах поиска.</param>
/// <param name="ContextEvidence">Идентификаторы совпавших фрагментов в контексте генерации.</param>
public sealed record RetrievalAssessment(string[] TopFiveEvidence, string[] ContextEvidence)
{
    /// <summary>Указывает, найден ли эталонный раздел среди первых пяти результатов поиска.</summary>
    public bool HitAt5 => TopFiveEvidence.Length > 0;

    /// <summary>Указывает, попал ли эталонный раздел в контекст, переданный генератору.</summary>
    public bool SourceInContext => ContextEvidence.Length > 0;

    /// <summary>Сопоставляет результаты поиска и контекст с эталонными разделами вопроса.</summary>
    /// <param name="question">Вопрос с эталонными разделами.</param>
    /// <param name="response">Результаты поиска и фактический контекст генерации.</param>
    public static RetrievalAssessment? Evaluate(Question question, AnswerResponse response)
    {
        if (!question.HasAnswer)
            return null;

        var expected = question.Sources.ToHashSet();
        return new RetrievalAssessment(
            FindMatches(response.RankedChunks.Where(item => item.Rank is >= 1 and <= 5).Select(item => item.Chunk), expected),
            FindMatches(response.ContextChunks, expected));
    }

    /// <summary>Возвращает уникальные идентификаторы фрагментов, связанных с эталонными разделами.</summary>
    /// <param name="chunks">Фрагменты для проверки.</param>
    /// <param name="expected">Множество эталонных разделов.</param>
    private static string[] FindMatches(IEnumerable<Chunk> chunks, HashSet<Source> expected) => chunks
        .Where(chunk => chunk.Sources.Any(source => expected.Contains(new Source(source.DocumentId, source.SectionId))))
        .Select(chunk => chunk.ChunkId)
        .Distinct(StringComparer.Ordinal)
        .ToArray();
}
