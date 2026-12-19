using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Medaigency.Organizations.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StakeholderChangeRequests : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "BriefDescriptionAr",
                table: "Organizations",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangeRejectionReason",
                table: "Organizations",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "PendingChange",
                table: "Organizations",
                type: "jsonb",
                nullable: true);

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("1460bd29-e4b1-c2f4-53c2-4041d4de66bc"),
                column: "NameAr",
                value: "سائق");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("264fc14a-f4dd-68c0-a55a-bdb4d168c7e3"),
                column: "NameAr",
                value: "شخص");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("3f9c7393-56c0-4f7c-4a3d-ab25ce945308"),
                column: "NameAr",
                value: "نقطة إسعافات أولية");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("448b88d0-3e63-37d2-cc39-9ac11bf606fa"),
                column: "NameAr",
                value: "سيارة إسعاف");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("49699f1f-0207-2632-44ba-e47d1a50740c"),
                column: "NameAr",
                value: "مكان إيواء");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("59d9d8ca-fb04-c5aa-d61c-2277086c1e5d"),
                column: "NameAr",
                value: "وحدة دم");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("6af04acf-25d3-d649-0331-cf9d9987d4c1"),
                column: "NameAr",
                value: "طرد");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("7bdec118-4b62-be41-5d41-385f1a9c2cea"),
                column: "NameAr",
                value: "إطفائي");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("98a76f18-087a-c43c-1464-a6002535e455"),
                column: "NameAr",
                value: "ممرض");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("9b955562-29a9-f6c4-7999-1d84b04e1ca7"),
                column: "NameAr",
                value: "لتر يوميًا");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("bb7eef30-3313-8418-8924-8dacedc00e83"),
                column: "NameAr",
                value: "فريق");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("c24f77fc-7442-b94c-d30d-d08a4cc9a956"),
                column: "NameAr",
                value: "سرير");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("e1e3bd31-63c9-6142-55ac-4e02f5b0e6b1"),
                column: "NameAr",
                value: "سيارة إسعاف أساسية (BLS)");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("ee04745b-de87-c21d-cb11-8596e33275c8"),
                column: "NameAr",
                value: "سيارة إسعاف متقدمة (ALS)");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("f2c7c7cc-85e4-71c4-475a-4bf58a06a07a"),
                column: "NameAr",
                value: "مركبة");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("f3892357-c866-7857-4885-51699998ba28"),
                column: "NameAr",
                value: "وجبة يوميًا");

            migrationBuilder.InsertData(
                table: "Lookups",
                columns: new[] { "Id", "Category", "Code", "IsActive", "Kind", "NameAr", "NameEn" },
                values: new object[,]
                {
                    { new Guid("06d41c85-616b-c310-69e8-cf3ce7ee89c4"), "Evacuation", "evacuation-transport", true, "ServiceKind", "نقل الإخلاء", "Evacuation transport" },
                    { new Guid("4851c77c-48d6-c769-feb5-0c438c18320e"), "PrimaryCare", "mobile-clinic", true, "ServiceKind", "عيادة متنقلة", "Mobile clinic" },
                    { new Guid("4faa77f7-8d44-d554-9126-c1845fe94d33"), "PsychosocialSupport", "psychological-first-aid", true, "ServiceKind", "إسعافات نفسية أولية", "Psychological first aid" },
                    { new Guid("50795ccf-faa6-4d1c-86cf-864caee07114"), "NonFoodItems", "blankets-mattresses", true, "ServiceKind", "بطانيات وفرشات", "Blankets and mattresses" },
                    { new Guid("65dbe87c-ef46-d692-e5b4-6cdbd6e44086"), "DebrisClearing", "road-clearing", true, "ServiceKind", "فتح الطرق", "Road clearing" },
                    { new Guid("697c90a1-7bca-ab40-7427-04dd3e74b704"), "PsychosocialSupport", "counselling", true, "ServiceKind", "إرشاد نفسي", "Counselling" },
                    { new Guid("6a76feb2-aa85-fe28-b717-9be0df072cbd"), "MedicinesAndSupplies", "essential-medicines", true, "ServiceKind", "أدوية أساسية", "Essential medicines" },
                    { new Guid("7d25fd74-9501-e42c-69fd-b653350856e0"), "DebrisClearing", "heavy-machinery", true, "ServiceKind", "آليات ثقيلة", "Heavy machinery" },
                    { new Guid("c6c2c3f5-dc89-ca05-de3d-3b8666cf98e3"), "NonFoodItems", "hygiene-kits", true, "ServiceKind", "حقائب نظافة", "Hygiene kits" },
                    { new Guid("e3674768-9d9a-eff6-ceca-6150d2ff47fd"), null, "kits", true, "CapacityUnit", "حقيبة", "Kits" },
                    { new Guid("e777f16f-8660-f8e0-db6d-398edb12bd6c"), "MedicinesAndSupplies", "medical-consumables", true, "ServiceKind", "مستهلكات طبية", "Medical consumables" },
                    { new Guid("e95c97c0-cba2-f5ed-e331-aaa7af447fbb"), "ExplosiveOrdnance", "eod-team", true, "ServiceKind", "فريق التعامل مع الذخائر غير المنفجرة", "Explosive ordnance disposal team" },
                    { new Guid("fce09952-f5f2-60b2-700d-ce21f7b8a671"), "PrimaryCare", "primary-care-centre", true, "ServiceKind", "مركز رعاية أولية", "Primary care centre" }
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("06d41c85-616b-c310-69e8-cf3ce7ee89c4"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("4851c77c-48d6-c769-feb5-0c438c18320e"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("4faa77f7-8d44-d554-9126-c1845fe94d33"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("50795ccf-faa6-4d1c-86cf-864caee07114"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("65dbe87c-ef46-d692-e5b4-6cdbd6e44086"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("697c90a1-7bca-ab40-7427-04dd3e74b704"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("6a76feb2-aa85-fe28-b717-9be0df072cbd"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("7d25fd74-9501-e42c-69fd-b653350856e0"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("c6c2c3f5-dc89-ca05-de3d-3b8666cf98e3"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("e3674768-9d9a-eff6-ceca-6150d2ff47fd"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("e777f16f-8660-f8e0-db6d-398edb12bd6c"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("e95c97c0-cba2-f5ed-e331-aaa7af447fbb"));

            migrationBuilder.DeleteData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("fce09952-f5f2-60b2-700d-ce21f7b8a671"));

            migrationBuilder.DropColumn(
                name: "BriefDescriptionAr",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ChangeRejectionReason",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PendingChange",
                table: "Organizations");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("1460bd29-e4b1-c2f4-53c2-4041d4de66bc"),
                column: "NameAr",
                value: "قيادة مركبات");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("264fc14a-f4dd-68c0-a55a-bdb4d168c7e3"),
                column: "NameAr",
                value: "أشخاص");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("3f9c7393-56c0-4f7c-4a3d-ab25ce945308"),
                column: "NameAr",
                value: "نقطة إسعاف أولي");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("448b88d0-3e63-37d2-cc39-9ac11bf606fa"),
                column: "NameAr",
                value: "سيارات إسعاف");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("49699f1f-0207-2632-44ba-e47d1a50740c"),
                column: "NameAr",
                value: "أماكن إيواء");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("59d9d8ca-fb04-c5aa-d61c-2277086c1e5d"),
                column: "NameAr",
                value: "وحدات دم");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("6af04acf-25d3-d649-0331-cf9d9987d4c1"),
                column: "NameAr",
                value: "طرود");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("7bdec118-4b62-be41-5d41-385f1a9c2cea"),
                column: "NameAr",
                value: "إطفاء");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("98a76f18-087a-c43c-1464-a6002535e455"),
                column: "NameAr",
                value: "تمريض");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("9b955562-29a9-f6c4-7999-1d84b04e1ca7"),
                column: "NameAr",
                value: "لترات يوميًا");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("bb7eef30-3313-8418-8924-8dacedc00e83"),
                column: "NameAr",
                value: "فرق");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("c24f77fc-7442-b94c-d30d-d08a4cc9a956"),
                column: "NameAr",
                value: "أسرّة");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("e1e3bd31-63c9-6142-55ac-4e02f5b0e6b1"),
                column: "NameAr",
                value: "إسعاف أساسي");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("ee04745b-de87-c21d-cb11-8596e33275c8"),
                column: "NameAr",
                value: "إسعاف متقدم");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("f2c7c7cc-85e4-71c4-475a-4bf58a06a07a"),
                column: "NameAr",
                value: "مركبات");

            migrationBuilder.UpdateData(
                table: "Lookups",
                keyColumn: "Id",
                keyValue: new Guid("f3892357-c866-7857-4885-51699998ba28"),
                column: "NameAr",
                value: "وجبات يوميًا");
        }
    }
}
