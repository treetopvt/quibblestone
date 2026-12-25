// ----------------------------------------------------------------------------
//  GameHub, "Make us a story" part (ai-on-demand-generation/01): thin hub methods over
//  StoryMakerService, which holds all the rules.
//
//    GetStoryMaker   host    -> what the "Make us a story" screen should show
//    MakeStory       host    -> starts a story; "StoryMakerChanged" follows when it is done
//    ThrowAwayStory  host    -> drops the story waiting to be played
//    ReportStory     anyone  -> takes a story away from the whole room and saves it for review
//
//  Playing one needs no method of its own: the host passes its id to StartRound.
//
//  A PARTY ROOM IS NEVER OFFERED ONE (child-safety/03): it plays only party stories, and
//  these are written and checked for young children.
//
//  WHO COUNTS AS THE ADULT: the credential sent with THIS call. Signing in does not
//  reconnect, so the one sent when the phone connected can be out of date. A child who is handed the host role in an adult's room cannot type requests, and
//  a device the adult has unlinked stops working at once. The family is used for that one
//  call and never kept (see FamilyCapabilityResolver.ResolveAdultFamilyAsync).
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using QuibbleStone.Api.Ai.OnDemand;
using QuibbleStone.Api.Rooms;

namespace QuibbleStone.Api.Hubs;

public sealed partial class GameHub
{
    private static readonly StoryMakerDto StoryMakerOff = new(StoryMakerStates.Off);

    /// <summary>What the host's "Make us a story" screen should show. "off" for anyone who is not the host.</summary>
    /// <param name="code">The room's join code (case-insensitive).</param>
    /// <param name="credential">The caller's sign-in or family-device token, or null.</param>
    /// <param name="maker">The feature's service (method-injected: only these methods need it).</param>
    public async Task<StoryMakerDto> GetStoryMaker(string code, string? credential, [FromServices] StoryMakerService maker) =>
        FindHostedRoom(code) is { } room ? await maker.GetAsync(room, await ResolveAdultFamilyAsync(credential)) : StoryMakerOff;

    /// <summary>Starts a story from the host's idea and returns at once. The finished state arrives as "StoryMakerChanged".</summary>
    /// <param name="code">The room's join code (case-insensitive).</param>
    /// <param name="idea">What the host typed. Checked before anything else happens to it.</param>
    /// <param name="credential">The caller's sign-in or family-device token, or null.</param>
    /// <param name="maker">The feature's service.</param>
    /// <param name="hub">Outlives this hub instance, which is disposed as soon as the method returns.</param>
    public async Task<StoryMakerDto> MakeStory(
        string code,
        string idea,
        string? credential,
        [FromServices] StoryMakerService maker,
        [FromServices] IHubContext<GameHub> hub)
    {
        if (FindHostedRoom(code) is not { } room)
        {
            return StoryMakerOff;
        }

        var connectionId = Context.ConnectionId;
        return await maker.StartAsync(
            room,
            await ResolveAdultFamilyAsync(credential),
            idea,
            whenDone: state => hub.Clients.Client(connectionId).SendAsync("StoryMakerChanged", state));
    }

    /// <summary>Throws away the story waiting to be played.</summary>
    /// <param name="code">The room's join code (case-insensitive).</param>
    /// <param name="credential">The caller's sign-in or family-device token, or null.</param>
    /// <param name="maker">The feature's service.</param>
    public async Task<StoryMakerDto> ThrowAwayStory(string code, string? credential, [FromServices] StoryMakerService maker)
    {
        if (FindHostedRoom(code) is not { } room)
        {
            return StoryMakerOff;
        }

        maker.ThrowAway(room);
        return await maker.GetAsync(room, await ResolveAdultFamilyAsync(credential));
    }

    /// <summary>
    /// Any seated player reports a story made on request. It disappears from the room at once,
    /// everyone playing it goes back to the lobby, and an operator can read it. Returns false
    /// when the caller is not in the room or the story is not one of the room's own.
    /// </summary>
    /// <param name="code">The room's join code (case-insensitive).</param>
    /// <param name="storyId">The story on the reporter's screen.</param>
    /// <param name="maker">The feature's service.</param>
    public async Task<bool> ReportStory(string code, string storyId, [FromServices] StoryMakerService maker)
    {
        if (_rooms.TryGet(code) is not { } room
            || room.SnapshotPlayers().All(player => player.ConnectionId != Context.ConnectionId)
            || !await maker.ReportAsync(room, storyId))
        {
            return false;
        }

        if (room.CurrentRound?.TemplateId == storyId)
        {
            room.BackToLobby();
            await Clients.Group(room.Code).SendAsync(
                "RoundAborted",
                new RoundAbortedDto("Someone reported that story, so we've taken it away. Thanks for telling us!"));
        }

        return true;
    }

    private Room? FindHostedRoom(string code) =>
        _rooms.TryGet(code) is { } room && !room.AdultsOnly && room.IsHost(Context.ConnectionId) ? room : null;

    private Task<string?> ResolveAdultFamilyAsync(string? credential) =>
        _familyCapabilities.ResolveAdultFamilyAsync(credential, Context.ConnectionAborted);
}
