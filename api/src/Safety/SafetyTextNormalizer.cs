// ----------------------------------------------------------------------------
//  SafetyTextNormalizer - turns raw player / AI text into the canonical letter
//  tokens the word filter compares (child-safety/01).
//
//  WHY IT IS SEPARATE: ContentSafetyFilter decides WHAT is blocked; this file only
//  decides how text is READ. Every evasion we undo (look-alike letters, leet-speak,
//  invisible characters, punctuation used as glue) is undone here, once.
//
//  THREE VIEWS OF THE SAME TEXT, because one split cannot be right for everything:
//    - LeetTokens: splits on punctuation but keeps symbols that stand in for a
//      letter, so "a$$" reads as "ass".
//    - PlainTokens: splits on ALL punctuation, so "ass!" and "fuck,you" read as
//      whole words (in the leet view the "!" would fold to a trailing "i").
//    - GluedTokens: splits on whitespace only and drops punctuation inside a word,
//      so "s.h.i.t" and "bull-shit" read as one word.
//
//  REPEATED LETTERS are deliberately NOT collapsed here. Collapsing both sides made
//  "ass" and "as" the same word, so "as", "con", and the country Niger were blocked.
//  LetterRuns compares run LENGTHS instead: "asss" still matches "ass", "as" does not.
//
//  Pure: string in, tokens out. No I/O, no state.
// ----------------------------------------------------------------------------

using System.Globalization;
using System.Text;

namespace QuibbleStone.Api.Safety;

/// <summary>Pure text-reading helpers for <see cref="ContentSafetyFilter"/>.</summary>
public static class SafetyTextNormalizer
{
    // Leet-speak / look-alike symbols a player reaches for to slip a word through.
    private static readonly Dictionary<char, char> LeetMap = new()
    {
        ['@'] = 'a', ['4'] = 'a', ['8'] = 'b', ['('] = 'c', ['<'] = 'c', ['3'] = 'e',
        ['6'] = 'g', ['9'] = 'g', ['1'] = 'i', ['!'] = 'i', ['|'] = 'i', ['0'] = 'o',
        ['$'] = 's', ['5'] = 's', ['7'] = 't', ['+'] = 't',
    };

    // Cyrillic / Greek letters that render like a Latin one ("fu\u0441k"). Accented
    // and full-width Latin letters are handled by Unicode decomposition instead.
    private static readonly Dictionary<char, char> HomoglyphMap = new()
    {
        ['\u0430'] = 'a', ['\u0435'] = 'e', ['\u043E'] = 'o', ['\u0440'] = 'p', ['\u0441'] = 'c',
        ['\u0443'] = 'y', ['\u0445'] = 'x', ['\u0456'] = 'i', ['\u0455'] = 's', ['\u043A'] = 'k',
        ['\u043D'] = 'h', ['\u0442'] = 't', ['\u043C'] = 'm', ['\u0432'] = 'b', ['\u0501'] = 'd',
        ['\u03B1'] = 'a', ['\u03B5'] = 'e', ['\u03BF'] = 'o', ['\u03C1'] = 'p', ['\u03BD'] = 'v',
        ['\u03B9'] = 'i', ['\u03BA'] = 'k', ['\u03C4'] = 't', ['\u03C5'] = 'u', ['\u0131'] = 'i',
    };

    /// <summary>
    /// Lower-cases, strips accents and invisible characters, and maps look-alike
    /// letters to plain Latin. Digits, punctuation, and spacing survive, so the
    /// personal-information patterns can run on the result too.
    /// </summary>
    public static string Canonicalize(string text)
    {
        var sb = new StringBuilder(text.Length);
        foreach (var c in Decompose(text))
        {
            var category = char.GetUnicodeCategory(c);
            if (category is UnicodeCategory.NonSpacingMark or UnicodeCategory.Format)
            {
                continue; // accents, zero-width joiners, soft hyphens
            }
            var lowered = char.ToLowerInvariant(c);
            sb.Append(HomoglyphMap.TryGetValue(lowered, out var latin) ? latin : lowered);
        }
        return sb.ToString();
    }

    /// <summary>Words split on punctuation, with letter-like symbols folded to letters.</summary>
    public static IReadOnlyList<string> LeetTokens(string canonical) =>
        Split(canonical, c => char.IsLetterOrDigit(c) || LeetMap.ContainsKey(c));

    /// <summary>Words split on every symbol; only digits are folded to letters.</summary>
    public static IReadOnlyList<string> PlainTokens(string canonical) =>
        Split(canonical, char.IsLetterOrDigit);

    /// <summary>Words split on whitespace only; punctuation inside a word is dropped.</summary>
    public static IReadOnlyList<string> GluedTokens(string canonical) =>
        Split(canonical, c => !char.IsWhiteSpace(c));

    /// <summary>
    /// Joins runs of two or more consecutive one-letter tokens ("f u c k you" gives
    /// "fuck"). Longer neighbors are never joined, so "wash it" stays two words.
    /// </summary>
    public static IEnumerable<string> JoinSpacedLetters(IReadOnlyList<string> tokens)
    {
        var run = new StringBuilder();
        foreach (var token in tokens)
        {
            if (token.Length == 1)
            {
                run.Append(token);
                continue;
            }
            if (run.Length > 1)
            {
                yield return run.ToString();
            }
            run.Clear();
        }
        if (run.Length > 1)
        {
            yield return run.ToString();
        }
    }

    // Splits on characters the view does not keep, then folds each piece to letters.
    // A piece with no real letter ("455", "$5") is a number, never a disguised word.
    private static List<string> Split(string text, Func<char, bool> keep)
    {
        var tokens = new List<string>();
        var start = 0;
        for (var i = 0; i <= text.Length; i++)
        {
            if (i < text.Length && keep(text[i]))
            {
                continue;
            }
            AddFolded(tokens, text.AsSpan(start, i - start));
            start = i + 1;
        }
        return tokens;
    }

    private static void AddFolded(List<string> tokens, ReadOnlySpan<char> piece)
    {
        var sb = new StringBuilder(piece.Length);
        var hasLetter = false;
        foreach (var c in piece)
        {
            hasLetter |= char.IsLetter(c);
            var folded = LeetMap.TryGetValue(c, out var mapped) ? mapped : c;
            if (char.IsLetter(folded))
            {
                sb.Append(folded);
            }
        }
        if (hasLetter && sb.Length > 0)
        {
            tokens.Add(sb.ToString());
        }
    }

    // Compatibility decomposition splits accents off and folds full-width letters.
    // Malformed UTF-16 (a lone surrogate) cannot be normalized: read it as-is rather
    // than throwing, so odd input can never turn into an error or a bypass.
    private static string Decompose(string text)
    {
        try
        {
            return text.Normalize(NormalizationForm.FormKD);
        }
        catch (ArgumentException)
        {
            return text;
        }
    }
}
