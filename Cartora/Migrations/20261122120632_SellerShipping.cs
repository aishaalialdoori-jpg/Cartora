using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Cartora.Migrations
{
    /// <inheritdoc />
    public partial class SellerShipping : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ShippedAt",
                table: "OrderItems",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ShippedAt",
                table: "OrderItems");
        }
    }
}
