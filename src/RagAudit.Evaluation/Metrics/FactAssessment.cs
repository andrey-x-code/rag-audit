using System.Text.Json;

namespace RagAudit.Evaluation.Metrics;

/// <summary>Оценка ожидаемого структурированного факта.</summary>
/// <param name="Key">Ключ ожидаемого факта.</param>
/// <param name="Expected">Эталонное значение.</param>
/// <param name="Observed">Значение, извлечённое из ответа.</param>
/// <param name="Verdict">Результат проверки значения.</param>
public sealed record FactAssessment(string Key, JsonElement Expected, JsonElement Observed, Verdict Verdict);
