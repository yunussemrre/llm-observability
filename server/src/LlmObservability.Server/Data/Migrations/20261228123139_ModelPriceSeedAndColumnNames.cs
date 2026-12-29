using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LlmObservability.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class ModelPriceSeedAndColumnNames : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameColumn(
                name: "output_price_per1m",
                table: "model_prices",
                newName: "output_price_per_1m");

            migrationBuilder.RenameColumn(
                name: "input_price_per1m",
                table: "model_prices",
                newName: "input_price_per_1m");

            migrationBuilder.InsertData(
                table: "model_prices",
                columns: new[] { "id", "currency", "input_price_per_1m", "model_pattern", "output_price_per_1m", "valid_from" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0000-000000000001"), "USD", 0.15m, "gpt-4o-mini*", 0.60m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000002"), "USD", 2.50m, "gpt-4o*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000003"), "USD", 0.10m, "gpt-4.1-nano*", 0.40m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000004"), "USD", 0.40m, "gpt-4.1-mini*", 1.60m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000005"), "USD", 2.00m, "gpt-4.1*", 8.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000006"), "USD", 1.10m, "o4-mini*", 4.40m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000007"), "USD", 3.00m, "claude-sonnet-4*", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000008"), "USD", 1.00m, "claude-haiku-4-5*", 5.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000009"), "USD", 5.00m, "claude-opus-4-5*", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000001"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000002"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000003"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000004"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000005"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000006"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000007"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000008"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000009"));

            migrationBuilder.RenameColumn(
                name: "output_price_per_1m",
                table: "model_prices",
                newName: "output_price_per1m");

            migrationBuilder.RenameColumn(
                name: "input_price_per_1m",
                table: "model_prices",
                newName: "input_price_per1m");
        }
    }
}
