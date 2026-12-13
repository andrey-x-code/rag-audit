namespace RagAudit.Datasets;

/// <summary>Читает снимки корпуса и эксперимента, сохранённые командой импорта.</summary>
/// <param name="root">Путь к корневому каталогу хранилища снимков.</param>
public sealed class DatasetSnapshots(string root)
{
    private readonly VersionStore store = new(root);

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
