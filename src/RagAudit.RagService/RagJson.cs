using System.Text.Json;

namespace RagAudit.RagService;

/// <summary>Хранит настройки JSON для контекста и ответа модели.</summary>
internal static class RagJson
{
    /// <summary>Настройки имён полей и проверки обязательных значений JSON.</summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };
}
