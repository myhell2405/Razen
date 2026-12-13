using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SIM.GeprekRazen.Infrastructure.Persistence;

#nullable disable

namespace SIM.GeprekRazen.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261211130000_AddUncostedOrderFlag")]
public partial class AddUncostedOrderFlag : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<bool>(
            name: "HasUncostedItems",
            table: "orders",
            type: "boolean",
            nullable: false,
            defaultValue: false);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "HasUncostedItems", table: "orders");
    }
}
