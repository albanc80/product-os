using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProductOs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWorkspaces : Migration
    {
        // Deterministic id for the workspace that all pre-existing (single-tenant) data is migrated
        // into, so nothing is orphaned once workspace scoping goes live (multi-workspace req #3).
        private static readonly Guid DefaultWorkspaceId = new("11111111-1111-1111-1111-111111111111");

        // Every workspace-scoped table gets a non-null WorkspaceId. Kept in one place so Up/Down stay
        // in sync and the intent (these 19 tables are scoped) is obvious.
        private static readonly string[] ScopedTables =
        [
            "Adrs", "BacklogItems", "Commitments", "Components", "Decisions", "DocLinks",
            "DoDCriteria", "Lessons", "NarrativeDocs", "Objectives", "Opportunities", "Ownership",
            "Principles", "Prototypes", "ReferenceCustomers", "RoadmapItems", "SourceOfTruth",
            "Stakeholders", "StoryMaps"
        ];

        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Workspaces",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    Key = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    Description = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    Color = table.Column<string>(type: "character varying(9)", maxLength: 9, nullable: true),
                    Status = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    OwnerUserId = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: true),
                    OwnerName = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    DeletedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    CreatedBy = table.Column<string>(type: "text", nullable: true),
                    CreatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    UpdatedBy = table.Column<string>(type: "text", nullable: true),
                    UpdatedAt = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    IsDeleted = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Workspaces", x => x.Id);
                });

            // Seed the default workspace so pre-existing rows have a real parent to reference.
            migrationBuilder.InsertData(
                table: "Workspaces",
                columns: ["Id", "Name", "Key", "Description", "Color", "Status", "OwnerUserId", "OwnerName", "DeletedAt", "CreatedBy", "CreatedAt", "UpdatedBy", "UpdatedAt", "IsDeleted"],
                values:
                [
                    DefaultWorkspaceId,
                    "My First Project",
                    "PROJECT",
                    "Starter workspace for a project or program.",
                    null,
                    "Active",
                    null,
                    "system",
                    null,
                    "system",
                    new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    null,
                    null,
                    false
                ]);

            // Add WorkspaceId to each scoped table. The non-zero column default backfills every existing
            // row into the default workspace in one step, so nothing is lost (multi-workspace req #3).
            foreach (var table in ScopedTables)
            {
                migrationBuilder.AddColumn<Guid>(
                    name: "WorkspaceId",
                    table: table,
                    type: "uuid",
                    nullable: false,
                    defaultValue: DefaultWorkspaceId);
            }
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            foreach (var table in ScopedTables)
            {
                migrationBuilder.DropColumn(name: "WorkspaceId", table: table);
            }

            migrationBuilder.DropTable(name: "Workspaces");
        }
    }
}
