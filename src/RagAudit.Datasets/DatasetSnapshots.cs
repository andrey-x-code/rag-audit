namespace RagAudit.Datasets;

/// <summary>Читает снимки корпуса и эксперимента, сохранённые командой импорта.</summary>
/// <param name="root">Путь к корневому каталогу хранилища снимков.</param>
public sealed class DatasetSnapshots(string root)
{
    private readonly VersionStore store = new(root);

    /// <summary>Загружает вопросы и проверяет их эталонные ссылки по выбранному корпусу.</summary>
    /// <param name="corpusVersion">Версия корпуса.</param>
    /// <param name="questionSetVersion">Версия набора вопросов.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<IReadOnlyList<DatasetCase>> ReadCasesAsync(string corpusVersion, string questionSetVersion,
        CancellationToken cancellationToken = default)
    {
        var questions = await ReadQuestionsAsync(corpusVersion, questionSetVersion, cancellationToken);
        return questions.Select(question => new DatasetCase(question.CaseId, question.QuestionText)).ToArray();
    }

    /// <summary>Читает эталонные вопросы и проверяет их ссылки по закреплённому корпусу.</summary>
    public async Task<IReadOnlyList<Question>> ReadQuestionsAsync(string corpusVersion, string questionSetVersion,
        CancellationToken cancellationToken = default)
    {
        var corpus = await ReadCorpusAsync(corpusVersion, cancellationToken);
        var questions = await store.ReadVersionAsync("question-sets", questionSetVersion, DatasetJson.Default.QuestionSet,
            cancellationToken);
        DatasetImport.Validate(questions, corpus);
        return questions.Cases;
    }

    /// <summary>Загружает снимок корпуса после проверки контрольной суммы.</summary>
    /// <param name="version">Контрольная сумма запрошенного снимка в формате SHA-256.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public Task<Corpus> ReadCorpusAsync(string version, CancellationToken cancellationToken = default) =>
        store.ReadVersionAsync("corpora", version, DatasetJson.Default.Corpus, cancellationToken);

    /// <summary>Загружает снимок эксперимента и проверяет его настройки.</summary>
    /// <param name="version">Контрольная сумма запрошенного снимка в формате SHA-256.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<Experiment> ReadExperimentAsync(string version, CancellationToken cancellationToken = default)
    {
        var experiment = await store.ReadVersionAsync("experiments", version, DatasetJson.Default.Experiment, cancellationToken);
        DatasetImport.Validate(experiment);
        return experiment;
    }
}

/// <summary>Вопрос, идентифицируемый внутри версионированного набора.</summary>
/// <param name="Id">Идентификатор вопроса.</param>
/// <param name="Text">Текст для передачи в RAG Service.</param>
public sealed record DatasetCase(string Id, string Text);
