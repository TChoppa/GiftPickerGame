using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SantaGift.Migrations
{
    /// <inheritdoc />
    public partial class AddGiftPriceToGiftSponsors : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "GiftPrice",
                table: "GiftSponsers",
                type: "decimal(18,2)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GiftPrice",
                table: "GiftSponsers");
        }
    }
}
