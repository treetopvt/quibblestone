// ----------------------------------------------------------------------------
//  StoryReply - reads the AI's answer and turns it into a story (ai-content-factory/01,
//  ai-on-demand-generation/01).
//
//      TITLE: The Runaway Pancake
//      THEMES: breakfast, surprises
//      STORY: Dad flipped a pancake so [1 adjective] that it flew to [2 place]. We had toast.
//      WORD 1 :: Give me a describing word :: How big is it? :: giant, floppy, sticky, tiny, loud
//      WORD 2 :: Give me a place :: Near or far :: the moon, Ohio, a pond, Grandma's house, a cave
//
//  WHY NOT StoryScript DIRECTLY: that format cuts each sentence into pieces with a long
//  BLANK line between them. The first live trial showed what that does to a model: it lost
//  its own sentences, left out punctuation, and usually broke the format. Here the model
//  writes ordinary prose and this file does the cutting.
//
//  THE WORD BANK IS BUILT HERE from the example words, so a category can never be missing.
//
//  FINISHED STORIES ONLY: a story that stops mid-sentence, or runs on without punctuation, is
//  turned down here. Every reason is written so it can be sent back to the model.
//
//  StoryScript still has the last word on size and shape, and stays the format stories are
//  stored and edited in. Pure static functions.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Text.RegularExpressions;

namespace QuibbleStone.Api.Content.Factory;

/// <summary>Parses the AI's prose-with-markers format into a valid draft.</summary>
public static partial class StoryReply
{
    private const int MinSentences = 4;
    private const int MaxSentenceWords = 40;
    private const int ExampleWords = 3;
    private const int MaxBankWords = 8;
    private const int MaxWordLength = 30;

    [GeneratedRegex(@"\[\s*(\d{1,2})\s*[:\-]?\s*([A-Za-z][A-Za-z \-]*)\]")]
    private static partial Regex Marker();

    [GeneratedRegex(@"^WORD\s*(\d{1,2})\s*:+\s*(.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex WordLine();

    // Closing quotes and brackets may follow the final mark.
    [GeneratedRegex("[.!?][\"'\u201D\u2019)]*$")]
    private static partial Regex Finished();

    [GeneratedRegex(@"[.!?]+")]
    private static partial Regex SentenceEnd();

    private sealed record WordHelp(string Prompt, string Hint, IReadOnlyList<string> Words);

    /// <summary>Reads a whole reply into a valid draft, or gives one reason it cannot be used.</summary>
    /// <param name="lines">The reply's lines, already moderated one by one.</param>
    public static StoryScriptResult Parse(IReadOnlyList<string> lines)
    {
        var title = string.Empty;
        var themes = string.Empty;
        var story = new List<string>();
        var help = new Dictionary<int, WordHelp>();

        foreach (var raw in lines)
        {
            // Models like to add bold marks and bullets. They carry no meaning here.
            var line = raw.Replace("**", string.Empty).TrimStart('#', '-', ' ').Trim();
            if (WordLine().Match(line) is { Success: true } word)
            {
                if (ReadHelp(word.Groups[2].Value) is not { } read)
                {
                    return Fail("Every WORD line needs a prompt, a hint and five example words, separated by ::.");
                }

                help[int.Parse(word.Groups[1].Value)] = read;
            }
            else if (After(line, "TITLE:") is { } titleText)
            {
                title = titleText;
            }
            else if (After(line, "THEMES:") is { } themeText)
            {
                themes = themeText;
            }
            else if (After(line, "STORY:") is { } storyText)
            {
                story.Add(storyText);
            }
            else if (story.Count > 0 && help.Count == 0)
            {
                // The story may run over several lines.
                story.Add(line);
            }
            else
            {
                return Fail("Every line must start with TITLE:, THEMES:, STORY: or WORD.");
            }
        }

        var prose = string.Join(' ', story).Trim();
        if (WritingProblem(prose) is { } problem)
        {
            return Fail(problem);
        }

        if (Cut(prose, help, out var body) is { } cutProblem)
        {
            return Fail(cutProblem);
        }

        return StoryScript.Parse(StoryScript.Format(new StoryDraft(title, ReadThemes(themes), body, BuildBank(body, help))));
    }

    /// <summary>What is wrong with the writing itself, or null.</summary>
    private static string? WritingProblem(string prose)
    {
        if (prose.Length == 0)
        {
            return "There is no STORY line.";
        }

        if (!Finished().IsMatch(prose))
        {
            return "The story stops before it is finished. End it with a complete sentence.";
        }

        if (prose.Contains("(s)", StringComparison.OrdinalIgnoreCase))
        {
            return "Never write (s). Choose the singular or the plural.";
        }

        var sentences = SentenceEnd().Split(Marker().Replace(prose, "word"))
            .Select(sentence => sentence.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length)
            .Where(words => words > 1)
            .ToArray();
        return sentences.Length < MinSentences ? $"The story needs at least {MinSentences} full sentences, each with its own punctuation."
            : sentences.Any(words => words > MaxSentenceWords) ? "A sentence runs on too long. Use short sentences with full punctuation."
            : null;
    }

    /// <summary>Cuts the prose at its markers into text and blanks, taking turns. Returns a problem, or null.</summary>
    private static string? Cut(string prose, Dictionary<int, WordHelp> help, out List<StorySegment> body)
    {
        body = [];
        var used = new HashSet<int>();
        var from = 0;
        foreach (Match marker in Marker().Matches(prose))
        {
            var number = int.Parse(marker.Groups[1].Value);
            if (ReadCategory(marker.Groups[2].Value) is not { } category)
            {
                return $"A blank has an unknown category. Use one of: {string.Join(", ", StoryScript.Categories)}.";
            }

            if (!used.Add(number))
            {
                return "Each blank needs its own number, used once.";
            }

            if (!help.TryGetValue(number, out var words))
            {
                return "Every blank in the story needs a WORD line with the same number.";
            }

            var text = prose[from..marker.Index].Trim();
            if (text.Length == 0)
            {
                return "Put story words before the first blank and between every two blanks.";
            }

            body.Add(new StorySegment(text, null));
            body.Add(new StorySegment(null, new StoryBlank(category, words.Prompt, words.Hint, [.. words.Words.Take(ExampleWords)])));
            from = marker.Index + marker.Length;
        }

        body.Add(new StorySegment(prose[from..].Trim(), null));
        // A leftover bracket is a marker the pattern could not read.
        return body.Any(segment => segment.Text?.Contains('[') == true)
            ? "Write every blank as a number and a category in square brackets, like [1 adjective]."
            : null;
    }

    /// <summary>One group for each category in the story, taking words from each of its blanks in turn.</summary>
    private static List<StoryWordBankGroup> BuildBank(List<StorySegment> body, Dictionary<int, WordHelp> help)
    {
        // The full word lists, found again by the three examples each blank kept.
        IReadOnlyList<string> AllWords(StoryBlank blank) =>
            help.Values.First(entry => entry.Words.Take(ExampleWords).SequenceEqual(blank.SparkWords)).Words;

        return body
            .Select(segment => segment.Blank)
            .OfType<StoryBlank>()
            .GroupBy(blank => blank.Category)
            .Select(group => new StoryWordBankGroup(
                group.Key,
                [.. group
                    .SelectMany(blank => AllWords(blank).Select((word, index) => (word, index)))
                    .OrderBy(entry => entry.index)
                    .Select(entry => entry.word)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(MaxBankWords)]))
            .ToList();
    }

    private static WordHelp? ReadHelp(string value)
    {
        var fields = value.Split(StoryScript.FieldSeparator, StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        // Some replies repeat the category first. It is already in the story.
        if (fields.Length == 4)
        {
            fields = fields[1..];
        }

        if (fields.Length != 3)
        {
            return null;
        }

        var words = fields[2]
            .Split(',', StringSplitOptions.TrimEntries)
            .Select(word => word.Trim('"', '.', ' '))
            .Where(word => word.Length is > 0 and <= MaxWordLength)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        return words.Length >= ExampleWords ? new WordHelp(fields[0], fields[1], words) : null;
    }

    /// <summary>Accepts small variations such as "plural noun" and "verb ending in ing".</summary>
    private static string? ReadCategory(string value)
    {
        var tidy = value.Trim().ToLowerInvariant().Replace(' ', '-');
        return tidy.StartsWith("plural", StringComparison.Ordinal) ? "plural-noun"
            : StoryScript.Categories.FirstOrDefault(category => tidy == category || tidy.StartsWith(category + "-", StringComparison.Ordinal));
    }

    /// <summary>Themes only sort the library, so an odd one is dropped rather than costing the story.</summary>
    private static string[] ReadThemes(string value) =>
        value.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(theme => theme.TrimEnd('.'))
            .Where(theme => theme.Length is > 0 and <= 24 && theme.All(ch => char.IsAsciiLetter(ch) || ch is ' ' or '-'))
            .Take(3)
            .ToArray();

    private static string? After(string line, string tag) =>
        line.StartsWith(tag, StringComparison.OrdinalIgnoreCase) ? line[tag.Length..].Trim() : null;

    private static StoryScriptResult Fail(string error) => new(null, error);
}
