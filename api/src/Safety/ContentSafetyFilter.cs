// ----------------------------------------------------------------------------
//  ContentSafetyFilter - the single, authoritative implementation of
//  IContentSafetyFilter for QuibbleStone (child-safety/01, README section 6).
//
//  This is the ONE place player free text AND AI output are vetted before anyone
//  sees them. It is a DI singleton (Program.cs) so the hub, the REST controllers,
//  and the AI moderator share one instance and one blocklist (AC-05). No free-text
//  surface reimplements this logic.
//
//  HOW A CHECK RUNS (each step lives in its own small file):
//    1. SafetyTextNormalizer reads the text: undoes accents, look-alike letters, and
//       invisible characters, then splits it into words three ways so punctuation
//       can neither hide a word nor glue two together.
//    2. SafetyTermList compares those words with blocklist.txt: whole words, roots
//       blocked anywhere in a word, phrases, and innocent exceptions.
//    3. PersonalInfoDetector looks for phone numbers, addresses, emails, and links.
//
//  ADULTS-ONLY PARTY ROOMS (child-safety/03) ask for SafetyAudience.AdultParty: the same
//  steps, minus the list's mild entries, plus MinorReferenceDetector. Every other caller
//  gets the full list.
//
//  A hit returns a friendly, non-shaming, kid-readable retry message (AC-02). The
//  offending text is NEVER echoed back, logged, or stored.
//
//  HONEST LIMITS: this is a strong English word list, not understanding. It cannot
//  judge meaning ("I will hurt you"), other languages, or brand-new slang. The
//  async signature keeps a remote moderation check a drop-in for that gap (README
//  section 12); AI features should have one before launch.
//
//  Authoritative (AC-04): this runs server-side, so a client cannot bypass it.
// ----------------------------------------------------------------------------

using System.Reflection;
using System.Text;

namespace QuibbleStone.Api.Safety;

/// <summary>
/// The single server-side content safety gate. Loads the bundled blocklist
/// once and vets candidate text against it. Thread-safe and
/// stateless after construction, so it is registered as a DI singleton.
/// </summary>
public sealed class ContentSafetyFilter : IContentSafetyFilter
{
    // Friendly, non-shaming, kid-readable rejection message (AC-02). Plain text -
    // there is no i18n layer in this stack (CLAUDE.md section 3). No em dashes.
    private const string BlockedMessage =
        "Let's try a different word - that one is not allowed here. Have another go!";

    // Used when the text looks like a way to contact or find someone. It says why, so a
    // child learns the habit, and never repeats the detail back.
    private const string PersonalInfoMessage =
        "Let's keep phone numbers, addresses, and links private. Try a different word!";

    // Used only in an adults-only party room.
    private const string NoMinorsMessage =
        "Party stories are for grown-ups only, so let's leave kids out of it. Try a different word!";

    // The embedded resource holding the baseline blocklist. The logical name is
    // "<RootNamespace>.<folder>.<file>" because the .csproj embeds it under that
    // path: QuibbleStone.Api + Safety + blocklist.txt.
    private const string BlocklistResourceName = "QuibbleStone.Api.Safety.blocklist.txt";

    // Leet-speak / look-alike folding applied during normalization. Folds the
    // common substitutions a player reaches for to slip a word past the filter.
    private static readonly Dictionary<char, char> LeetMap = new()
    {
        ['@'] = 'a',
        ['4'] = 'a',
        ['8'] = 'b',
        ['('] = 'c',
        ['<'] = 'c',
        ['3'] = 'e',
        ['6'] = 'g',
        ['1'] = 'i',
        ['!'] = 'i',
        ['|'] = 'i',
        ['0'] = 'o',
        ['$'] = 's',
        ['5'] = 's',
        ['7'] = 't',
        ['+'] = 't',
    };

    // The parsed blocklist. Immutable, built once.
    private readonly SafetyTermList _terms;

    // The same list without its mild entries, for adults-only party rooms.
    private readonly SafetyTermList _partyTerms;

    /// <summary>Loads and parses the embedded blocklist once.</summary>
    public ContentSafetyFilter()
    {
        _terms = LoadBlocklist(allowMild: false);
        _partyTerms = LoadBlocklist(allowMild: true);
    }

    /// <inheritdoc />
    public ValueTask<ContentSafetyResult> CheckAsync(string? candidate, CancellationToken cancellationToken = default) =>
        CheckAsync(candidate, SafetyAudience.Everyone, cancellationToken);

    /// <inheritdoc />
    public ValueTask<ContentSafetyResult> CheckAsync(
        string? candidate, SafetyAudience audience, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Empty / whitespace text carries no content to block. Surfaces enforce
        // their own "non-empty" rules; this filter only judges what IS present.
        if (string.IsNullOrWhiteSpace(candidate))
        {
            return new ValueTask<ContentSafetyResult>(ContentSafetyResult.Allowed);
        }

        return new ValueTask<ContentSafetyResult>(audience == SafetyAudience.AdultParty
            ? CheckParty(candidate, _partyTerms)
            : Check(candidate, _terms));
    }

    // --- Pure matching core (no I/O, no instance state) --------------------------

    private static ContentSafetyResult Check(string candidate, SafetyTermList terms)
    {
        var canonical = SafetyTextNormalizer.Canonicalize(candidate);
        if (!IsClean(canonical, terms))
        {
            return ContentSafetyResult.Blocked(BlockedMessage);
        }
        return PersonalInfoDetector.ContainsContactDetails(canonical)
            ? ContentSafetyResult.Blocked(PersonalInfoMessage)
            : ContentSafetyResult.Allowed;
    }

    // The party check is the everyone check with the mild entries left out, plus one rule
    // of its own: children stay out of adults-only stories.
    private static ContentSafetyResult CheckParty(string candidate, SafetyTermList partyTerms)
    {
        var verdict = Check(candidate, partyTerms);
        return verdict.IsAllowed && MinorReferenceDetector.MentionsMinor(SafetyTextNormalizer.Canonicalize(candidate))
            ? ContentSafetyResult.Blocked(NoMinorsMessage)
            : verdict;
    }

    /// <summary>
    /// True when no blocked word, root, or phrase appears in the text. Pure.
    /// </summary>
    /// <param name="canonical">Output of <see cref="SafetyTextNormalizer.Canonicalize"/>.</param>
    /// <param name="terms">The parsed blocklist to test against.</param>
    public static bool IsClean(string canonical, SafetyTermList terms)
    {
        var plain = SafetyTextNormalizer.PlainTokens(canonical);
        var leet = SafetyTextNormalizer.LeetTokens(canonical);
        if (terms.MatchesAny(plain) || terms.MatchesAny(leet))
        {
            return false;
        }

        // Letters spelled out one at a time ("f u c k you", "f-u-c-k").
        var spelledOut = SafetyTextNormalizer.JoinSpacedLetters(plain)
            .Concat(SafetyTextNormalizer.JoinSpacedLetters(leet));
        if (spelledOut.Any(word => terms.MatchesAny([word])))
        {
            return false;
        }

        // Words cut by separators ("bull-shit", or the whole entry "fu ck"). Whole-word
        // only (see SafetyTermList.MatchesWholeWord), and only words the views above did
        // not already judge, so a cleared phrase ("sperm whale") is not judged again.
        return !SafetyTextNormalizer.GluedTokens(canonical).Except(plain).Except(leet).Any(terms.MatchesWholeWord)
            && !terms.MatchesWholeWord(string.Concat(plain));
    }

    /// <summary>
    /// Reduces a token to a compact key for the AI moderator's own family-safe word
    /// list (AiOutputModerator). The blocklist itself does NOT use this, because
    /// collapsing repeats makes "as" and "ass" equal. Lower-cases, folds
    /// leet-speak look-alikes, drops anything that is not a letter, and collapses
    /// runs of a repeated letter to a single one ("fuuuck" -> "fuck"). Pure.
    /// </summary>
    public static string Normalize(string token)
    {
        if (string.IsNullOrEmpty(token))
        {
            return string.Empty;
        }

        var sb = new StringBuilder(token.Length);
        var previous = '\0';

        foreach (var raw in token)
        {
            var lowered = char.ToLowerInvariant(raw);
            var folded = LeetMap.TryGetValue(lowered, out var mapped) ? mapped : lowered;

            // Keep letters only; this strips spaces, digits-not-folded, punctuation.
            if (!char.IsLetter(folded))
            {
                continue;
            }

            // Collapse an immediate repeat of the same letter.
            if (folded == previous)
            {
                continue;
            }

            sb.Append(folded);
            previous = folded;
        }

        return sb.ToString();
    }

    // --- Resource loading --------------------------------------------------------

    // Reads the embedded blocklist.txt and parses it (SafetyTermList owns the format).
    private static SafetyTermList LoadBlocklist(bool allowMild)
    {
        var assembly = Assembly.GetExecutingAssembly();
        using var stream = assembly.GetManifestResourceStream(BlocklistResourceName)
            ?? throw new InvalidOperationException(
                $"Embedded safety blocklist '{BlocklistResourceName}' was not found. " +
                "Confirm Safety/blocklist.txt is marked <EmbeddedResource> in the .csproj.");

        using var reader = new StreamReader(stream);

        return SafetyTermList.Parse(reader.ReadToEnd().Split('\n'), allowMild);
    }
}
