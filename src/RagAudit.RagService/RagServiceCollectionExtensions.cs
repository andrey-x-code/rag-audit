using Microsoft.EntityFrameworkCore;
using RagAudit.Datasets;
using RagAudit.RagService.ModelProviders;
using RagAudit.RagService.Store;

namespace RagAudit.RagService;

/// <summary>Регистрирует зависимости RAG Service.</summary>
internal static class RagServiceCollectionExtensions
{
    /// <summary>Регистрирует gRPC, модели, хранилище данных и проверку готовности.</summary>
    public static IServiceCollection AddRagServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddGrpc();
        services.AddDbContextFactory<RagDbContext>(options => options
            .UseNpgsql(configuration.GetConnectionString("Rag")
                ?? throw new InvalidOperationException("Configure ConnectionStrings:Rag."), database => database.UseVector())
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));
        services.AddSingleton(new DatasetSnapshots(configuration["Rag:DatasetStore"] ?? ".artifacts/dataset-store"));
        services.AddSingleton(new ModelTimeouts(
            ReadTimeout(configuration, "EmbeddingTimeoutSeconds", 30),
            ReadTimeout(configuration, "GenerationTimeoutSeconds", 60)));
        services.AddSingleton<MarkdownChunker>();
        services.AddScoped<IndexStore>();
        services.AddScoped<IRagPipeline, RagPipeline>();

        switch (configuration["Rag:ModelProvider"] ?? "OpenAI")
        {
            case "OpenAI":
                services.AddHttpClient<IModelProvider, OpenAiModels>(client =>
                {
                    client.BaseAddress = new Uri("https://api.openai.com/v1/");
                    client.Timeout = Timeout.InfiniteTimeSpan;
                });
                break;
            case "Deterministic":
                services.AddSingleton<IModelProvider, ModelProviders.DeterministicModels>();
                break;
            default:
                throw new InvalidOperationException("Rag:ModelProvider must be OpenAI or Deterministic.");
        }

        services.AddHealthChecks().AddCheck<RagDatabaseHealthCheck>("rag-postgres");
        return services;
    }

    /// <summary>Читает и проверяет длительность тайм-аута вызова модели в секундах.</summary>
    /// <param name="configuration">Конфигурация приложения.</param>
    /// <param name="name">Имя настройки тайм-аута в разделе Rag.</param>
    /// <param name="fallback">Значение по умолчанию в секундах.</param>
    private static TimeSpan ReadTimeout(IConfiguration configuration, string name, double fallback)
    {
        var seconds = configuration.GetValue($"Rag:{name}", fallback);
        if (!double.IsFinite(seconds) || seconds is < 0.001 or > 3600)
            throw new InvalidOperationException($"Rag:{name} must be between 0.001 and 3600 seconds.");
        return TimeSpan.FromSeconds(seconds);
    }
}
