using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ordellla_deliverable2.Migrations
{
    /// <inheritdoc />
    public partial class SectionFontColors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "TextColor",
                table: "ShopSections",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TitleColor",
                table: "ShopSections",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "TextColor",
                table: "ShopSections");

            migrationBuilder.DropColumn(
                name: "TitleColor",
                table: "ShopSections");
        }
    }
}
