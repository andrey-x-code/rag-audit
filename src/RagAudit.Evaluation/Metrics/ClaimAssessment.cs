namespace RagAudit.Evaluation.Metrics;

/// <summary>Оценка отдельного утверждения ответа.</summary>
/// <param name="Claim">Дословный текст утверждения из ответа.</param>
/// <param name="Verdict">Результат проверки по контексту.</param>
public sealed record ClaimAssessment(string Claim, Verdict Verdict);
