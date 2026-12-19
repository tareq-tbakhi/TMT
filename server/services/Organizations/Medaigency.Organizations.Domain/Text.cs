using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Medaigency.Organizations.Domain;

/// <summary>Input checks shared by organisations and lookups.</summary>
internal static partial class Text
{
    /// <summary>Trimmed text within the limit, without control or invisible formatting characters (such as bidi overrides); otherwise null.</summary>
    public static string? Clean(string? value, int maxLength)
    {
        var text = value?.Trim();
        return string.IsNullOrEmpty(text)
            || text.Length > maxLength
            || text.Any(c => char.IsControl(c) || CharUnicodeInfo.GetUnicodeCategory(c) is UnicodeCategory.Format
                or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Surrogate)
            ? null
            : text;
    }

    /// <summary>Like <see cref="Clean"/>, but blank means "not given" (null) and only bad text fails.</summary>
    public static bool TryOptional(string? value, int maxLength, out string? clean)
    {
        clean = string.IsNullOrWhiteSpace(value) ? null : Clean(value, maxLength);
        return string.IsNullOrWhiteSpace(value) || clean is not null;
    }

    public static bool IsPhone(string? phone) =>
        phone is { Length: <= Organization.MaxPhoneLength } && phone.Count(char.IsAsciiDigit) >= 6
        && phone.All(c => char.IsAsciiDigit(c) || c is '+' or ' ' or '-' or '(' or ')');

    /// <summary>A bare ASCII address: no display name, quotes or look-alike characters.</summary>
    public static bool IsEmail(string? email) =>
        email is { Length: <= Organization.MaxEmailLength } && email.All(c => c is > ' ' and < '\x7f' and not '"')
        && MailAddress.TryCreate(email, out var address) && address.Address == email;

    /// <summary>Lookup codes: lower-case words joined by hyphens, such as "als-ambulance".</summary>
    public static bool IsCode(string? code) => code is { Length: > 0 and <= Lookup.MaxCodeLength } && CodePattern().IsMatch(code);

    [GeneratedRegex(@"^[a-z0-9]+(-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex CodePattern();
}
