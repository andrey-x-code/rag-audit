using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using RagAudit.RagService.Store;
using RagAudit.RagService.Store.Entities;

namespace RagAudit.RagService.Configurations;

/// <summary>Настраивает таблицу версий индекса.</summary>
internal sealed class StoredIndexConfiguration : IEntityTypeConfiguration<StoredIndex>
{
    public void Configure(EntityTypeBuilder<StoredIndex> builder)
    {
        builder.ToTable("rag_indexes", table =>
        {
            table.HasCheckConstraint("rag_indexes_top_k_check", "top_k > 0");
            table.HasCheckConstraint("rag_indexes_chunk_count_check", "chunk_count > 0");
        });
        builder.HasKey(row => row.Version).HasName("rag_indexes_pkey");
        
        builder.Property(row => row.Version).HasColumnName("version");
        builder.Property(row => row.CorpusVersion).HasColumnName("corpus_version");
        builder.Property(row => row.ExperimentVersion).HasColumnName("experiment_version");
        builder.Property(row => row.EmbeddingModel).HasColumnName("embedding_model");
        builder.Property(row => row.GenerationModel).HasColumnName("generation_model");
        builder.Property(row => row.Prompt).HasColumnName("prompt");
        builder.Property(row => row.TopK).HasColumnName("top_k");
        builder.Property(row => row.Provider).HasColumnName("provider");
        builder.Property(row => row.ChunkCount).HasColumnName("chunk_count");
    }
}
