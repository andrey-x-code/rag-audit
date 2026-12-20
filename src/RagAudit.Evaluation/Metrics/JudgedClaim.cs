namespace RagAudit.Evaluation.Metrics;

/// <summary>Утверждение и доказательства, возвращённые судьёй.</summary>
/// <param name="Text">Дословный текст утверждения из ответа.</param>
/// <param name="Explanation">Объяснение судьи.</param>
/// <param name="Evidence">Цитаты из контекста, которыми судья подтверждает утверждение.</param>
public sealed record JudgedClaim(string Text, string Explanation, Evidence[] Evidence);
