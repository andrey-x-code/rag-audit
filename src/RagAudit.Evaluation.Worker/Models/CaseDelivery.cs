namespace RagAudit.Evaluation.Worker.Models;

/// <summary>Ключ задания и номер попытки в сообщении RabbitMQ.</summary>
/// <param name="RunId">Идентификатор прогона.</param>
/// <param name="CaseId">Идентификатор вопроса.</param>
/// <param name="Attempt">Номер доставленной попытки.</param>
public sealed record CaseDelivery(Guid RunId, string CaseId, int Attempt);