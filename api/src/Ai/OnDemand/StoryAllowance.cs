// ----------------------------------------------------------------------------
//  StoryAllowance - how many stories each family may ask for in a day
//  (ai-on-demand-generation/01).
//
//  TWO COUNTS: finished stories (the number families see) and tries. A failed try gives
//  the story back but still counts as a try, so nobody can spend the budget by sending
//  ideas that are always refused.
//
//  PRIVACY: a family is counted under a one-way code made with a secret that exists only
//  in this process. No email or account id is stored, and nothing is written to disk.
//
//  A RESTART FORGETS THE COUNTS. That is acceptable: the monthly spending cap in the AI
//  gate is the real limit, and this one only shares it out fairly.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Security.Cryptography;
using System.Text;

namespace QuibbleStone.Api.Ai.OnDemand;

/// <summary>Counts stories per family per UTC day. Thread-safe singleton.</summary>
public sealed class StoryAllowance
{
    /// <summary>Finished stories a family may have each day.</summary>
    public const int StoriesPerDay = 5;

    /// <summary>Attempts a family may make each day, finished or not.</summary>
    public const int TriesPerDay = 12;

    private readonly record struct Count(int Stories, int Tries);

    private readonly object _gate = new();
    private readonly byte[] _secret = RandomNumberGenerator.GetBytes(32);
    private readonly Dictionary<string, Count> _today = new(StringComparer.Ordinal);
    private readonly TimeProvider _clock;
    private DateOnly _day;

    public StoryAllowance(TimeProvider? clock = null) => _clock = clock ?? TimeProvider.System;

    /// <summary>How many stories the family can still have today.</summary>
    public int Left(string family)
    {
        lock (_gate)
        {
            return LeftOf(Today().GetValueOrDefault(CodeFor(family)));
        }
    }

    /// <summary>Takes one story, or returns false when today's are used up.</summary>
    public bool TryTake(string family)
    {
        lock (_gate)
        {
            var code = CodeFor(family);
            var count = Today().GetValueOrDefault(code);
            if (LeftOf(count) == 0)
            {
                return false;
            }

            _today[code] = new Count(count.Stories + 1, count.Tries + 1);
            return true;
        }
    }

    /// <summary>Gives back a story that was never finished. The try still counts.</summary>
    public void GiveBack(string family)
    {
        lock (_gate)
        {
            var code = CodeFor(family);
            if (Today().TryGetValue(code, out var count))
            {
                _today[code] = count with { Stories = Math.Max(0, count.Stories - 1) };
            }
        }
    }

    private static int LeftOf(Count count) => count.Tries >= TriesPerDay ? 0 : Math.Max(0, StoriesPerDay - count.Stories);

    /// <summary>Today's counts, emptied when the date has changed. Call under the lock.</summary>
    private Dictionary<string, Count> Today()
    {
        var day = DateOnly.FromDateTime(_clock.GetUtcNow().UtcDateTime);
        if (day != _day)
        {
            _today.Clear();
            _day = day;
        }

        return _today;
    }

    private string CodeFor(string family) =>
        Convert.ToHexString(HMACSHA256.HashData(_secret, Encoding.UTF8.GetBytes(family.Trim().ToLowerInvariant())));
}
