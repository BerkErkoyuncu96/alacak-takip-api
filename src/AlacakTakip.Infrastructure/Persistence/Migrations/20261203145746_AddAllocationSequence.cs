using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace AlacakTakip.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddAllocationSequence : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "Sequence",
                table: "PaymentAllocations",
                type: "int",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Sequence",
                table: "PaymentAllocations");
        }
    }
}
