using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RagAudit.Evaluation.Store.Entities;

namespace RagAudit.Evaluation.Store.EntityConfigurations;

/// <summary>Настраивает таблицу исходящих сообщений.</summary>
internal sealed class OutboxMessageConfiguration : IEntityTypeConfiguration<OutboxMessage>
{
    public void Configure(EntityTypeBuilder<OutboxMessage> builder)
    {
        builder.ToTable("evaluation_outbox").HasKey(message => message.Id);
        builder.HasOne<EvaluationCase>().WithMany().HasForeignKey(message => new { message.RunId, message.CaseId });
        builder.HasIndex(message => new { message.AvailableAt, message.Id }).HasFilter("\"PublishedAt\" IS NULL");
        builder.HasIndex(message => new { message.RunId, message.CaseId, message.Attempt, message.DeadLetter }).IsUnique();
    }
}
