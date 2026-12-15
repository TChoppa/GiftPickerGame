using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SantaGift.Migrations
{
    /// <inheritdoc />
    public partial class AddAddressToParticipants : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Address",
                table: "Participants",
                type: "nvarchar(max)",
                nullable: false,
                defaultValue: "Office");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Address",
                table: "Participants");
        }
    }
}
