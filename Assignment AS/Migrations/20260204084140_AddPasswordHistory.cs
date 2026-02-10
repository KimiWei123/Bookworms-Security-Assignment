using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Assignment_AS.Migrations
{
    /// <inheritdoc />
    public partial class AddPasswordHistory : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "PasswordHistories",
                columns: table => new
                {
                    Id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1,1"),
                    UserId = table.Column<string>(type: "nvarchar(450)", nullable: false),
                    HashedPassword = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    CreatedUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PasswordHistories", x => x.Id);
                });

            // create an index on UserId for lookups
            migrationBuilder.CreateIndex(
                name: "IX_PasswordHistories_UserId",
                table: "PasswordHistories",
                column: "UserId");

            // add foreign key constraint to AspNetUsers(Id)
            migrationBuilder.AddForeignKey(
                name: "FK_PasswordHistories_AspNetUsers_UserId",
                table: "PasswordHistories",
                column: "UserId",
                principalTable: "AspNetUsers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // remove foreign key and index before dropping table
            migrationBuilder.DropForeignKey(
                name: "FK_PasswordHistories_AspNetUsers_UserId",
                table: "PasswordHistories");

            migrationBuilder.DropIndex(
                name: "IX_PasswordHistories_UserId",
                table: "PasswordHistories");

            migrationBuilder.DropTable(
                name: "PasswordHistories");
        }
    }
}
