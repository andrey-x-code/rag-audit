namespace RagAudit.Evaluation.Metrics;

/// <summary>Структурированный ответ LLM-судьи.</summary>
/// <param name="Facts">Факты, извлечённые судьёй.</param>
/// <param name="Claims">Утверждения, выделенные судьёй.</param>
/// <param name="Refused">Сообщил ли ответ об отсутствии сведений в контексте.</param>
/// <param name="Explanation">Общее объяснение оценки.</param>
public sealed record JudgeOutput(JudgedFact?[]? Facts, JudgedClaim?[]? Claims, bool Refused, string Explanation);
