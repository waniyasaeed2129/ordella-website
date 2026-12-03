using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ordellla_deliverable2.Migrations
{
    /// <inheritdoc />
    public partial class StorefrontNichesSectionsGuestOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Shops_ShopId",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_ShopId",
                table: "Orders");

            migrationBuilder.AlterColumn<string>(
                name: "OwnerId",
                table: "Shops",
                type: "nvarchar(450)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(max)");

            migrationBuilder.AddColumn<string>(
                name: "AccentColor",
                table: "Shops",
                type: "nvarchar(7)",
                maxLength: 7,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BusinessCategory",
                table: "Shops",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Other");

            migrationBuilder.AddColumn<string>(
                name: "LogoUrl",
                table: "Shops",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Tagline",
                table: "Shops",
                type: "nvarchar(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Theme",
                table: "Shops",
                type: "nvarchar(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "Classic");

            migrationBuilder.AddColumn<int>(
                name: "SectionId",
                table: "Products",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "DeliveryAddress",
                table: "Orders",
                type: "nvarchar(300)",
                maxLength: 300,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "GuestAccessExpiresAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "GuestAccessTokenHash",
                table: "Orders",
                type: "nvarchar(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "UpdatedAt",
                table: "Orders",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "OrderStatusEvents",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    OrderId = table.Column<int>(type: "int", nullable: false),
                    Status = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    ChangedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_OrderStatusEvents", x => x.Id);
                    table.ForeignKey(
                        name: "FK_OrderStatusEvents_Orders_OrderId",
                        column: x => x.OrderId,
                        principalTable: "Orders",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "ShopSections",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ShopId = table.Column<int>(type: "int", nullable: false),
                    Name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    SortOrder = table.Column<int>(type: "int", nullable: false),
                    IsVisible = table.Column<bool>(type: "bit", nullable: false),
                    CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ShopSections", x => x.Id);
                    table.ForeignKey(
                        name: "FK_ShopSections_Shops_ShopId",
                        column: x => x.ShopId,
                        principalTable: "Shops",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Shops_OwnerId",
                table: "Shops",
                column: "OwnerId");

            migrationBuilder.CreateIndex(
                name: "IX_Products_SectionId",
                table: "Products",
                column: "SectionId");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_GuestAccessTokenHash",
                table: "Orders",
                column: "GuestAccessTokenHash",
                unique: true,
                filter: "[GuestAccessTokenHash] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_ShopId_CreatedAt",
                table: "Orders",
                columns: new[] { "ShopId", "CreatedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_OrderStatusEvents_OrderId_ChangedAt",
                table: "OrderStatusEvents",
                columns: new[] { "OrderId", "ChangedAt" });

            migrationBuilder.CreateIndex(
                name: "IX_ShopSections_ShopId_Name",
                table: "ShopSections",
                columns: new[] { "ShopId", "Name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ShopSections_ShopId_SortOrder",
                table: "ShopSections",
                columns: new[] { "ShopId", "SortOrder" });

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Shops_ShopId",
                table: "Orders",
                column: "ShopId",
                principalTable: "Shops",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Products_ShopSections_SectionId",
                table: "Products",
                column: "SectionId",
                principalTable: "ShopSections",
                principalColumn: "Id");

            // ---- Data backfill (preserves all existing rows) ----
            // 1. Turn each shop's legacy free-text product categories into shop-specific sections.
            migrationBuilder.Sql(@"
INSERT INTO ShopSections (ShopId, Name, SortOrder, IsVisible, CreatedAt)
SELECT c.ShopId, c.Name, ROW_NUMBER() OVER (PARTITION BY c.ShopId ORDER BY c.Name) - 1, 1, SYSUTCDATETIME()
FROM (SELECT DISTINCT ShopId, LTRIM(RTRIM(Category)) AS Name
      FROM Products WHERE Category IS NOT NULL AND LTRIM(RTRIM(Category)) <> '') c;");
            migrationBuilder.Sql(@"
UPDATE p SET p.SectionId = s.Id
FROM Products p INNER JOIN ShopSections s ON s.ShopId = p.ShopId AND s.Name = LTRIM(RTRIM(p.Category))
WHERE p.SectionId IS NULL;");
            // 2. Give existing orders a status history so tracking timelines and notifications work.
            migrationBuilder.Sql(@"
INSERT INTO OrderStatusEvents (OrderId, Status, ChangedAt) SELECT Id, 'Received', CreatedAt FROM Orders;
INSERT INTO OrderStatusEvents (OrderId, Status, ChangedAt) SELECT Id, Status, CreatedAt FROM Orders WHERE Status <> 'Received';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Orders_Shops_ShopId",
                table: "Orders");

            migrationBuilder.DropForeignKey(
                name: "FK_Products_ShopSections_SectionId",
                table: "Products");

            migrationBuilder.DropTable(
                name: "OrderStatusEvents");

            migrationBuilder.DropTable(
                name: "ShopSections");

            migrationBuilder.DropIndex(
                name: "IX_Shops_OwnerId",
                table: "Shops");

            migrationBuilder.DropIndex(
                name: "IX_Products_SectionId",
                table: "Products");

            migrationBuilder.DropIndex(
                name: "IX_Orders_GuestAccessTokenHash",
                table: "Orders");

            migrationBuilder.DropIndex(
                name: "IX_Orders_ShopId_CreatedAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "AccentColor",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "BusinessCategory",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "LogoUrl",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "Tagline",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "Theme",
                table: "Shops");

            migrationBuilder.DropColumn(
                name: "SectionId",
                table: "Products");

            migrationBuilder.DropColumn(
                name: "DeliveryAddress",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "GuestAccessExpiresAt",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "GuestAccessTokenHash",
                table: "Orders");

            migrationBuilder.DropColumn(
                name: "UpdatedAt",
                table: "Orders");

            migrationBuilder.AlterColumn<string>(
                name: "OwnerId",
                table: "Shops",
                type: "nvarchar(max)",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.CreateIndex(
                name: "IX_Orders_ShopId",
                table: "Orders",
                column: "ShopId");

            migrationBuilder.AddForeignKey(
                name: "FK_Orders_Shops_ShopId",
                table: "Orders",
                column: "ShopId",
                principalTable: "Shops",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
