using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Glazion.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddUploadRecipe : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "RecipeId",
                schema: "glazion",
                table: "Uploads",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Uploads_RecipeId",
                schema: "glazion",
                table: "Uploads",
                column: "RecipeId");

            migrationBuilder.AddForeignKey(
                name: "FK_Uploads_Recipes_RecipeId",
                schema: "glazion",
                table: "Uploads",
                column: "RecipeId",
                principalSchema: "glazion",
                principalTable: "Recipes",
                principalColumn: "Id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Uploads_Recipes_RecipeId",
                schema: "glazion",
                table: "Uploads");

            migrationBuilder.DropIndex(
                name: "IX_Uploads_RecipeId",
                schema: "glazion",
                table: "Uploads");

            migrationBuilder.DropColumn(
                name: "RecipeId",
                schema: "glazion",
                table: "Uploads");
        }
    }
}
