using Microsoft.EntityFrameworkCore;
using RagAudit.Evaluation.Store.Entities;
using RagAudit.Evaluation.Store.EntityConfigurations;

namespace RagAudit.Evaluation.Store;

/// <summary>Хранилище прогонов, результатов и сообщений RabbitMQ.</summary>
public sealed class EvaluationDbContext(DbContextOptions<EvaluationDbContext> options) : DbContext(options)
{
    /// <summary>Прогоны с закреплёнными версиями.</summary>
    public DbSet<EvaluationRun> Runs => Set<EvaluationRun>();
    /// <summary>Задания и результаты по вопросам.</summary>
    public DbSet<EvaluationCase> Cases => Set<EvaluationCase>();
    /// <summary>Сообщения для публикации в RabbitMQ.</summary>
    public DbSet<OutboxMessage> Outbox => Set<OutboxMessage>();

    /// <summary>Подключает конфигурации таблиц Evaluation.</summary>
    protected override void OnModelCreating(ModelBuilder model)
    {
        model.ApplyConfiguration(new EvaluationRunConfiguration());
        model.ApplyConfiguration(new EvaluationCaseConfiguration());
        model.ApplyConfiguration(new OutboxMessageConfiguration());
    }
}