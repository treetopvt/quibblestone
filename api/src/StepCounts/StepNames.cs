// ----------------------------------------------------------------------------
//  StepNames - the complete list of steps we count (analytics/02).
//
//  A step count answers "how many games got this far?", so the owner can see where
//  people stop. A stored total is a day, one of these names, and a number. There is
//  nowhere to put a nickname, a room code, a word, or any kind of id.
//
//  The web console owns the wording and order shown to a person
//  (web/src/admin/stepTotals.ts). Keep the two lists in step by hand.
// ----------------------------------------------------------------------------

namespace QuibbleStone.Api.StepCounts;

public static class StepNames
{
    // --- An invite link, counted once per link per page load. Reported by the browser,
    //     because the server cannot see someone who opens a link and never presses Join.
    public const string InviteOpened = "invite-opened";
    public const string InviteTried = "invite-tried";
    public const string InviteJoined = "invite-joined";

    // --- A game, each counted at most once per room (see GameSteps).
    public const string RoomCreated = "room-created";
    public const string CrewJoined = "crew-joined";
    public const string FirstRoundStarted = "first-round-started";
    public const string FirstRoundFinished = "first-round-finished";
    public const string PlayedAgain = "played-again";

    // --- Every player seated by a join, and every join turned away, by reason.
    public const string PlayerJoined = "player-joined";
    public const string RefusedRoomNotFound = "refused-room-not-found";
    public const string RefusedRoundRunning = "refused-round-running";
    public const string RefusedRoomFull = "refused-room-full";
    public const string RefusedNameTaken = "refused-name-taken";
    public const string RefusedNameBlocked = "refused-name-blocked";
    public const string RefusedNameLength = "refused-name-length";
    public const string RefusedFamilyDevice = "refused-family-device";

    /// <summary>An adults-only room asked for the age question. Not the answer, which never reaches us.</summary>
    public const string AskedAge = "asked-age";

    /// <summary>The only steps a browser may report. Anything else it sends is dropped.</summary>
    public static readonly IReadOnlySet<string> FromBrowser =
        new HashSet<string>(StringComparer.Ordinal) { InviteOpened, InviteTried, InviteJoined };
}
