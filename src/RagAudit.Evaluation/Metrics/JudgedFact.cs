using System.Text.Json;

namespace RagAudit.Evaluation.Metrics;

/// <summary>Извлечённое судьёй значение ожидаемого факта.</summary>
/// <param name="Key">Ключ ожидаемого факта.</param>
/// <param name="Observed">Извлечённое значение или JSON null при отсутствии однозначного значения.</param>
/// <param name="Matches">Совпадает ли извлечённый текст с эталоном по смыслу.</param>
/// <param name="Explanation">Объяснение судьи.</param>
public sealed record JudgedFact(string Key, JsonElement Observed, bool Matches, string Explanation);
