using System.Text.Json;
using System.Text.Json.Serialization;

namespace RagAudit.Datasets;

/// <summary>
/// Снимок корпуса с документами в порядке импорта.
/// </summary>
internal sealed record Corpus(Document[] Documents);

/// <summary>
/// Документ корпуса со стабильным идентификатором и упорядоченными разделами.
/// </summary>
internal sealed record Document(string DocumentId, string Title, Section[] Sections);

/// <summary>
/// Раздел документа с отдельными заголовком и текстом Markdown.
/// </summary>
internal sealed record Section(string SectionId, string Title, string Markdown);

/// <summary>
/// Эталонная ссылка на раздел по идентификаторам документа и раздела.
/// </summary>
internal readonly record struct Source(string DocumentId, string SectionId);

/// <summary>
/// Набор вопросов для оценки ответов по корпусу.
/// </summary>
internal sealed record QuestionSet(Question[] Cases);

/// <summary>
/// Вопрос с признаком наличия ответа в корпусе, ожидаемыми фактами и эталонными источниками.
/// </summary>
internal sealed record Question(
    string CaseId, 
    [property: JsonPropertyName("question")] string QuestionText, 
    bool HasAnswer,
    Fact[] ExpectedFacts,
    Source[] Sources);

/// <summary>
/// Ожидаемый факт с ключом и скалярным значением JSON.
/// </summary>
internal sealed record Fact(string Key, JsonElement Value);

/// <summary>
/// Настройки моделей, промпта, количества результатов поиска и размера фрагментов.
/// </summary>
internal sealed record Experiment(
    string EmbeddingModel, 
    string GenerationModel, 
    string Prompt, 
    int TopK, 
    int ChunkSizeTokens);

/// <summary>
/// Идентификаторы версий корпуса, набора вопросов и настроек эксперимента.
/// </summary>
internal sealed record Versions(string CorpusVersion, string QuestionSetVersion, string ExperimentVersion);

/// <summary>
/// Сохранённая запись прогона со временем создания и закреплёнными версиями.
/// </summary>
internal sealed record Run(Guid RunId, DateTimeOffset CreatedAt, Versions Versions);

/// <summary>
/// Контекст сериализации входных данных, снимков и записей прогонов.
/// </summary>
[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.SnakeCaseLower,
    AllowDuplicateProperties = false,
    RespectRequiredConstructorParameters = true, 
    RespectNullableAnnotations = true,
    UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    WriteIndented = true)]
[JsonSerializable(typeof(Corpus))]
[JsonSerializable(typeof(QuestionSet))]
[JsonSerializable(typeof(Experiment))]
[JsonSerializable(typeof(Versions))]
[JsonSerializable(typeof(Run))]
internal sealed partial class DatasetJson : JsonSerializerContext;
