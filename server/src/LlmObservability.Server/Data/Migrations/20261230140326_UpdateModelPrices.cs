using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace LlmObservability.Server.Data.Migrations
{
    /// <inheritdoc />
    public partial class UpdateModelPrices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000001"),
                column: "model_pattern",
                value: "gpt-4o-mini");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000002"),
                column: "model_pattern",
                value: "gpt-4o");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000003"),
                column: "model_pattern",
                value: "gpt-4.1-nano");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000004"),
                column: "model_pattern",
                value: "gpt-4.1-mini");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000005"),
                column: "model_pattern",
                value: "gpt-4.1");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000006"),
                column: "model_pattern",
                value: "o4-mini");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000007"),
                column: "model_pattern",
                value: "claude-sonnet-4");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000008"),
                column: "model_pattern",
                value: "claude-haiku-4-5");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000009"),
                column: "model_pattern",
                value: "claude-opus-4-5");

            migrationBuilder.InsertData(
                table: "model_prices",
                columns: new[] { "id", "currency", "input_price_per_1m", "model_pattern", "output_price_per_1m", "valid_from" },
                values: new object[,]
                {
                    { new Guid("00000000-0000-0000-0000-000000000010"), "USD", 8.00m, "gpt-6.3-astra", 40.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000011"), "USD", 8.00m, "gpt-6.2-astra", 40.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000012"), "USD", 2.00m, "gpt-6.2-sol", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000013"), "USD", 2.00m, "gpt-6.1-sol", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000014"), "USD", 1.00m, "gpt-6.1-terra", 5.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000015"), "USD", 10.00m, "gpt-6-astra", 50.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000016"), "USD", 2.00m, "gpt-6-sol", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000017"), "USD", 0.10m, "gpt-6-luna", 0.50m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000018"), "USD", 5.00m, "gpt-5.6-sol", 30.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000019"), "USD", 2.00m, "gpt-5.6-terra", 12.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000020"), "USD", 0.20m, "gpt-5.6-luna", 1.20m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000021"), "USD", 5.00m, "gpt-5.5", 30.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000022"), "USD", 30.00m, "gpt-5.5-pro", 180.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000023"), "USD", 2.50m, "gpt-5.4", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000024"), "USD", 30.00m, "gpt-5.4-pro", 180.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000025"), "USD", 0.75m, "gpt-5.4-mini", 4.50m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000026"), "USD", 0.20m, "gpt-5.4-nano", 1.25m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000027"), "USD", 1.75m, "gpt-5.2", 14.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000028"), "USD", 21.00m, "gpt-5.2-pro", 168.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000029"), "USD", 1.25m, "gpt-5.1", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000030"), "USD", 8.00m, "claude-fable-5-2", 40.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000031"), "USD", 10.00m, "claude-fable-5-1", 50.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000032"), "USD", 10.00m, "claude-fable-5", 50.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000033"), "USD", 4.00m, "claude-opus-5-6", 20.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000034"), "USD", 4.00m, "claude-opus-5-5", 20.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000035"), "USD", 5.00m, "claude-opus-5", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000036"), "USD", 5.00m, "claude-opus-4-8", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000037"), "USD", 5.00m, "claude-opus-4-7", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000038"), "USD", 5.00m, "claude-opus-4-6", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000039"), "USD", 15.00m, "claude-opus-4-1", 75.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000040"), "USD", 15.00m, "claude-opus-4", 75.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000041"), "USD", 2.00m, "claude-sonnet-5-6", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000042"), "USD", 2.00m, "claude-sonnet-5-5", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000043"), "USD", 2.00m, "claude-sonnet-5", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000044"), "USD", 3.00m, "claude-sonnet-4-6", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000045"), "USD", 3.00m, "claude-sonnet-4-5", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000000046"), "USD", 0.10m, "claude-haiku-5-5", 0.50m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001001"), "USD", 0.15m, "gpt-4o-mini-20*", 0.60m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001002"), "USD", 2.50m, "gpt-4o-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001003"), "USD", 0.10m, "gpt-4.1-nano-20*", 0.40m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001004"), "USD", 0.40m, "gpt-4.1-mini-20*", 1.60m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001005"), "USD", 2.00m, "gpt-4.1-20*", 8.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001006"), "USD", 1.10m, "o4-mini-20*", 4.40m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001007"), "USD", 3.00m, "claude-sonnet-4-20*", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001008"), "USD", 1.00m, "claude-haiku-4-5-20*", 5.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001009"), "USD", 5.00m, "claude-opus-4-5-20*", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001010"), "USD", 8.00m, "gpt-6.3-astra-20*", 40.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001011"), "USD", 8.00m, "gpt-6.2-astra-20*", 40.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001012"), "USD", 2.00m, "gpt-6.2-sol-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001013"), "USD", 2.00m, "gpt-6.1-sol-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001014"), "USD", 1.00m, "gpt-6.1-terra-20*", 5.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001015"), "USD", 10.00m, "gpt-6-astra-20*", 50.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001016"), "USD", 2.00m, "gpt-6-sol-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001017"), "USD", 0.10m, "gpt-6-luna-20*", 0.50m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001018"), "USD", 5.00m, "gpt-5.6-sol-20*", 30.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001019"), "USD", 2.00m, "gpt-5.6-terra-20*", 12.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001020"), "USD", 0.20m, "gpt-5.6-luna-20*", 1.20m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001021"), "USD", 5.00m, "gpt-5.5-20*", 30.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001022"), "USD", 30.00m, "gpt-5.5-pro-20*", 180.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001023"), "USD", 2.50m, "gpt-5.4-20*", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001024"), "USD", 30.00m, "gpt-5.4-pro-20*", 180.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001025"), "USD", 0.75m, "gpt-5.4-mini-20*", 4.50m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001026"), "USD", 0.20m, "gpt-5.4-nano-20*", 1.25m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001027"), "USD", 1.75m, "gpt-5.2-20*", 14.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001028"), "USD", 21.00m, "gpt-5.2-pro-20*", 168.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001029"), "USD", 1.25m, "gpt-5.1-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001030"), "USD", 8.00m, "claude-fable-5-2-20*", 40.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001031"), "USD", 10.00m, "claude-fable-5-1-20*", 50.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001032"), "USD", 10.00m, "claude-fable-5-20*", 50.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001033"), "USD", 4.00m, "claude-opus-5-6-20*", 20.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001034"), "USD", 4.00m, "claude-opus-5-5-20*", 20.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001035"), "USD", 5.00m, "claude-opus-5-20*", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001036"), "USD", 5.00m, "claude-opus-4-8-20*", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001037"), "USD", 5.00m, "claude-opus-4-7-20*", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001038"), "USD", 5.00m, "claude-opus-4-6-20*", 25.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001039"), "USD", 15.00m, "claude-opus-4-1-20*", 75.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001040"), "USD", 15.00m, "claude-opus-4-20*", 75.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001041"), "USD", 2.00m, "claude-sonnet-5-6-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001042"), "USD", 2.00m, "claude-sonnet-5-5-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001043"), "USD", 2.00m, "claude-sonnet-5-20*", 10.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001044"), "USD", 3.00m, "claude-sonnet-4-6-20*", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001045"), "USD", 3.00m, "claude-sonnet-4-5-20*", 15.00m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) },
                    { new Guid("00000000-0000-0000-0000-000000001046"), "USD", 0.10m, "claude-haiku-5-5-20*", 0.50m, new DateTime(2025, 1, 1, 0, 0, 0, 0, DateTimeKind.Utc) }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000010"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000011"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000012"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000013"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000014"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000015"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000016"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000017"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000018"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000019"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000020"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000021"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000022"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000023"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000024"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000025"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000026"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000027"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000028"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000029"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000030"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000031"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000032"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000033"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000034"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000035"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000036"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000037"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000038"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000039"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000040"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000041"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000042"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000043"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000044"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000045"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000046"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001001"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001002"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001003"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001004"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001005"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001006"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001007"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001008"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001009"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001010"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001011"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001012"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001013"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001014"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001015"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001016"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001017"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001018"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001019"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001020"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001021"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001022"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001023"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001024"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001025"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001026"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001027"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001028"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001029"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001030"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001031"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001032"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001033"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001034"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001035"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001036"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001037"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001038"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001039"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001040"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001041"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001042"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001043"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001044"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001045"));

            migrationBuilder.DeleteData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000001046"));

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000001"),
                column: "model_pattern",
                value: "gpt-4o-mini*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000002"),
                column: "model_pattern",
                value: "gpt-4o*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000003"),
                column: "model_pattern",
                value: "gpt-4.1-nano*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000004"),
                column: "model_pattern",
                value: "gpt-4.1-mini*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000005"),
                column: "model_pattern",
                value: "gpt-4.1*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000006"),
                column: "model_pattern",
                value: "o4-mini*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000007"),
                column: "model_pattern",
                value: "claude-sonnet-4*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000008"),
                column: "model_pattern",
                value: "claude-haiku-4-5*");

            migrationBuilder.UpdateData(
                table: "model_prices",
                keyColumn: "id",
                keyValue: new Guid("00000000-0000-0000-0000-000000000009"),
                column: "model_pattern",
                value: "claude-opus-4-5*");
        }
    }
}
