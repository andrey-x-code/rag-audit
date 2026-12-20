namespace RagAudit.Evaluation.Metrics;

/// <summary>Сохранённая оценка ответа и сведения о сбое её получения.</summary>
/// <param name="JudgeVersion">Версия судьи.</param>
/// <param name="RubricVersion">Версия правил оценки.</param>
/// <param name="Retrieval">Совпадения с эталонными разделами, если их удалось проверить.</param>
/// <param name="Answer">Оценка ответа, если её удалось получить.</param>
/// <param name="ErrorCode">Код сбоя оценки, если он произошёл.</param>
public sealed record SavedAssessment(string JudgeVersion, string RubricVersion, RetrievalAssessment? Retrieval,
    AnswerAssessment? Answer, string? ErrorCode);
