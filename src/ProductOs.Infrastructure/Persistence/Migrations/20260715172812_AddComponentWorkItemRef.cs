using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ProductOs.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddComponentWorkItemRef : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "WorkItemRef",
                table: "Components",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "WorkItemRef",
                table: "Components");
        }
    }
}
