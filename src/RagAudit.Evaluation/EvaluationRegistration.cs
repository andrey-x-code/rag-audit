using Grpc.Net.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RagAudit.Evaluation.Store;
using RagClient = RagAudit.Rag.V1.Rag.RagClient;

namespace RagAudit.Evaluation;

/// <summary>Подключает общую БД Evaluation и клиент RAG.</summary>
public static class EvaluationRegistration
{
    /// <summary>Регистрирует контекст Evaluation и клиент RAG Service.</summary>
    public static IServiceCollection AddEvaluation(this IServiceCollection services, IConfiguration config)
    {
        services.AddDbContextFactory<EvaluationDbContext>(options => options
            .UseNpgsql(config.GetConnectionString("Evaluation")
                ?? throw new InvalidOperationException("Configure ConnectionStrings:Evaluation."),
                postgres => postgres.MigrationsAssembly("RagAudit.Evaluation.Api"))
            .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking));
        services.AddSingleton(_ => GrpcChannel.ForAddress(config["Evaluation:RagUrl"] ?? "http://localhost:5202"));
        services.AddSingleton(provider => new RagClient(provider.GetRequiredService<GrpcChannel>()));
        return services;
    }
}
