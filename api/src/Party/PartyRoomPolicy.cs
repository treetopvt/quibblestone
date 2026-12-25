// ----------------------------------------------------------------------------
//  PartyRoomPolicy - the ONE rule for who may open an adults-only party room
//  (child-safety/03, game-modes/09).
//
//  THREE QUESTIONS, IN ORDER:
//    1. Is the mode switched on? (setting "party.enabled")
//    2. Is the person opening it a grown-up? The app's existing adult signal decides: a
//       signed-in account, or a family device that account marked as an adult's
//       (IAdultSignalResolver). A device linked to a family but NOT marked is treated as a
//       child's, so it is told nothing about the mode.
//    3. Is it paid for? Only asked when "party.requiresPlan" is on. The key "play.party"
//       or the family plan's "library.full" satisfies it. The setting is off by default,
//       so the mode is free until an operator turns it on; no code changes either way.
//
//  Guests never need an account or a plan. GameHub.JoinRoom puts the age question to them.
//
//  Both the hub (which enforces) and GET /api/party (which tells the web app what to show)
//  ask this class, so the screen and the server cannot disagree.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using QuibbleStone.Api.Accounts;
using QuibbleStone.Api.Entitlements;
using QuibbleStone.Api.Settings;

namespace QuibbleStone.Api.Party;

/// <summary>Whether a caller may open a party room, and if not, what is missing.</summary>
public enum PartyHosting
{
    /// <summary>Not offered: the mode is off, or this device belongs to a child. Show nothing.</summary>
    Unavailable,

    /// <summary>No adult signal yet. A grown-up can sign in to host.</summary>
    NeedsAdult,

    /// <summary>A grown-up, but the mode needs a plan they do not hold.</summary>
    NeedsPlan,

    /// <summary>May open a party room.</summary>
    Allowed,
}

/// <summary>Decides who may open an adults-only party room. See the file header.</summary>
public sealed class PartyRoomPolicy
{
    private readonly IRuntimeSettingsService _settings;

    /// <summary>Constructs the policy over the runtime settings that switch the mode and its price.</summary>
    public PartyRoomPolicy(IRuntimeSettingsService settings) => _settings = settings;

    /// <summary>Applies the rule in the file header.</summary>
    /// <param name="caller">What the caller's credential resolved to, or null when they presented none.</param>
    /// <param name="ct">Cancellation for the settings reads.</param>
    public async ValueTask<PartyHosting> EvaluateAsync(ResolvedConnectionIdentity? caller, CancellationToken ct = default)
    {
        if (IsChildDevice(caller) || !await _settings.GetBoolAsync(SettingsCatalog.PartyEnabled, ct))
        {
            return PartyHosting.Unavailable;
        }
        if (caller is not { AdultUnlocked: true } adult)
        {
            return PartyHosting.NeedsAdult;
        }
        if (!await _settings.GetBoolAsync(SettingsCatalog.PartyRequiresPlan, ct))
        {
            return PartyHosting.Allowed;
        }
        return adult.Capabilities.IsUnlocked(EntitlementCatalog.PlayParty)
            || adult.Capabilities.IsUnlocked(EntitlementCatalog.LibraryFull)
                ? PartyHosting.Allowed
                : PartyHosting.NeedsPlan;
    }

    /// <summary>
    /// True when the caller is a family device its grown-up has not marked as an adult's.
    /// Such a device can neither open nor join a party room, whatever age it claims.
    /// </summary>
    /// <param name="caller">What the caller's credential resolved to, or null.</param>
    public static bool IsChildDevice(ResolvedConnectionIdentity? caller) => caller is { AdultUnlocked: false };
}
