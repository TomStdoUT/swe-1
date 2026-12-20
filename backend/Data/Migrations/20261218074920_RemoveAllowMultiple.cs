using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace swe_1.Data.Migrations
{
    /// <inheritdoc />
    public partial class RemoveAllowMultiple : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AllowMultiple",
                table: "Polls");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "AllowMultiple",
                table: "Polls",
                type: "INTEGER",
                nullable: false,
                defaultValue: false);
        }
    }
}
