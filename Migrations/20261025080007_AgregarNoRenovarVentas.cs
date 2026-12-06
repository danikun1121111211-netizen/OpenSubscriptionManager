using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace StreamingWeb.Migrations
{
    /// <inheritdoc />
    public partial class AgregarNoRenovarVentas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "NoRenovar",
                table: "Ventas",
                type: "bit",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "NoRenovar",
                table: "Ventas");
        }
    }
}
