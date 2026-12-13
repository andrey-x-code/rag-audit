using System.Text.Json;
using System.Text.Json.Serialization;

namespace RagAudit.Datasets;

/// <summary>
/// Снимок корпуса с документами в порядке импорта.
/// </summary>
/// <param name="Documents">Документы в порядке импорта.</param>
public sealed record Corpus(Document[] Documents);

/// <summary>
/// Документ корпуса со стабильным идентификатором и упорядоченными разделами.
/// </summary>
/// <param name="DocumentId">Стабильный идентификатор документа.</param>
/// <param name="Title">Заголовок документа.</param>
/// <param name="Sections">Разделы в порядке их следования в документе.</param>
public sealed record Document(string DocumentId, string Title, Section[] Sections);

/// <summary>
/// Раздел документа с отдельными заголовком и текстом Markdown.
/// </summary>
/// <param name="SectionId">Стабильный идентификатор раздела внутри документа.</param>
/// <param name="Title">Заголовок раздела.</param>
/// <param name="Markdown">Текст раздела в формате Markdown.</param>
public sealed record Section(string SectionId, string Title, string Markdown);

/// <summary>
/// Эталонная ссылка на раздел по идентификаторам документа и раздела.
/// </summary>
/// <param name="DocumentId">Идентификатор документа с подтверждением ответа.</param>
/// <param name="SectionId">Идентификатор подтверждающего раздела.</param>
internal readonly record struct Source(string DocumentId, string SectionId);

/// <summary>
/// Набор вопросов для оценки ответов по корпусу.
/// </summary>
/// <param name="Cases">Вопросы и их эталонная разметка.</param>
internal sealed record QuestionSet(Question[] Cases);

/// <summary>
/// Вопрос с признаком наличия ответа в корпусе, ожидаемыми фактами и эталонными источниками.
/// </summary>
/// <param name="CaseId">Уникальный идентификатор вопроса.</param>
/// <param name="QuestionText">Текст вопроса.</param>
/// <param name="HasAnswer">Признак того, что в корпусе есть ответ.</param>
/// <param name="ExpectedFacts">Ожидаемые факты в ответе.</param>
/// <param name="Sources">Ссылки на подтверждающие разделы.</param>
internal sealed record Question(
    string CaseId, 
    [property: JsonPropertyName("question")] string QuestionText, 
    bool HasAnswer,
    Fact[] ExpectedFacts,
    Source[] Sources);

/// <summary>
/// Ожидаемый факт с ключом и скалярным значением JSON.
/// </summary>
/// <param name="Key">Название ожидаемого факта.</param>
/// <param name="Value">Эталонное скалярное значение JSON.</param>
internal sealed record Fact(string Key, JsonElement Value);

/// <summary>
/// Настройки моделей, промпта, количества результатов поиска и размера фрагментов.
/// </summary>
/// <param name="EmbeddingModel">Идентификатор модели эмбеддингов.</param>
/// <param name="GenerationModel">Идентификатор модели генерации.</param>
/// <param name="Prompt">Системная инструкция для генерации.</param>
/// <param name="TopK">Максимальное число результатов поиска.</param>
/// <param name="ChunkSizeTokens">Максимальный размер фрагмента в токенах.</param>
public sealed record Experiment(
    string EmbeddingModel, 
    string GenerationModel, 
    string Prompt, 
    int TopK, 
    int ChunkSizeTokens);

/// <summary>
/// Идентификаторы версий корпуса, набора вопросов и настроек эксперимента.
/// </summary>
/// <param name="CorpusVersion">Идентификатор снимка корпуса.</param>
/// <param name="QuestionSetVersion">Идентификатор снимка набора вопросов.</param>
/// <param name="ExperimentVersion">Идентификатор снимка эксперимента.</param>
internal sealed record Versions(string CorpusVersion, string QuestionSetVersion, string ExperimentVersion);

/// <summary>
/// Сохранённая запись прогона со временем создания и закреплёнными версиями.
/// </summary>
/// <param name="RunId">Идентификатор прогона.</param>
/// <param name="CreatedAt">Время создания прогона.</param>
/// <param name="Versions">Версии данных и настроек, закреплённые за прогоном.</param>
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
