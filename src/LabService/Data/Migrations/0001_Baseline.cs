using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace LabService.Data.Migrations;

/// <summary>
/// DATA.3 — Baseline EF migration for <see cref="LabDbContext"/>.
///
/// Locked by ADR-0010.  Creates the <c>lab</c> schema + the two tables the
/// Lab service owns.  Future schema changes are EF-generated.
///
/// To regenerate after model changes:
///   dotnet ef migrations add &lt;Name&gt; \
///       --project src/LabService/LabService.csproj \
///       --context LabDbContext \
///       --output-dir Data/Migrations
/// </summary>
public partial class _0001_Baseline : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(name: "lab");

        migrationBuilder.CreateTable(
            name: "AssetMetadata",
            schema: "lab",
            columns: table => new
            {
                Id            = table.Column<System.Guid>(nullable: false),
                JobId         = table.Column<System.Guid>(nullable: false),
                Language      = table.Column<string>(maxLength: 16, nullable: false),
                AssetKind     = table.Column<string>(maxLength: 32, nullable: false),
                RelativePath  = table.Column<string>(maxLength: 512, nullable: false),
                ContentHash   = table.Column<string>(maxLength: 128, nullable: true),
                SizeBytes     = table.Column<long>(nullable: false),
                CreatedAtUtc  = table.Column<System.DateTime>(nullable: false),
                UpdatedAtUtc  = table.Column<System.DateTime>(nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_lab_AssetMetadata", x => x.Id));

        migrationBuilder.CreateIndex(
            name: "UX_lab_AssetMetadata_RelativePath",
            schema: "lab",
            table: "AssetMetadata",
            column: "RelativePath",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_lab_AssetMetadata_AssetKind",
            schema: "lab",
            table: "AssetMetadata",
            column: "AssetKind");

        migrationBuilder.CreateIndex(
            name: "IX_lab_AssetMetadata_JobId_Language",
            schema: "lab",
            table: "AssetMetadata",
            columns: new[] { "JobId", "Language" });

        migrationBuilder.CreateTable(
            name: "SceneEdits",
            schema: "lab",
            columns: table => new
            {
                Id            = table.Column<System.Guid>(nullable: false),
                JobId         = table.Column<System.Guid>(nullable: false),
                Language      = table.Column<string>(maxLength: 16, nullable: false),
                SceneNumber   = table.Column<int>(nullable: false),
                Version       = table.Column<int>(nullable: false),
                EditedScript  = table.Column<string>(nullable: true),
                EditedBy      = table.Column<string>(maxLength: 128, nullable: true),
                CreatedAtUtc  = table.Column<System.DateTime>(nullable: false),
            },
            constraints: table => table.PrimaryKey("PK_lab_SceneEdits", x => x.Id));

        migrationBuilder.CreateIndex(
            name: "IX_lab_SceneEdits_Job_Lang_Scene_Ver",
            schema: "lab",
            table: "SceneEdits",
            columns: new[] { "JobId", "Language", "SceneNumber", "Version" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "SceneEdits", schema: "lab");
        migrationBuilder.DropTable(name: "AssetMetadata", schema: "lab");
    }
}
