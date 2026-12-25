// ----------------------------------------------------------------------------
//  SafetyTermList - the parsed blocklist and its matching rules (child-safety/01).
//
//  blocklist.txt carries four kinds of line, and the kind is what keeps the filter
//  strict without tripping on innocent words (the "Scunthorpe problem"):
//    term        blocked only as a WHOLE word ("ass" never touches "class")
//    *term*      blocked ANYWHERE inside a word ("fuck" catches "fucking"); only for
//                roots that no innocent word contains
//    two words   blocked as a PHRASE of neighboring words ("kill yourself")
//    +term       INNOCENT: a word or phrase removed before matching ("scunthorpe")
//    ~term       MILD: any of the first three, blocked unless the caller parses the
//                list for an adults-only party room
//
//  Terms are written in plain letters. Immutable after parsing, so one instance is
//  safely shared by every request.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Safety;

/// <summary>An immutable set of blocked words, roots, and phrases plus innocent exceptions.</summary>
public sealed class SafetyTermList
{
    private readonly ILookup<string, LetterRuns> _words;
    private readonly LetterRuns[] _roots;
    private readonly LetterRuns[][] _phrases;
    private readonly LetterRuns[][] _innocent;

    private SafetyTermList(List<string> words, List<string> roots, List<string> phrases, List<string> innocent)
    {
        // A root is also a whole word, so MatchesWholeWord sees it too.
        _words = words.Concat(roots).Select(word => new LetterRuns(word)).ToLookup(runs => runs.Key, StringComparer.Ordinal);
        _roots = roots.Select(root => new LetterRuns(root)).ToArray();
        _phrases = phrases.Select(ToPhrase).ToArray();
        _innocent = innocent.Select(ToPhrase).ToArray();
    }

    /// <summary>Parses the list format described in the file header.</summary>
    /// <param name="lines">The raw list, one entry per line.</param>
    /// <param name="allowMild">True leaves the entries marked "~" out, for an adults-only party room.</param>
    public static SafetyTermList Parse(IEnumerable<string> lines, bool allowMild = false)
    {
        List<string> words = [], roots = [], phrases = [], innocent = [];
        foreach (var raw in lines.Select(line => line.Trim().ToLowerInvariant()))
        {
            var isMild = raw.StartsWith('~');
            if (raw.Length == 0 || raw[0] == '#' || (isMild && allowMild))
            {
                continue;
            }
            var line = isMild ? raw[1..] : raw;
            if (line[0] == '+')
            {
                innocent.Add(line[1..].Trim());
            }
            else if (line.Length > 2 && line[0] == '*' && line[^1] == '*')
            {
                roots.Add(line[1..^1]);
            }
            else if (line.Contains(' '))
            {
                phrases.Add(line);
            }
            else
            {
                words.Add(line);
            }
        }
        return new SafetyTermList(words, roots, phrases, innocent);
    }

    /// <summary>
    /// True when any token is a blocked word, contains a blocked root, or starts a
    /// blocked phrase, after innocent words and phrases are set aside.
    /// </summary>
    public bool MatchesAny(IReadOnlyList<string> tokens)
    {
        var words = tokens.Select(token => new LetterRuns(token)).ToArray();
        var innocent = MarkInnocent(words);

        for (var i = 0; i < words.Length; i++)
        {
            if (innocent[i])
            {
                continue;
            }
            if (IsBlockedWord(words[i])
                || _roots.Any(words[i].Contains)
                || _phrases.Any(phrase => PhraseStartsAt(words, phrase, i)))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Whole-word test only. Used for words rebuilt by dropping separators, where a
    /// root search would misfire ("wash-it" is not a swear word).
    /// </summary>
    public bool MatchesWholeWord(string token)
    {
        var word = new LetterRuns(token);
        return IsBlockedWord(word) && !MarkInnocent([word])[0];
    }

    private bool IsBlockedWord(LetterRuns word) => _words[word.Key].Any(word.Matches);

    private bool[] MarkInnocent(LetterRuns[] words)
    {
        var marked = new bool[words.Length];
        for (var i = 0; i < words.Length; i++)
        {
            foreach (var phrase in _innocent.Where(phrase => PhraseStartsAt(words, phrase, i)))
            {
                Array.Fill(marked, true, i, phrase.Length);
            }
        }
        return marked;
    }

    private static bool PhraseStartsAt(LetterRuns[] words, LetterRuns[] phrase, int start)
    {
        if (start + phrase.Length > words.Length)
        {
            return false;
        }
        for (var i = 0; i < phrase.Length; i++)
        {
            if (!words[start + i].Matches(phrase[i]))
            {
                return false;
            }
        }
        return true;
    }

    private static LetterRuns[] ToPhrase(string text) =>
        text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word => new LetterRuns(word)).ToArray();
}
