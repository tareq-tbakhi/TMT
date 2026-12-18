using System.Security.Cryptography;
using System.Text;
using Medaigency.Organizations.Domain;

namespace Medaigency.Organizations.Infrastructure;

/// <summary>
/// The starting lookups, written by the migration so every installation has them. Ids are derived from kind and code,
/// so the seed is stable. The System Administrator adds, renames and retires lookups from the portal afterwards.
/// </summary>
internal static class LookupSeed
{
    private static readonly (LookupKind Kind, string Code, string NameEn, string NameAr, Capability? Category)[] Items =
    [
        (LookupKind.ServiceKind, "emergency-department", "Emergency department", "قسم الطوارئ", Capability.MedicalEmergency),
        (LookupKind.ServiceKind, "first-aid-post", "First aid post", "نقطة إسعاف أولي", Capability.MedicalEmergency),
        (LookupKind.ServiceKind, "bls-ambulance", "Basic life support ambulance", "إسعاف أساسي", Capability.AmbulanceTransport),
        (LookupKind.ServiceKind, "als-ambulance", "Advanced life support ambulance", "إسعاف متقدم", Capability.AmbulanceTransport),
        (LookupKind.ServiceKind, "patient-transfer", "Patient transfer", "نقل المرضى", Capability.AmbulanceTransport),
        (LookupKind.ServiceKind, "general-beds", "General beds", "أسرّة عامة", Capability.HospitalBeds),
        (LookupKind.ServiceKind, "icu-beds", "Intensive care beds", "أسرّة العناية المكثفة", Capability.HospitalBeds),
        (LookupKind.ServiceKind, "paediatric-beds", "Paediatric beds", "أسرّة الأطفال", Capability.HospitalBeds),
        (LookupKind.ServiceKind, "burns-beds", "Burns unit beds", "أسرّة وحدة الحروق", Capability.HospitalBeds),
        (LookupKind.ServiceKind, "blood-units", "Blood units", "وحدات الدم", Capability.Blood),
        (LookupKind.ServiceKind, "blood-donation-drive", "Blood donation drive", "حملة تبرع بالدم", Capability.Blood),
        (LookupKind.ServiceKind, "fire-engine", "Fire engine", "سيارة إطفاء", Capability.FireAndRescue),
        (LookupKind.ServiceKind, "search-and-rescue", "Search and rescue", "البحث والإنقاذ", Capability.FireAndRescue),
        (LookupKind.ServiceKind, "hazmat-team", "Hazardous materials team", "فريق المواد الخطرة", Capability.FireAndRescue),
        (LookupKind.ServiceKind, "traffic-control", "Traffic control", "تنظيم السير", Capability.RoadAndPolice),
        (LookupKind.ServiceKind, "public-order", "Public order", "حفظ النظام العام", Capability.RoadAndPolice),
        (LookupKind.ServiceKind, "collective-shelter", "Collective shelter", "مركز إيواء جماعي", Capability.Shelter),
        (LookupKind.ServiceKind, "shelter-kits", "Tents and shelter kits", "خيام وأطقم إيواء", Capability.Shelter),
        (LookupKind.ServiceKind, "food-parcels", "Food parcels", "طرود غذائية", Capability.Food),
        (LookupKind.ServiceKind, "hot-meals", "Hot meals", "وجبات ساخنة", Capability.Food),
        (LookupKind.ServiceKind, "water-trucking", "Water trucking", "نقل المياه بالصهاريج", Capability.Water),
        (LookupKind.ServiceKind, "drinking-water", "Bottled drinking water", "مياه شرب معبأة", Capability.Water),
        (LookupKind.ServiceKind, "animal-rescue", "Animal rescue", "إنقاذ الحيوانات", Capability.AnimalRescue),
        (LookupKind.ServiceKind, "veterinary-care", "Veterinary care", "رعاية بيطرية", Capability.AnimalRescue),
        (LookupKind.CapacityUnit, "beds", "Beds", "أسرّة", null),
        (LookupKind.CapacityUnit, "ambulances", "Ambulances", "سيارات إسعاف", null),
        (LookupKind.CapacityUnit, "vehicles", "Vehicles", "مركبات", null),
        (LookupKind.CapacityUnit, "teams", "Teams", "فرق", null),
        (LookupKind.CapacityUnit, "people", "People", "أشخاص", null),
        (LookupKind.CapacityUnit, "blood-units", "Units of blood", "وحدات دم", null),
        (LookupKind.CapacityUnit, "parcels", "Parcels", "طرود", null),
        (LookupKind.CapacityUnit, "meals-per-day", "Meals a day", "وجبات يوميًا", null),
        (LookupKind.CapacityUnit, "litres-per-day", "Litres a day", "لترات يوميًا", null),
        (LookupKind.CapacityUnit, "shelter-places", "Shelter places", "أماكن إيواء", null),
        (LookupKind.TeamType, "ambulance-crew", "Ambulance crew", "طاقم إسعاف", null),
        (LookupKind.TeamType, "rescue-team", "Rescue team", "فريق إنقاذ", null),
        (LookupKind.TeamType, "firefighting-crew", "Firefighting crew", "طاقم إطفاء", null),
        (LookupKind.TeamType, "medical-team", "Medical team", "فريق طبي", null),
        (LookupKind.TeamType, "volunteer-team", "Volunteer team", "فريق متطوعين", null),
        (LookupKind.TeamType, "distribution-team", "Distribution team", "فريق توزيع", null),
        (LookupKind.TeamType, "police-patrol", "Police patrol", "دورية شرطة", null),
        (LookupKind.Skill, "paramedic", "Paramedic", "مسعف", null),
        (LookupKind.Skill, "first-aid", "First aid", "إسعاف أولي", null),
        (LookupKind.Skill, "nurse", "Nurse", "تمريض", null),
        (LookupKind.Skill, "doctor", "Doctor", "طبيب", null),
        (LookupKind.Skill, "firefighter", "Firefighter", "إطفاء", null),
        (LookupKind.Skill, "search-and-rescue", "Search and rescue", "بحث وإنقاذ", null),
        (LookupKind.Skill, "driver", "Driver", "قيادة مركبات", null),
        (LookupKind.Skill, "psychosocial-support", "Psychosocial support", "دعم نفسي اجتماعي", null),
        (LookupKind.Skill, "logistics", "Logistics", "لوجستيات", null),
    ];

    /// <summary>Rows for EF's HasData: anonymous objects, because Lookup has no public setters.</summary>
    public static object[] Rows() =>
        [.. Items.Select(item => (object)new
        {
            Id = StableId(item.Kind, item.Code),
            item.Kind,
            item.Code,
            item.NameEn,
            item.NameAr,
            item.Category,
            IsActive = true,
        })];

    private static Guid StableId(LookupKind kind, string code) =>
        new(MD5.HashData(Encoding.UTF8.GetBytes($"medaigency-lookup:{kind}:{code}")));
}
