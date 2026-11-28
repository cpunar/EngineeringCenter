using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EngineeringCenter.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCustodian : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CustodianName",
                table: "Devices",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CustodianPhone",
                table: "Devices",
                type: "nvarchar(50)",
                maxLength: 50,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CustodianName",
                table: "Devices");

            migrationBuilder.DropColumn(
                name: "CustodianPhone",
                table: "Devices");
        }
    }
}
