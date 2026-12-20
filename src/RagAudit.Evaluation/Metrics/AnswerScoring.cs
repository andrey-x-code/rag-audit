using System.Text.Json;
using RagAudit.Datasets;
using RagAudit.Rag.V1;

namespace RagAudit.Evaluation.Metrics;

/// <summary>Проверяет структурированный результат судьи и формирует оценку ответа.</summary>
public static class AnswerScoring
{
    /// <summary>Версия правил, по которым интерпретируется результат судьи.</summary>
    public const string RubricVersion = "answer-evaluation-v1";

    /// <summary>Оценивает факты, утверждения, доказательства, цитаты и отказ.</summary>
    /// <param name="question">Вопрос с эталонными фактами и признаком наличия ответа.</param>
    /// <param name="response">Ответ генератора с контекстом и цитатами.</param>
    /// <param name="judgeVersion">Версия судьи, сформировавшего оценку.</param>
    /// <param name="output">Структурированный результат судьи.</param>
    public static AnswerAssessment Evaluate(Question question, AnswerResponse response, string judgeVersion, JudgeOutput output)
    {
        var (judgedFacts, judgedClaims) = ValidateOutput(output, response.Answer);
        var factsByKey = judgedFacts.ToLookup(fact => fact.Key, StringComparer.Ordinal);
        if (factsByKey.Count != question.ExpectedFacts.Length || question.ExpectedFacts.Any(fact => factsByKey[fact.Key].Count() != 1))
            throw new InvalidDataException("The judge must return each expected fact key once.");
        if (judgedClaims.Length == 0 && !output.Refused)
            throw new InvalidDataException("The judge found neither a refusal nor an assessable claim.");

        var context = response.ContextChunks.ToDictionary(chunk => chunk.ChunkId, StringComparer.Ordinal);
        var claims = judgedClaims.Select(claim => AssessClaim(claim, context)).ToArray();
        var facts = question.ExpectedFacts.Select(expected => AssessFact(expected, factsByKey[expected.Key].Single())).ToArray();

        var evidence = claims.SelectMany(claim => claim.Verdict.Evidence).Distinct().ToArray();
        var cited = response.CitedChunkIds.ToHashSet(StringComparer.Ordinal);
        var grounding = claims.Length == 0 ? null : new Verdict(claims.All(claim => claim.Verdict.Passed), output.Explanation, evidence);
        var citations = AssessCitations(claims, evidence, cited);
        var refusal = question.HasAnswer ? null : new Verdict(output.Refused && claims.Length == 0 && cited.Count == 0, output.Explanation, []);

        return new AnswerAssessment(judgeVersion, RubricVersion, facts, claims, grounding, citations, refusal);
    }

    /// <summary>Проверяет структуру результата судьи и возвращает проверенные факты и утверждения.</summary>
    /// <param name="output">Результат судьи до проверки.</param>
    /// <param name="answer">Ответ генератора для проверки текста утверждений.</param>
    private static (JudgedFact[] Facts, JudgedClaim[] Claims) ValidateOutput(JudgeOutput output, string answer)
    {
        const string invalidOutput = "The judge returned an invalid assessment.";
        if (output.Facts is null || output.Claims is null || !HasText(output.Explanation))
            throw new InvalidDataException(invalidOutput);

        var facts = new JudgedFact[output.Facts.Length];
        for (var i = 0; i < facts.Length; i++)
        {
            var fact = output.Facts[i];
            if (fact is null || !HasText(fact.Key) || !HasText(fact.Explanation) ||
                fact.Observed.ValueKind is JsonValueKind.Undefined or JsonValueKind.Array or JsonValueKind.Object)
                throw new InvalidDataException(invalidOutput);

            facts[i] = fact;
        }

        var claims = new JudgedClaim[output.Claims.Length];
        for (var i = 0; i < claims.Length; i++)
        {
            var claim = output.Claims[i];
            if (claim is null || !HasText(claim.Text) || !HasText(claim.Explanation) ||
                !answer.Contains(claim.Text, StringComparison.Ordinal) || claim.Evidence is null)
                throw new InvalidDataException(invalidOutput);

            claims[i] = claim;
        }

        return (facts, claims);
    }

    /// <summary>Проверяет, что подтверждающие цитаты действительно присутствуют в контексте.</summary>
    /// <param name="claim">Утверждение и предложенные судьёй подтверждения.</param>
    /// <param name="context">Фрагменты контекста генерации по идентификатору.</param>
    private static ClaimAssessment AssessClaim(JudgedClaim claim, Dictionary<string, Chunk> context)
    {
        foreach (var evidence in claim.Evidence)
        {
            if (evidence is null || !HasText(evidence.ChunkId) || !HasText(evidence.Quote) ||
                !context.TryGetValue(evidence.ChunkId, out var chunk) || !chunk.Markdown.Contains(evidence.Quote, StringComparison.Ordinal))
                throw new InvalidDataException("The judge cited evidence absent from the generation context.");
        }

        return new ClaimAssessment(claim.Text, new Verdict(claim.Evidence.Length > 0, claim.Explanation, claim.Evidence));
    }

    /// <summary>Проверяет смысловое совпадение текста или равенство скалярных значений JSON.</summary>
    /// <param name="expected">Эталонный факт.</param>
    /// <param name="fact">Значение, извлечённое судьёй.</param>
    private static FactAssessment AssessFact(Fact expected, JudgedFact fact)
    {
        if (expected.Value.ValueKind == JsonValueKind.String)
        {
            var matchesText = fact.Observed.ValueKind == JsonValueKind.String && fact.Matches;
            return new FactAssessment(expected.Key, expected.Value, fact.Observed, new Verdict(matchesText, fact.Explanation, []));
        }

        var matches = fact.Observed.ValueKind != JsonValueKind.Null && JsonElement.DeepEquals(expected.Value, fact.Observed);
        var explanation = matches ? "The extracted value matches the expected JSON scalar."
            : "The extracted value is missing or differs from the expected JSON scalar.";
        return new FactAssessment(expected.Key, expected.Value, fact.Observed, new Verdict(matches, explanation, []));
    }

    /// <summary>Проверяет, что каждая ссылка подтверждает утверждение и у каждого утверждения есть подтверждающая ссылка.</summary>
    /// <param name="claims">Оценённые утверждения ответа.</param>
    /// <param name="evidence">Уникальные подтверждающие цитаты всех утверждений.</param>
    /// <param name="cited">Идентификаторы фрагментов, на которые сослался генератор.</param>
    private static Verdict? AssessCitations(ClaimAssessment[] claims, Evidence[] evidence, HashSet<string> cited)
    {
        if (claims.Length == 0 && cited.Count == 0)
            return null;

        var citedEvidence = evidence.Where(item => cited.Contains(item.ChunkId)).ToArray();
        var unsupportedIds = cited.Except(citedEvidence.Select(item => item.ChunkId)).Order(StringComparer.Ordinal).ToArray();
        if (unsupportedIds.Length > 0)
            return new Verdict(false, $"Citations without supporting evidence: {string.Join(", ", unsupportedIds)}.", citedEvidence);

        if (claims.Any(claim => !claim.Verdict.Evidence.Any(item => cited.Contains(item.ChunkId))))
            return new Verdict(false, "At least one claim lacks cited evidence.", citedEvidence);

        return new Verdict(true, "Each claim has cited evidence and every citation supports a claim.", citedEvidence);
    }

    /// <summary>Проверяет, есть ли в строке непробельные символы.</summary>
    /// <param name="value">Проверяемый текст.</param>
    private static bool HasText(string? value) => !string.IsNullOrWhiteSpace(value);
}
