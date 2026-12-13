using Microsoft.EntityFrameworkCore.Migrations;

namespace RagAudit.RagService.Migrations;

/// <summary>Создаёт начальную схему RAG или регистрирует существующие таблицы этапа 3.</summary>
public partial class InitialRagSchema : Migration
{
    /// <summary>Создаёт расширение и таблицы, сохраняя ранее опубликованные индексы.</summary>
    /// <param name="migrationBuilder">Построитель операций миграции EF Core.</param>
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase().Annotation("Npgsql:PostgresExtension:vector", ",,");
        migrationBuilder.Sql("""
            SELECT pg_advisory_xact_lock(4173550603);
            CREATE TABLE IF NOT EXISTS rag_indexes (
                version text CONSTRAINT rag_indexes_pkey PRIMARY KEY,
                corpus_version text NOT NULL,
                experiment_version text NOT NULL,
                embedding_model text NOT NULL,
                generation_model text NOT NULL,
                prompt text NOT NULL,
                top_k integer NOT NULL CONSTRAINT rag_indexes_top_k_check CHECK (top_k > 0),
                provider text NOT NULL,
                chunk_count integer NOT NULL CONSTRAINT rag_indexes_chunk_count_check CHECK (chunk_count > 0)
            );
            CREATE TABLE IF NOT EXISTS rag_chunks (
                index_version text NOT NULL,
                chunk_id text NOT NULL,
                markdown text NOT NULL,
                document_id text NOT NULL,
                section_ids text[] NOT NULL CONSTRAINT rag_chunks_section_ids_check CHECK (cardinality(section_ids) > 0),
                embedding vector(1536) NOT NULL,
                CONSTRAINT rag_chunks_pkey PRIMARY KEY (index_version, chunk_id),
                CONSTRAINT rag_chunks_index_version_fkey FOREIGN KEY (index_version) REFERENCES rag_indexes(version)
            );
            """);
    }

    /// <summary>Снимает регистрацию начальной миграции, сохраняя таблицы для предыдущей версии сервиса.</summary>
    /// <param name="migrationBuilder">Построитель операций миграции EF Core.</param>
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // Таблицы могли существовать до применения миграции и содержать опубликованные индексы.
    }
}
