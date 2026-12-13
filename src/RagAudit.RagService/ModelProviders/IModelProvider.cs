using RagAudit.RagService.Models;

namespace RagAudit.RagService.ModelProviders;

/// <summary>Определяет операции получения эмбеддингов и генерации ответа.</summary>
internal interface IModelProvider
{
    /// <summary>Версия провайдера, входящая в идентификатор индекса.</summary>
    string Revision { get; }

    /// <summary>Преобразует текст в эмбеддинг указанной моделью.</summary>
    /// <param name="model">Идентификатор модели эмбеддингов.</param>
    /// <param name="input">Текст для преобразования в эмбеддинг.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task<float[]> EmbedAsync(string model, string input, CancellationToken cancellationToken);

    /// <summary>Генерирует ответ по вопросу и переданному контексту.</summary>
    /// <param name="model">Идентификатор модели генерации.</param>
    /// <param name="prompt">Системная инструкция для генерации.</param>
    /// <param name="input">Вопрос и контекст для ответа.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    Task<ModelAnswer> GenerateAsync(string model, string prompt, GenerationInput input, CancellationToken cancellationToken);
}
