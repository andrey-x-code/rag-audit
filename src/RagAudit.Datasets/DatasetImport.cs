using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace RagAudit.Datasets;

/// <summary>
/// Читает Markdown-корпус и проверяет разметку вопросов и настройки эксперимента.
/// </summary>
internal static partial class DatasetImport
{
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private const string IdPattern = "[a-z0-9]+(?:-[a-z0-9]+)*";

    /// <summary>
    /// Распознаёт допустимый идентификатор документа, раздела или вопроса.
    /// </summary>
    [GeneratedRegex(@"\A" + IdPattern + @"\z", RegexOptions.CultureInvariant)]
    private static partial Regex Identifier();

    /// <summary>
    /// Находит явный якорь и следующий за ним заголовок раздела.
    /// </summary>
    [GeneratedRegex("^<a id=\"(" + IdPattern + ")\"></a>\\n\\n## ([^\\n]+)\\n\\n", 
        RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex SectionHeader();

    /// <summary>
    /// Находит внутри текста раздела строки с якорями или заголовками первого и второго уровней.
    /// </summary>
    [GeneratedRegex(@"^(?:<a\b|##? )", RegexOptions.Multiline | RegexOptions.CultureInvariant)]
    private static partial Regex StructuralLine();

    /// <summary>
    /// Читает Markdown-файлы из указанной директории и проверяет уникальность идентификаторов документов.
    /// </summary>
    /// <param name="directory">Каталог с Markdown-файлами корпуса.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public static async Task<Corpus> ReadCorpusAsync(string directory, CancellationToken cancellationToken)
    {
        var documents = new List<Document>();
        var ids = new HashSet<string>(StringComparer.Ordinal);
        var paths = Directory.EnumerateFiles(directory)
            .Where(path => string.Equals(Path.GetExtension(path), ".md", StringComparison.OrdinalIgnoreCase))
            .Order(StringComparer.Ordinal);
        foreach (var path in paths)
        {
            var id = Path.GetFileNameWithoutExtension(path);
            RequireIdentifier(id, path);
            Require(ids.Add(id), $"Duplicate document ID '{id}' in {path}.");

            var bytes = await File.ReadAllBytesAsync(path, cancellationToken);
            var markdown = Utf8.GetString(bytes).TrimStart('\uFEFF').ReplaceLineEndings("\n").TrimEnd();
            documents.Add(ParseDocument(id, markdown, path));
        }

        Require(documents.Count > 0, $"No Markdown documents in {directory}.");
        return new Corpus([.. documents]);
    }

    /// <summary>
    /// Извлекает заголовок и разделы документа, проверяя их структуру и уникальность якорей.
    /// </summary>
    /// <param name="id">Идентификатор документа.</param>
    /// <param name="markdown">Нормализованный Markdown документа.</param>
    /// <param name="path">Путь к файлу для сообщений об ошибках.</param>
    private static Document ParseDocument(string id, string markdown, string path)
    {
        var headers = SectionHeader().Matches(markdown);
        Require(headers.Count > 0, $"No sections in {path}.");
        
        var titleLine = markdown[..headers[0].Index].TrimEnd('\n');
        Require(
            titleLine.StartsWith("# ", StringComparison.Ordinal) && !titleLine.Contains('\n') && !string.IsNullOrWhiteSpace(titleLine[2..]),
            $"Invalid document title in {path}.");

        var sectionIds = new HashSet<string>(StringComparer.Ordinal);
        var sections = new Section[headers.Count];
        for (var i = 0; i < headers.Count; i++)
        {
            var header = headers[i];
            
            var sectionId = header.Groups[1].Value;
            var title = header.Groups[2].Value.Trim();
            var end = i + 1 < headers.Count ? headers[i + 1].Index : markdown.Length;
            var body = markdown[(header.Index + header.Length)..end].Trim();
            
            Require(sectionIds.Add(sectionId), $"Duplicate section ID '{sectionId}' in {path}.");
            Require(
                title.Length > 0 && body.Length > 0 && !StructuralLine().IsMatch(body), 
                $"Invalid title, body or unanchored heading in {path}#{sectionId}.");
            
            sections[i] = new Section(sectionId, title, body);
        }

        return new Document(id, titleLine[2..].Trim(), sections);
    }

    /// <summary>
    /// Проверяет уникальность вопросов, согласованность разметки и наличие эталонных разделов в выбранном корпусе.
    /// </summary>
    /// <param name="questions">Набор вопросов с эталонной разметкой.</param>
    /// <param name="corpus">Снимок корпуса для проверки ссылок на разделы.</param>
    public static void Validate(QuestionSet questions, Corpus corpus)
    {
        Require(questions.Cases.Length > 0, "The question set is empty.");
        
        var knownSources = corpus.Documents
            .SelectMany(document => document.Sections.Select(section => new Source(document.DocumentId, section.SectionId)))
            .ToHashSet();
        var questionIds = new HashSet<string>(StringComparer.Ordinal);
        var questionTexts = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var question in questions.Cases)
        {
            Require(question is not null, "Question set contains a null case.");
            RequireIdentifier(question.CaseId, "question set");
            Require(questionIds.Add(question.CaseId), $"Duplicate case ID '{question.CaseId}'.");
            Require(!string.IsNullOrWhiteSpace(question.QuestionText), $"Empty question in '{question.CaseId}'.");
            Require(
                questionTexts.Add(string.Join(' ', question.QuestionText.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))),
                $"Duplicate question text in '{question.CaseId}'.");
            Require(question.HasAnswer
                ? question.ExpectedFacts.Length > 0 && question.Sources.Length > 0
                : question.ExpectedFacts.Length == 0 && question.Sources.Length == 0,
                $"Facts and sources must agree with has_answer in '{question.CaseId}'.");

            var factKeys = new HashSet<string>(StringComparer.Ordinal);
            foreach (var fact in question.ExpectedFacts)
            {
                Require(
                    !string.IsNullOrWhiteSpace(fact.Key) && IsFactValue(fact.Value), 
                    $"Expected a fact with a key and a scalar value in '{question.CaseId}'.");
                Require(factKeys.Add(fact.Key), $"Duplicate fact key '{fact.Key}' in '{question.CaseId}'.");
            }

            var usedSources = new HashSet<Source>();
            foreach (var source in question.Sources)
            {
                Require(knownSources.Contains(source),
                    $"Unknown section '{source.DocumentId}#{source.SectionId}' in '{question.CaseId}'.");
                Require(usedSources.Add(source),
                    $"Duplicate source '{source.DocumentId}#{source.SectionId}' in '{question.CaseId}'.");
            }
        }
    }

    /// <summary>
    /// Проверяет названия моделей, текст промпта и положительные значения настроек поиска и разбиения.
    /// </summary>
    /// <param name="experiment">Проверяемые настройки эксперимента.</param>
    public static void Validate(Experiment experiment)
    {
        Require(
            !string.IsNullOrWhiteSpace(experiment.Prompt) && 
            !string.IsNullOrWhiteSpace(experiment.EmbeddingModel) &&
            !string.IsNullOrWhiteSpace(experiment.GenerationModel) && 
            experiment is { TopK: > 0, ChunkSizeTokens: > 0 },
            "Experiment requires model names, a prompt, positive top_k and positive chunk_size_tokens.");
    }

    /// <summary>
    /// Определяет, является ли значение факта числом, логическим значением или непустой строкой.
    /// </summary>
    /// <param name="value">Проверяемое значение факта в формате JSON.</param>
    private static bool IsFactValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.True or JsonValueKind.False or JsonValueKind.Number => true,
        JsonValueKind.String => !string.IsNullOrWhiteSpace(value.GetString()),
        _ => false
    };

    /// <summary>
    /// Проверяет формат идентификатора и включает контекст в сообщение об ошибке.
    /// </summary>
    /// <param name="id">Проверяемый идентификатор.</param>
    /// <param name="context">Источник идентификатора для сообщения об ошибке.</param>
    private static void RequireIdentifier(string id, string context) => 
        Require(Identifier().IsMatch(id), $"Invalid identifier '{id}' in {context}.");

    /// <summary>
    /// Выбрасывает исключение с указанным сообщением при нарушении условия проверки.
    /// </summary>
    /// <param name="condition">Условие, которому должны удовлетворять данные.</param>
    /// <param name="message">Сообщение об ошибке при невыполнении условия.</param>
    private static void Require([System.Diagnostics.CodeAnalysis.DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition)
            throw new InvalidDataException(message);
    }
}
