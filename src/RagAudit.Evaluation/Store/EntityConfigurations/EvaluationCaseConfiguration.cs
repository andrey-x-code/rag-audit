using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RagAudit.Evaluation.Store.Entities;

namespace RagAudit.Evaluation.Store.EntityConfigurations;

/// <summary>Настраивает таблицу заданий.</summary>
internal sealed class EvaluationCaseConfiguration : IEntityTypeConfiguration<EvaluationCase>
{
    public void Configure(EntityTypeBuilder<EvaluationCase> builder)
    {
        builder.ToTable("evaluation_cases").HasKey(item => new { item.RunId, item.CaseId });

        builder.Property(item => item.ResultJson).HasColumnType("jsonb");
        builder.Property(item => item.AssessmentJson).HasColumnType("jsonb");
        builder.Property(item => item.Attempt).IsConcurrencyToken();
        builder.Property(item => item.State).IsConcurrencyToken();
        
        builder.HasOne<EvaluationRun>().WithMany().HasForeignKey(item => item.RunId);
    }
}
