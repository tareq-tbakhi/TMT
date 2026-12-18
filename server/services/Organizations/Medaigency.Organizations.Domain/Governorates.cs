using System.Collections.Frozen;

namespace Medaigency.Organizations.Domain;

/// <summary>The 16 Palestinian governorates, used as coverage codes until map-based coverage (H3 cells) is added.</summary>
public static class Governorates
{
    public static readonly FrozenSet<string> Codes = new[]
    {
        "jenin", "tubas", "tulkarm", "nablus", "qalqilya", "salfit", "ramallah-al-bireh", "jericho-al-aghwar",
        "jerusalem", "bethlehem", "hebron", "north-gaza", "gaza", "deir-al-balah", "khan-yunis", "rafah",
    }.ToFrozenSet();
}
