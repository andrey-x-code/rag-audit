namespace RagAudit.RagService.Exceptions;

/// <summary>Сообщает об отсутствующей или несовместимой конфигурации модели.</summary>
internal sealed class ModelConfigurationException(string message) : Exception(message);
