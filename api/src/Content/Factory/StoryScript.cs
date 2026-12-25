// ----------------------------------------------------------------------------
//  StoryScript - the plain-text format a story is moderated, edited and
//  stored in (ai-content-factory/01-02).
//
//      TITLE: The Wobbly Wizard
//      THEMES: fantasy, monsters
//      TEXT: Once upon a time a wizard wore
//      BLANK: adjective :: Give me a silly word :: How the hat felt :: itchy, loud, damp
//      TEXT: socks to the ball.
//      BANK: adjective :: itchy, loud, damp, wobbly, crunchy
//
//  WHY LINES AND NOT JSON: the AI cost gate moderates output line by line
//  (GatedAiCompletionClient.SplitItems). One field group per line means every piece
//  of the story is vetted on its own by the existing gate, with no second filter. It
//  is also readable enough for the operator to edit by hand. The AI itself writes an
//  easier format, which StoryReply turns into this one.
//
//  STRICT ON PURPOSE: Parse returns either a fully valid draft or one readable error.
//  A model reply that breaks a rule is thrown away (a retry costs a fraction of a
//  cent), and a hand edit that breaks one tells the operator which rule.
//
//  Pure static functions: no I/O, no state.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Text;

namespace QuibbleStone.Api.Content.Factory;

/// <summary>The outcome of <see cref="StoryScript.Parse"/>: exactly one of the two is set.</summary>
public sealed record StoryScriptResult(StoryDraft? Draft, string? Error);

/// <summary>Parses and formats the line-based story format.</summary>
public static class StoryScript
{
    /// <summary>Separates the fields of a BLANK or BANK line.</summary>
    public const string FieldSeparator = "::";

    /// <summary>Fewest blanks a story may have (a shorter one is over before it is funny).</summary>
    public const int MinBlanks = 4;

    /// <summary>Most blanks a story may have (matches the longest hand-written stories).</summary>
    public const int MaxBlanks = 10;

    /// <summary>Longest script accepted, checked before any parsing work.</summary>
    public const int MaxScriptLength = 8_000;

    private const int MaxTitleLength = 80;
    private const int MaxTextLength = 400;
    private const int MaxPromptLength = 80;
    private const int MaxSubHintLength = 120;
    private const int MaxWordLength = 30;
    private const int MaxThemes = 4;
    private const int MaxThemeLength = 24;
    private const int SparkWordCount = 3;
    private const int MinBankWords = 3;
    private const int MaxBankWords = 8;

    /// <summary>The blank categories the game understands. Mirrors BlankCategory in web/src/engine/template.ts.</summary>
    public static readonly IReadOnlyList<string> Categories =
        ["adjective", "noun", "plural-noun", "verb", "name", "place", "exclamation", "number"];

    /// <summary>Splits a script into its non-empty, trimmed lines: the units that get moderated.</summary>
    public static IReadOnlyList<string> Lines(string script) =>
        script.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    /// <summary>Parses a script into a valid draft, or explains the first rule it breaks.</summary>
    public static StoryScriptResult Parse(string? script)
    {
        if (string.IsNullOrWhiteSpace(script))
        {
            return Fail("The story is empty.");
        }

        if (script.Length > MaxScriptLength)
        {
            return Fail($"The story is longer than {MaxScriptLength} characters.");
        }

        string? title = null;
        IReadOnlyList<string>? themes = null;
        var body = new List<StorySegment>();
        var bank = new List<StoryWordBankGroup>();

        foreach (var line in Lines(script))
        {
            var colon = line.IndexOf(':');
            var tag = colon < 0 ? string.Empty : line[..colon].Trim().ToUpperInvariant();
            var value = colon < 0 ? string.Empty : line[(colon + 1)..].Trim();

            string? error;
            switch (tag)
            {
                case "TITLE":
                    error = title is not null ? "There is more than one TITLE line." : CheckLength(value, "TITLE", MaxTitleLength);
                    title = value;
                    break;
                case "THEMES":
                    error = themes is not null ? "There is more than one THEMES line." : ReadThemes(value, out themes);
                    break;
                case "TEXT":
                    error = CheckLength(value, "TEXT", MaxTextLength);
                    body.Add(new StorySegment(value, null));
                    break;
                case "BLANK":
                    error = ReadBlank(value, out var blank);
                    body.Add(new StorySegment(null, blank));
                    break;
                case "BANK":
                    error = ReadBank(value, bank);
                    break;
                default:
                    error = "Every line must start with TITLE:, THEMES:, TEXT:, BLANK: or BANK:.";
                    break;
            }

            if (error is not null)
            {
                return Fail(error);
            }
        }

        if (title is null)
        {
            return Fail("The story needs a TITLE line.");
        }

        if (CheckBody(body) is { } bodyError)
        {
            return Fail(bodyError);
        }

        if (CheckBankCoversBody(body, bank) is { } bankError)
        {
            return Fail(bankError);
        }

        return new StoryScriptResult(new StoryDraft(title, themes ?? [], SpaceOut(body), bank), null);
    }

    /// <summary>Writes a draft back out as a script. Parse(Format(draft)) yields an equal story.</summary>
    public static string Format(StoryDraft draft)
    {
        var script = new StringBuilder();
        script.Append("TITLE: ").Append(draft.Title).Append('\n');
        if (draft.Themes.Count > 0)
        {
            script.Append("THEMES: ").AppendJoin(", ", draft.Themes).Append('\n');
        }

        foreach (var segment in draft.Body)
        {
            if (segment.Blank is { } blank)
            {
                script.Append("BLANK: ")
                    .AppendJoin($" {FieldSeparator} ", blank.Category, blank.Prompt, blank.SubHint, string.Join(", ", blank.SparkWords))
                    .Append('\n');
            }
            else
            {
                script.Append("TEXT: ").Append(segment.Text?.Trim()).Append('\n');
            }
        }

        foreach (var group in draft.WordBank)
        {
            script.Append("BANK: ").Append(group.Category).Append($" {FieldSeparator} ").AppendJoin(", ", group.Words).Append('\n');
        }

        return script.ToString().TrimEnd();
    }

    private static StoryScriptResult Fail(string error) => new(null, error);

    private static string? CheckLength(string value, string field, int max) =>
        value.Length == 0 ? $"A {field} line is empty."
        : value.Length > max ? $"A {field} line is longer than {max} characters."
        : null;

    private static string? ReadThemes(string value, out IReadOnlyList<string> themes)
    {
        themes = SplitWords(value).Select(theme => theme.ToLowerInvariant().Replace(' ', '-')).ToArray();
        return themes.Count > MaxThemes ? $"Use at most {MaxThemes} themes."
            : themes.Any(theme => theme.Length > MaxThemeLength || !theme.All(ch => char.IsAsciiLetter(ch) || ch == '-'))
                ? "Themes may only contain letters and hyphens."
            : null;
    }

    private static string? ReadBlank(string value, out StoryBlank? blank)
    {
        blank = null;
        var fields = value.Split(FieldSeparator, StringSplitOptions.TrimEntries);
        if (fields.Length != 4)
        {
            return "A BLANK line needs a category, prompt, hint and three example words, separated by ::.";
        }

        var category = fields[0].ToLowerInvariant();
        if (!Categories.Contains(category))
        {
            return $"A BLANK line has an unknown category. Use one of: {string.Join(", ", Categories)}.";
        }

        var sparks = SplitWords(fields[3]);
        if (sparks.Count != SparkWordCount || sparks.Any(word => word.Length > MaxWordLength))
        {
            return $"A BLANK line needs exactly {SparkWordCount} short example words.";
        }

        blank = new StoryBlank(category, fields[1], fields[2], sparks);
        return CheckLength(fields[1], "BLANK prompt", MaxPromptLength) ?? CheckLength(fields[2], "BLANK hint", MaxSubHintLength);
    }

    private static string? ReadBank(string value, List<StoryWordBankGroup> bank)
    {
        var fields = value.Split(FieldSeparator, StringSplitOptions.TrimEntries);
        var category = fields[0].ToLowerInvariant();
        if (fields.Length != 2 || !Categories.Contains(category))
        {
            return "A BANK line needs a known category, then :: and its words.";
        }

        if (bank.Any(group => group.Category == category))
        {
            return $"There is more than one BANK line for {category}.";
        }

        var words = SplitWords(fields[1]);
        if (words.Count is < MinBankWords or > MaxBankWords || words.Any(word => word.Length > MaxWordLength))
        {
            return $"A BANK line needs {MinBankWords} to {MaxBankWords} short words.";
        }

        bank.Add(new StoryWordBankGroup(category, words));
        return null;
    }

    /// <summary>Text and blanks must alternate, starting and ending with text, so no sentence is missing a piece.</summary>
    private static string? CheckBody(List<StorySegment> body)
    {
        var blanks = body.Count(segment => segment.Blank is not null);
        if (blanks is < MinBlanks or > MaxBlanks)
        {
            return $"A story needs {MinBlanks} to {MaxBlanks} blanks. This one has {blanks}.";
        }

        for (var index = 0; index < body.Count; index++)
        {
            var shouldBeText = index % 2 == 0;
            if (shouldBeText != (body[index].Blank is null))
            {
                return "TEXT and BLANK lines must take turns, starting with TEXT.";
            }
        }

        return body[^1].Blank is null ? null : "The story must end with a TEXT line.";
    }

    /// <summary>A word bank is optional, but a partial one would strand a player with nothing to tap.</summary>
    private static string? CheckBankCoversBody(List<StorySegment> body, List<StoryWordBankGroup> bank)
    {
        if (bank.Count == 0)
        {
            return null;
        }

        var missing = body
            .Where(segment => segment.Blank is not null)
            .Select(segment => segment.Blank!.Category)
            .FirstOrDefault(category => bank.All(group => group.Category != category));
        return missing is null ? null : $"The word bank has no words for {missing}.";
    }

    /// <summary>
    /// Restores the spaces around blanks that trimming removed: one before a blank, and
    /// one after it unless the next text opens with punctuation that hugs the word.
    /// </summary>
    private static IReadOnlyList<StorySegment> SpaceOut(List<StorySegment> body) =>
        body.Select((segment, index) =>
        {
            if (segment.Text is not { } text)
            {
                return segment;
            }

            var before = index > 0 && !".,!?;:'\")".Contains(text[0]) ? " " : string.Empty;
            var after = index < body.Count - 1 && !text.EndsWith('(') ? " " : string.Empty;
            return new StorySegment(before + text + after, null);
        }).ToArray();

    private static IReadOnlyList<string> SplitWords(string value) =>
        value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
