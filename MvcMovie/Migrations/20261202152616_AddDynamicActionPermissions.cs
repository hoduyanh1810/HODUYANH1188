using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace MvcMovie.Migrations
{
    /// <inheritdoc />
    public partial class AddDynamicActionPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ActionPermissions",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    ControllerName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false),
                    ActionName = table.Column<string>(type: "TEXT", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ActionPermissions", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "RoleActionPermissions",
                columns: table => new
                {
                    RoleId = table.Column<string>(type: "TEXT", nullable: false),
                    ActionPermissionId = table.Column<int>(type: "INTEGER", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RoleActionPermissions", x => new { x.RoleId, x.ActionPermissionId });
                    table.ForeignKey(
                        name: "FK_RoleActionPermissions_ActionPermissions_ActionPermissionId",
                        column: x => x.ActionPermissionId,
                        principalTable: "ActionPermissions",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_RoleActionPermissions_AspNetRoles_RoleId",
                        column: x => x.RoleId,
                        principalTable: "AspNetRoles",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ActionPermissions_ControllerName_ActionName",
                table: "ActionPermissions",
                columns: new[] { "ControllerName", "ActionName" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_RoleActionPermissions_ActionPermissionId",
                table: "RoleActionPermissions",
                column: "ActionPermissionId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RoleActionPermissions");

            migrationBuilder.DropTable(
                name: "ActionPermissions");
        }
    }
}
