using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Medaigency.Organizations.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class StakeholderProfileV2 : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Activation",
                table: "Organizations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AdminContact",
                table: "Organizations",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "BriefDescription",
                table: "Organizations",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ChangedAt",
                table: "Organizations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ChangedBy",
                table: "Organizations",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Description",
                table: "Organizations",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EscalationContact",
                table: "Organizations",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "FieldStaff",
                table: "Organizations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "FieldTeamTypes",
                table: "Organizations",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<string>(
                name: "Hours",
                table: "Organizations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "OfficeHours");

            migrationBuilder.AddColumn<string[]>(
                name: "Languages",
                table: "Organizations",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<int>(
                name: "MaxUsers",
                table: "Organizations",
                type: "integer",
                nullable: false,
                defaultValue: 25);

            migrationBuilder.AddColumn<int>(
                name: "MobileUnits",
                table: "Organizations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "NameAr",
                table: "Organizations",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PartnerAccountDays",
                table: "Organizations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string[]>(
                name: "PermittedModules",
                table: "Organizations",
                type: "text[]",
                nullable: false,
                defaultValue: new[] { "incidents", "map" });

            migrationBuilder.AddColumn<string[]>(
                name: "PermittedRegions",
                table: "Organizations",
                type: "text[]",
                nullable: false,
                defaultValue: new string[0]);

            migrationBuilder.AddColumn<int>(
                name: "ResponseMinutes",
                table: "Organizations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Sensitivity",
                table: "Organizations",
                type: "character varying(16)",
                maxLength: 16,
                nullable: false,
                defaultValue: "Restricted");

            migrationBuilder.AddColumn<string>(
                name: "Sites",
                table: "Organizations",
                type: "jsonb",
                nullable: false,
                defaultValue: "[]");

            migrationBuilder.AddColumn<bool>(
                name: "WorksInField",
                table: "Organizations",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            // Organisations registered before this change may see data from the governorates they cover.
            migrationBuilder.Sql("UPDATE \"Organizations\" SET \"PermittedRegions\" = \"Coverage\";");

            migrationBuilder.CreateTable(
                name: "Lookups",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Kind = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    Code = table.Column<string>(type: "character varying(48)", maxLength: 48, nullable: false),
                    NameEn = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    NameAr = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    Category = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    IsActive = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Lookups", x => x.Id);
                });

            migrationBuilder.InsertData(
                table: "Lookups",
                columns: new[] { "Id", "Category", "Code", "IsActive", "Kind", "NameAr", "NameEn" },
                values: new object[,]
                {
                    { new Guid("012e085d-c339-dacf-852f-b87a8bbb2a1c"), "Water", "drinking-water", true, "ServiceKind", "مياه شرب معبأة", "Bottled drinking water" },
                    { new Guid("01585f2c-eade-6ae7-06ad-091b361f18f8"), "Blood", "blood-units", true, "ServiceKind", "وحدات الدم", "Blood units" },
                    { new Guid("0986e4bd-d692-f9c2-82ad-7ac4358c59ad"), "Food", "hot-meals", true, "ServiceKind", "وجبات ساخنة", "Hot meals" },
                    { new Guid("11d76702-f9e6-b950-b0e0-fa6de8fb0a69"), null, "firefighting-crew", true, "TeamType", "طاقم إطفاء", "Firefighting crew" },
                    { new Guid("144b144d-9423-cca2-095a-a969a47997d1"), "HospitalBeds", "icu-beds", true, "ServiceKind", "أسرّة العناية المكثفة", "Intensive care beds" },
                    { new Guid("1460bd29-e4b1-c2f4-53c2-4041d4de66bc"), null, "driver", true, "Skill", "قيادة مركبات", "Driver" },
                    { new Guid("23ed80d9-882d-7b1f-29e7-239d8100eb07"), "HospitalBeds", "paediatric-beds", true, "ServiceKind", "أسرّة الأطفال", "Paediatric beds" },
                    { new Guid("264fc14a-f4dd-68c0-a55a-bdb4d168c7e3"), null, "people", true, "CapacityUnit", "أشخاص", "People" },
                    { new Guid("2c5eaf26-92e6-165e-f7f2-87fc868a5deb"), "Food", "food-parcels", true, "ServiceKind", "طرود غذائية", "Food parcels" },
                    { new Guid("2d28be22-1643-c596-3e3a-8161d87a3c04"), "AmbulanceTransport", "patient-transfer", true, "ServiceKind", "نقل المرضى", "Patient transfer" },
                    { new Guid("2da48069-ae95-56ad-4a69-54d0eece3a3b"), null, "distribution-team", true, "TeamType", "فريق توزيع", "Distribution team" },
                    { new Guid("2dfb8eed-56de-7f75-d25c-2b73356eb10a"), "RoadAndPolice", "traffic-control", true, "ServiceKind", "تنظيم السير", "Traffic control" },
                    { new Guid("3b053737-a9de-6716-9b77-c49338fd2c42"), null, "doctor", true, "Skill", "طبيب", "Doctor" },
                    { new Guid("3f9c7393-56c0-4f7c-4a3d-ab25ce945308"), "MedicalEmergency", "first-aid-post", true, "ServiceKind", "نقطة إسعاف أولي", "First aid post" },
                    { new Guid("4013ef9e-8bd6-a17a-74a4-72457a5e4025"), "Water", "water-trucking", true, "ServiceKind", "نقل المياه بالصهاريج", "Water trucking" },
                    { new Guid("448b88d0-3e63-37d2-cc39-9ac11bf606fa"), null, "ambulances", true, "CapacityUnit", "سيارات إسعاف", "Ambulances" },
                    { new Guid("48582d64-5975-3fda-5d85-32c5553e89a1"), null, "medical-team", true, "TeamType", "فريق طبي", "Medical team" },
                    { new Guid("48b870df-5965-113e-d387-a2c2bfd1aee5"), null, "police-patrol", true, "TeamType", "دورية شرطة", "Police patrol" },
                    { new Guid("49699f1f-0207-2632-44ba-e47d1a50740c"), null, "shelter-places", true, "CapacityUnit", "أماكن إيواء", "Shelter places" },
                    { new Guid("4be1e4cf-b03d-c3d7-bd69-610af91d74e1"), null, "search-and-rescue", true, "Skill", "بحث وإنقاذ", "Search and rescue" },
                    { new Guid("4c079b7a-455f-ff47-ffb3-8a143b9572a3"), "FireAndRescue", "fire-engine", true, "ServiceKind", "سيارة إطفاء", "Fire engine" },
                    { new Guid("4cf897cf-271a-641e-480d-a75de1df3b4c"), "Blood", "blood-donation-drive", true, "ServiceKind", "حملة تبرع بالدم", "Blood donation drive" },
                    { new Guid("4d2fb7eb-4a59-8315-9c7a-1a8ead502997"), null, "ambulance-crew", true, "TeamType", "طاقم إسعاف", "Ambulance crew" },
                    { new Guid("510d54f2-10b9-0ce2-527a-5a3e817b7756"), "HospitalBeds", "burns-beds", true, "ServiceKind", "أسرّة وحدة الحروق", "Burns unit beds" },
                    { new Guid("530218fa-6d62-bcb6-6a51-8b26e1ddd751"), null, "first-aid", true, "Skill", "إسعاف أولي", "First aid" },
                    { new Guid("5631d962-da5c-93da-fb84-9a5c3b08c5ea"), "Shelter", "shelter-kits", true, "ServiceKind", "خيام وأطقم إيواء", "Tents and shelter kits" },
                    { new Guid("59d9d8ca-fb04-c5aa-d61c-2277086c1e5d"), null, "blood-units", true, "CapacityUnit", "وحدات دم", "Units of blood" },
                    { new Guid("6138f58d-3d92-782d-c7af-89f815677354"), null, "volunteer-team", true, "TeamType", "فريق متطوعين", "Volunteer team" },
                    { new Guid("63775761-71eb-4c19-4ed6-2d002f2fa1c7"), "MedicalEmergency", "emergency-department", true, "ServiceKind", "قسم الطوارئ", "Emergency department" },
                    { new Guid("659b0f4e-1bd3-9e7e-1720-60d3f53b625f"), null, "paramedic", true, "Skill", "مسعف", "Paramedic" },
                    { new Guid("65f38c30-d05b-0a39-664d-0f3733ffc9f6"), null, "psychosocial-support", true, "Skill", "دعم نفسي اجتماعي", "Psychosocial support" },
                    { new Guid("6af04acf-25d3-d649-0331-cf9d9987d4c1"), null, "parcels", true, "CapacityUnit", "طرود", "Parcels" },
                    { new Guid("6e1c012a-3d4f-a0de-e514-553bc4b9db6b"), "AnimalRescue", "animal-rescue", true, "ServiceKind", "إنقاذ الحيوانات", "Animal rescue" },
                    { new Guid("7a9c7772-5c52-af41-2c09-170ea45838c8"), "FireAndRescue", "search-and-rescue", true, "ServiceKind", "البحث والإنقاذ", "Search and rescue" },
                    { new Guid("7bdec118-4b62-be41-5d41-385f1a9c2cea"), null, "firefighter", true, "Skill", "إطفاء", "Firefighter" },
                    { new Guid("8e83fd68-fea8-9930-4392-0b3a37942e90"), null, "logistics", true, "Skill", "لوجستيات", "Logistics" },
                    { new Guid("93e90c5a-ac2d-06b3-9983-73270a6bcf38"), "Shelter", "collective-shelter", true, "ServiceKind", "مركز إيواء جماعي", "Collective shelter" },
                    { new Guid("98a76f18-087a-c43c-1464-a6002535e455"), null, "nurse", true, "Skill", "تمريض", "Nurse" },
                    { new Guid("9b955562-29a9-f6c4-7999-1d84b04e1ca7"), null, "litres-per-day", true, "CapacityUnit", "لترات يوميًا", "Litres a day" },
                    { new Guid("a6dd0f4c-978d-701e-04ac-975cbdbd832a"), "HospitalBeds", "general-beds", true, "ServiceKind", "أسرّة عامة", "General beds" },
                    { new Guid("b416b97c-593c-1053-f95d-898ad8d27c35"), null, "rescue-team", true, "TeamType", "فريق إنقاذ", "Rescue team" },
                    { new Guid("bb7eef30-3313-8418-8924-8dacedc00e83"), null, "teams", true, "CapacityUnit", "فرق", "Teams" },
                    { new Guid("c24f77fc-7442-b94c-d30d-d08a4cc9a956"), null, "beds", true, "CapacityUnit", "أسرّة", "Beds" },
                    { new Guid("e1e3bd31-63c9-6142-55ac-4e02f5b0e6b1"), "AmbulanceTransport", "bls-ambulance", true, "ServiceKind", "إسعاف أساسي", "Basic life support ambulance" },
                    { new Guid("ee04745b-de87-c21d-cb11-8596e33275c8"), "AmbulanceTransport", "als-ambulance", true, "ServiceKind", "إسعاف متقدم", "Advanced life support ambulance" },
                    { new Guid("f209c22c-366a-cae7-5748-db575cdc46c7"), "AnimalRescue", "veterinary-care", true, "ServiceKind", "رعاية بيطرية", "Veterinary care" },
                    { new Guid("f2c7c7cc-85e4-71c4-475a-4bf58a06a07a"), null, "vehicles", true, "CapacityUnit", "مركبات", "Vehicles" },
                    { new Guid("f3892357-c866-7857-4885-51699998ba28"), null, "meals-per-day", true, "CapacityUnit", "وجبات يوميًا", "Meals a day" },
                    { new Guid("fc0ce947-df5c-5e6b-dd44-025b7da0b819"), "RoadAndPolice", "public-order", true, "ServiceKind", "حفظ النظام العام", "Public order" },
                    { new Guid("feb1d37b-c85e-031c-ca62-8eccb0e7821a"), "FireAndRescue", "hazmat-team", true, "ServiceKind", "فريق المواد الخطرة", "Hazardous materials team" }
                });

            migrationBuilder.CreateIndex(
                name: "IX_Lookups_Kind_Code",
                table: "Lookups",
                columns: new[] { "Kind", "Code" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Lookups");

            migrationBuilder.DropColumn(
                name: "Activation",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "AdminContact",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "BriefDescription",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ChangedAt",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ChangedBy",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Description",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "EscalationContact",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "FieldStaff",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "FieldTeamTypes",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Hours",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Languages",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "MaxUsers",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "MobileUnits",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "NameAr",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PartnerAccountDays",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PermittedModules",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "PermittedRegions",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "ResponseMinutes",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Sensitivity",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "Sites",
                table: "Organizations");

            migrationBuilder.DropColumn(
                name: "WorksInField",
                table: "Organizations");
        }
    }
}
