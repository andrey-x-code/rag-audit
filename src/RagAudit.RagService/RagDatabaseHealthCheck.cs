using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using RagAudit.RagService.Store;

namespace RagAudit.RagService;

/// <summary>Проверяет, что сервис может прочитать таблицу версий индекса.</summary>
/// <param name="factory">Фабрика контекстов для проверки подключения к PostgreSQL.</param>
internal sealed class RagDatabaseHealthCheck(IDbContextFactory<RagDbContext> factory) : IHealthCheck
{
    /// <summary>Проверяет доступность схемы, в том числе при пустой таблице индексов.</summary>
    /// <param name="context">Контекст проверки готовности ASP.NET Core.</param>
    /// <param name="cancellationToken">Токен отмены операции.</param>
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        await using var database = await factory.CreateDbContextAsync(cancellationToken);
        await database.Indexes.AnyAsync(cancellationToken);
        return HealthCheckResult.Healthy();
    }
}
