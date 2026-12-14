using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SIM.GeprekRazen.Infrastructure.Persistence;

namespace SIM.GeprekRazen.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261214120000_AddCatalogImageUrls")]
public sealed class AddCatalogImageUrls : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "ImageUrl",
            table: "products",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "ImageUrl",
            table: "product_categories",
            type: "character varying(500)",
            maxLength: 500,
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "ImageUrl", table: "products");
        migrationBuilder.DropColumn(name: "ImageUrl", table: "product_categories");
    }
}
