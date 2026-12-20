using System.Text.Json;
using RagAudit.Evaluation.Metrics;
using RagAudit.Evaluation.Store.Entities.Enums;

namespace RagAudit.Evaluation.Api.Models;

/// <summary>Состояние вопроса, диагностический ответ RAG и окончательная ошибка.</summary>
/// <param name="CaseId">Идентификатор вопроса в наборе.</param>
/// <param name="Question">Текст вопроса для RAG Service.</param>
/// <param name="State">Состояние обработки вопроса.</param>
/// <param name="Attempt">Номер текущей или последней попытки, начиная с единицы.</param>
/// <param name="Result">Ответ RAG в формате JSON после успешной обработки.</param>
/// <param name="ErrorCode">Код окончательной ошибки, если обработка завершилась с ошибкой.</param>
/// <param name="CompletedAt">Время завершения обработки вопроса.</param>
/// <param name="Retrieval">Совпадения с эталоном для вопроса с ответом в корпусе.</param>
/// <param name="Assessment">Сохранённые оценки, объяснения и доказательства или код сбоя оценки.</param>
/// <param name="Diagnosis">Диагноз завершённого кейса.</param>
/// <param name="SearchMs">Длительность поиска в миллисекундах.</param>
/// <param name="GenerationMs">Длительность генерации в миллисекундах.</param>
internal sealed record CaseResponse(
    string CaseId, 
    string Question,
    CaseState State,
    int Attempt,
    JsonElement? Result, 
    string? ErrorCode,
    DateTimeOffset? CompletedAt,
    RetrievalAssessment? Retrieval,
    SavedAssessment? Assessment,
    CaseDiagnosis? Diagnosis,
    double? SearchMs,
    double? GenerationMs);