namespace RagAudit.Evaluation.Metrics;

/// <summary>Итоговая оценка фактов, подтверждённости утверждений контекстом, цитат и отказа.</summary>
/// <param name="JudgeVersion">Версия судьи.</param>
/// <param name="RubricVersion">Версия правил оценки.</param>
/// <param name="Facts">Результаты проверок ожидаемых фактов.</param>
/// <param name="Claims">Оценки утверждений ответа.</param>
/// <param name="Grounding">Вердикт о подтверждённости утверждений контекстом, если есть утверждения.</param>
/// <param name="Citations">Вердикт о корректности цитат, если есть утверждения или цитаты.</param>
/// <param name="Refusal">Вердикт об отказе для вопроса без ответа в корпусе.</param>
public sealed record AnswerAssessment(string JudgeVersion, string RubricVersion, FactAssessment[] Facts,
    ClaimAssessment[] Claims, Verdict? Grounding, Verdict? Citations, Verdict? Refusal);
