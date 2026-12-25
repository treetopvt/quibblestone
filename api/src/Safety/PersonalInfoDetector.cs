// ----------------------------------------------------------------------------
//  PersonalInfoDetector - spots contact details in free text (child-safety/01,
//  README section 6 "minimal data on minors").
//
//  WHY: a blank or a nickname is shown to everyone in the room and can end up in a
//  shared tale, so it must not carry a way to reach or find a child. This catches
//  phone numbers, street addresses, email addresses, and web links.
//
//  WHAT IT IS NOT: a guarantee. Digits spelled out as words, a bare town name, a
//  social handle, or a full name still pass. The patterns lean toward leaving
//  ordinary silly answers alone ("1,000,000 ducks", "a 10 minute drive").
//
//  Pure. Every pattern is non-backtracking, so hostile input cannot stall a request.
// ----------------------------------------------------------------------------

using System.Text.RegularExpressions;

namespace QuibbleStone.Api.Safety;

/// <summary>Detects phone numbers, street addresses, emails, and links in text.</summary>
public static class PersonalInfoDetector
{
    private const RegexOptions Options = RegexOptions.NonBacktracking | RegexOptions.CultureInvariant;

    // Words that make "number ... road" a story, not an address ("2 miles down the road").
    private static readonly HashSet<string> NotAnAddress = new(StringComparer.Ordinal)
    {
        "a", "an", "and", "are", "at", "by", "cross", "crossed", "crossing", "day", "days", "down", "for",
        "from", "hour", "hours", "in", "into", "is", "lane", "mile", "miles", "minute", "minutes", "my", "of",
        "off", "on", "our", "over", "that", "the", "their", "this", "to", "up", "was", "were", "with", "your",
    };

    private static readonly Regex[] ContactPatterns =
    [
        // North American phone written in groups ("555-123-4567", "(555) 123 4567").
        new(@"(^|[^0-9])\(?[2-9][0-9]{2}(\)[ .-]*|[ .-]+)[0-9]{3}[ .-]+[0-9]{4}([^0-9]|$)", Options),
        // The same as one run of digits. Only a valid area code + exchange (neither
        // starts with 0 or 1) counts, which is what lets "1000000000" through.
        new(@"(^|[^0-9])1?[2-9][0-9]{2}[2-9][0-9]{6}([^0-9]|$)", Options),
        // Seven-digit local number, hyphenated only ("555-1234").
        new(@"(^|[^0-9-])[2-9][0-9]{2}-[0-9]{4}([^0-9-]|$)", Options),
        // International with a plus sign, and national numbers with a leading zero.
        new(@"\+[0-9]([ .()-]*[0-9]){7,14}", Options),
        new(@"(^|[^0-9.])0[1-9]([ -]?[0-9]){8,9}([^0-9]|$)", Options),
        // Email, plus the spelled-out form ("sam at gmail").
        new(@"[a-z0-9._%+-]+ ?@ ?[a-z0-9-]+ ?\.[ ]?[a-z]{2,}", Options),
        new(@"\b(at|@) ?(gmail|hotmail|yahoo|outlook|icloud)\b", Options),
        // Web links.
        new(@"https?:|\bwww\.|\b[a-z0-9-]+\.(com|net|org|gg)\b", Options),
    ];

    // A house number, one to four words, then a street type. The words are checked
    // against NotAnAddress in code because NonBacktracking has no lookarounds.
    private static readonly Regex StreetAddress = new(
        @"\b[0-9]{1,5}[a-z]? +(?<name>([a-z0-9'.-]+ +){1,4}?)" +
        @"(street|st|avenue|ave|road|rd|lane|ln|drive|dr|court|ct|boulevard|blvd|terrace|highway|hwy|way|circle)\b",
        Options | RegexOptions.ExplicitCapture);

    /// <summary>True when the canonicalized text carries a contact detail.</summary>
    /// <param name="canonical">Output of <see cref="SafetyTextNormalizer.Canonicalize"/>.</param>
    public static bool ContainsContactDetails(string canonical) =>
        ContactPatterns.Any(pattern => pattern.IsMatch(canonical)) || HasStreetAddress(canonical);

    // Re-scans from just past each house number, not past each match, so a harmless
    // first match ("6 lane road at 42 Maple Street") cannot hide a real address.
    private static bool HasStreetAddress(string text)
    {
        for (var match = StreetAddress.Match(text); match.Success; match = StreetAddress.Match(text, match.Groups["name"].Index))
        {
            var words = match.Groups["name"].Value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (!words.Any(NotAnAddress.Contains))
            {
                return true;
            }
        }
        return false;
    }
}
