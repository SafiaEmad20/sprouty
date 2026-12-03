using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Sprouty.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddPlantLibraryV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.InsertData(
                table: "plant_types",
                columns: new[] { "Id", "Category", "ImageUrl", "NameAr", "NameEn" },
                values: new object[,]
                {
                    { new Guid("a1000000-0000-0000-0000-000000000005"), "أعشاب", null, "إكليل الجبل", "Rosemary" },
                    { new Guid("a1000000-0000-0000-0000-000000000006"), "أعشاب", null, "بقدونس", "Parsley" },
                    { new Guid("a1000000-0000-0000-0000-000000000007"), "نباتات عصارية", null, "صبار الألوفيرا", "Aloe vera" },
                    { new Guid("a1000000-0000-0000-0000-000000000008"), "نباتات عصارية", null, "صبار", "Cactus" },
                    { new Guid("a1000000-0000-0000-0000-000000000009"), "نباتات داخلية", null, "نبات الثعبان", "Snake plant" },
                    { new Guid("a1000000-0000-0000-0000-000000000010"), "نباتات داخلية", null, "البوتس", "Pothos" },
                    { new Guid("a1000000-0000-0000-0000-000000000011"), "زهور", null, "زنبق السلام", "Peace lily" },
                    { new Guid("a1000000-0000-0000-0000-000000000012"), "زهور", null, "ورد جوري", "Rose" }
                });

            migrationBuilder.InsertData(
                table: "plant_requirements",
                columns: new[] { "Id", "MaxHumidity", "MaxLight", "MaxMoisture", "MaxTemperature", "MinHumidity", "MinLight", "MinMoisture", "MinTemperature", "PlantTypeId" },
                values: new object[,]
                {
                    { new Guid("b1000000-0000-0000-0000-000000000005"), 60f, 100f, 55f, 30f, 30f, 50f, 25f, 15f, new Guid("a1000000-0000-0000-0000-000000000005") },
                    { new Guid("b1000000-0000-0000-0000-000000000006"), 70f, 90f, 75f, 26f, 40f, 40f, 45f, 12f, new Guid("a1000000-0000-0000-0000-000000000006") },
                    { new Guid("b1000000-0000-0000-0000-000000000007"), 50f, 100f, 35f, 32f, 20f, 50f, 10f, 15f, new Guid("a1000000-0000-0000-0000-000000000007") },
                    { new Guid("b1000000-0000-0000-0000-000000000008"), 45f, 100f, 30f, 35f, 10f, 60f, 5f, 15f, new Guid("a1000000-0000-0000-0000-000000000008") },
                    { new Guid("b1000000-0000-0000-0000-000000000009"), 60f, 80f, 45f, 30f, 30f, 15f, 15f, 15f, new Guid("a1000000-0000-0000-0000-000000000009") },
                    { new Guid("b1000000-0000-0000-0000-000000000010"), 70f, 70f, 65f, 30f, 40f, 20f, 35f, 17f, new Guid("a1000000-0000-0000-0000-000000000010") },
                    { new Guid("b1000000-0000-0000-0000-000000000011"), 80f, 60f, 75f, 28f, 50f, 20f, 45f, 17f, new Guid("a1000000-0000-0000-0000-000000000011") },
                    { new Guid("b1000000-0000-0000-0000-000000000012"), 70f, 100f, 70f, 28f, 40f, 60f, 40f, 15f, new Guid("a1000000-0000-0000-0000-000000000012") }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000005"));

            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000006"));

            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000007"));

            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000008"));

            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000009"));

            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000010"));

            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000011"));

            migrationBuilder.DeleteData(
                table: "plant_requirements",
                keyColumn: "Id",
                keyValue: new Guid("b1000000-0000-0000-0000-000000000012"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000005"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000006"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000007"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000008"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000009"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000010"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000011"));

            migrationBuilder.DeleteData(
                table: "plant_types",
                keyColumn: "Id",
                keyValue: new Guid("a1000000-0000-0000-0000-000000000012"));
        }
    }
}
