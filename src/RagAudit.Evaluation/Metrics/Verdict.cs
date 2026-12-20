namespace RagAudit.Evaluation.Metrics;

/// <summary>Вердикт проверки с объяснением и подтверждающими фрагментами.</summary>
/// <param name="Passed">Пройдена ли проверка.</param>
/// <param name="Explanation">Объяснение результата проверки.</param>
/// <param name="Evidence">Подтверждающие фрагменты, если они есть.</param>
public sealed record Verdict(bool Passed, string Explanation, Evidence[] Evidence);
