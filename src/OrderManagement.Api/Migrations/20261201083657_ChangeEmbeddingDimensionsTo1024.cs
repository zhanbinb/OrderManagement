using Microsoft.EntityFrameworkCore.Migrations;
using Pgvector;

#nullable disable

namespace OrderManagement.Api.Migrations
{
    /// <inheritdoc />
    public partial class ChangeEmbeddingDimensionsTo1024 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // 旧模型生成的 768 维向量不能与新模型混用
            migrationBuilder.Sql(
                "DELETE FROM document_chunk_embeddings;");
            
            migrationBuilder.AlterColumn<Vector>(
                name: "Embedding",
                table: "document_chunk_embeddings",
                type: "vector(1024)",
                nullable: false,
                oldClrType: typeof(Vector),
                oldType: "vector(768)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Vector>(
                name: "Embedding",
                table: "document_chunk_embeddings",
                type: "vector(768)",
                nullable: false,
                oldClrType: typeof(Vector),
                oldType: "vector(1024)");
        }
    }
}
