// ----------------------------------------------------------------------------
//  LetterRuns - a word as a sequence of (letter, how many times in a row), used to
//  match padded spellings without blocking shorter innocent words (child-safety/01).
//
//  A candidate matches a term when the letters agree in order and every run in the
//  candidate is AT LEAST as long as the term's. So "fuuuck" matches "fuck" and
//  "asss" matches "ass", but "as" does not match "ass" and "Niger" does not match
//  its double-g look-alike.
//
//  Pure and immutable.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.Safety;

/// <summary>A run-length view of one word, compared with "at least as long" runs.</summary>
public sealed class LetterRuns
{
    private readonly (char Letter, int Count)[] _runs;

    /// <summary>The word with each run reduced to one letter: a cheap lookup key.</summary>
    public string Key { get; }

    /// <summary>Builds the run view of <paramref name="word"/> (letters only).</summary>
    public LetterRuns(string word)
    {
        var runs = new List<(char Letter, int Count)>(word.Length);
        foreach (var letter in word)
        {
            if (runs.Count > 0 && runs[^1].Letter == letter)
            {
                runs[^1] = (letter, runs[^1].Count + 1);
            }
            else
            {
                runs.Add((letter, 1));
            }
        }
        _runs = runs.ToArray();
        Key = string.Concat(_runs.Select(run => run.Letter));
    }

    /// <summary>True when this whole word is a (possibly padded) spelling of the term.</summary>
    public bool Matches(LetterRuns term) =>
        _runs.Length == term._runs.Length && MatchesAt(term, 0);

    /// <summary>True when the term appears anywhere inside this word.</summary>
    public bool Contains(LetterRuns term)
    {
        for (var offset = 0; offset + term._runs.Length <= _runs.Length; offset++)
        {
            if (MatchesAt(term, offset))
            {
                return true;
            }
        }
        return false;
    }

    private bool MatchesAt(LetterRuns term, int offset)
    {
        for (var i = 0; i < term._runs.Length; i++)
        {
            var mine = _runs[offset + i];
            if (mine.Letter != term._runs[i].Letter || mine.Count < term._runs[i].Count)
            {
                return false;
            }
        }
        return true;
    }
}
