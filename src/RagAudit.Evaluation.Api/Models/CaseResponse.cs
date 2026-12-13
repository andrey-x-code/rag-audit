using System.Text.Json;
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
internal sealed record CaseResponse(
    string CaseId, 
    string Question,
    CaseState State,
    int Attempt,
    JsonElement? Result, 
    string? ErrorCode,
    DateTimeOffset? CompletedAt);