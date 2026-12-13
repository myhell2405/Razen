using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SIM.GeprekRazen.Infrastructure.Persistence;

#nullable disable

namespace SIM.GeprekRazen.Infrastructure.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261211120000_AddUserBranchAssignments")]
public partial class AddUserBranchAssignments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "user_branches",
            columns: table => new
            {
                UserId = table.Column<Guid>(type: "uuid", nullable: false),
                BranchId = table.Column<Guid>(type: "uuid", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_user_branches", x => new { x.UserId, x.BranchId });
                table.ForeignKey(
                    name: "FK_user_branches_branches_BranchId",
                    column: x => x.BranchId,
                    principalTable: "branches",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "FK_user_branches_users_UserId",
                    column: x => x.UserId,
                    principalTable: "users",
                    principalColumn: "Id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "IX_user_branches_BranchId",
            table: "user_branches",
            column: "BranchId");

        migrationBuilder.Sql("""
            INSERT INTO user_branches ("UserId", "BranchId")
            SELECT "Id", "BranchId" FROM users WHERE "BranchId" IS NOT NULL
            ON CONFLICT DO NOTHING;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(name: "user_branches");
    }
}
