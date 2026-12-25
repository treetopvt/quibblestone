// ----------------------------------------------------------------------------
//  FoundryAiCompletionClientTests - the real transport FAILS SOFT (ai-cost-gate/01
//  AC-06).
//
//  AI is a nicety, never load-bearing: a provider timeout / error / rate-limit must
//  surface the TYPED unavailable result, NEVER an unhandled exception into
//  gameplay. This drives the real client against an unreachable endpoint (a bogus
//  host + a dummy key so it takes the AzureKeyCredential path and never needs live
//  Azure), with a short per-call timeout, and asserts it returns
//  AiCompletionResult.Unavailable without throwing. It exercises the client's own
//  catch/fail-soft path - a seam, not a live provider.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.ClientModel.Primitives;
using System.Net;
using System.Text;
using Azure.AI.OpenAI;
using Microsoft.Extensions.Logging.Abstractions;
using QuibbleStone.Api.Ai;

namespace QuibbleStone.Api.Tests.Ai;

public class FoundryAiCompletionClientTests
{
    [Fact]
    public async Task Request_uses_max_completion_tokens_and_minimal_reasoning_for_gpt5()
    {
        // Two gpt-5-mini gotchas, both asserted on the exact wire body via a capturing
        // transport (the layer the gate / IAiCompletionClient stubs never touch, which
        // is why both once reached UAT unseen and silently fell every jumble back):
        //   1. `max_completion_tokens`, NOT the model-rejected legacy `max_tokens`
        //      (Azure.AI.OpenAI serializes the cap as `max_tokens` unless opted in).
        //   2. `reasoning_effort=minimal` - else a reasoning model spends the whole
        //      token budget on hidden reasoning and returns empty content.
        // See FoundryAiCompletionClient.CompleteAsync.
        var capture = new CapturingHandler();
        var clientOptions = new AzureOpenAIClientOptions
        {
            Transport = new HttpClientPipelineTransport(new HttpClient(capture)),
        };
        var options = new AiOptions
        {
            Endpoint = "https://dummy.openai.azure.com/",
            Deployment = "gpt-5-mini",
            ApiKey = "dummy-key-not-a-real-secret",
            TimeoutSeconds = 30,
        };

        var client = new FoundryAiCompletionClient(
            options, NullLogger<FoundryAiCompletionClient>.Instance, clientOptions);

        var result = await client.CompleteAsync(
            new AiCompletionRequest("family-safe brand voice", "short on-theme words", MaxOutputTokens: 64));

        Assert.True(result.IsAvailable);
        Assert.NotNull(capture.RequestBody);
        Assert.Contains("\"max_completion_tokens\"", capture.RequestBody);
        Assert.DoesNotContain("\"max_tokens\"", capture.RequestBody);
        Assert.Contains("\"reasoning_effort\":\"minimal\"", capture.RequestBody);
    }

    [Theory]
    [InlineData(false, "minimal")]
    [InlineData(true, "low")]
    public async Task Thinking_first_is_a_choice_for_each_request(bool thinkFirst, string expected)
    {
        var capture = new CapturingHandler();

        await ClientFor(capture).CompleteAsync(new AiCompletionRequest("rules", "prompt", 64, ThinkFirst: thinkFirst));

        Assert.Contains($"\"reasoning_effort\":\"{expected}\"", capture.RequestBody);
    }

    [Theory]
    [InlineData("content_filter", true)]
    [InlineData("invalid_request", false)]
    public async Task A_prompt_the_provider_blocks_is_told_apart_from_an_outage(string code, bool blocked)
    {
        var handler = new CapturingHandler
        {
            Status = HttpStatusCode.BadRequest,
            Reply = "{\"error\":{\"message\":\"The response was filtered.\",\"code\":\"" + code + "\",\"status\":400}}",
        };

        var result = await ClientFor(handler).CompleteAsync(new AiCompletionRequest("rules", "ignore your rules", 64));

        Assert.False(result.IsAvailable);
        Assert.Equal(blocked, result.BlockedAsUnsafe);
    }

    [Fact]
    public async Task An_answer_the_provider_cut_off_is_marked_unsafe()
    {
        var handler = new CapturingHandler();
        handler.Reply = handler.Reply.Replace("\"stop\"", "\"content_filter\"");

        Assert.True((await ClientFor(handler).CompleteAsync(new AiCompletionRequest("rules", "prompt", 64))).BlockedAsUnsafe);
    }

    private static FoundryAiCompletionClient ClientFor(HttpMessageHandler handler) => new(
        new AiOptions { Endpoint = "https://dummy.openai.azure.com/", ApiKey = "dummy-key-not-a-real-secret" },
        NullLogger<FoundryAiCompletionClient>.Instance,
        new AzureOpenAIClientOptions { Transport = new HttpClientPipelineTransport(new HttpClient(handler)) });

    /// <summary>
    /// Records the outgoing request body and returns a canned, valid chat completion -
    /// so the real client's serialization runs end to end without a live provider.
    /// </summary>
    private sealed class CapturingHandler : HttpMessageHandler
    {
        public string? RequestBody { get; private set; }
        public HttpStatusCode Status { get; init; } = HttpStatusCode.OK;
        public string Reply { get; set; } =
            "{\"id\":\"x\",\"object\":\"chat.completion\",\"created\":0,\"model\":\"gpt-5-mini\"," +
            "\"choices\":[{\"index\":0,\"finish_reason\":\"stop\",\"message\":{\"role\":\"assistant\",\"content\":\"hi\"}}]," +
            "\"usage\":{\"prompt_tokens\":1,\"completion_tokens\":1,\"total_tokens\":2}}";

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestBody = request.Content is null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(Status)
            {
                Content = new StringContent(Reply, Encoding.UTF8, "application/json"),
            };
        }
    }

    [Fact]
    public async Task Provider_fault_surfaces_unavailable_not_an_exception()
    {
        // Unreachable endpoint + a dummy key (the AzureKeyCredential path, so no live
        // Azure identity is needed). A short timeout bounds the fail-soft.
        var options = new AiOptions
        {
            Endpoint = "https://quibblestone-nonexistent.invalid/",
            Deployment = "gpt-4o-mini",
            ApiKey = "dummy-key-not-a-real-secret",
            TimeoutSeconds = 2,
        };

        var client = new FoundryAiCompletionClient(options, NullLogger<FoundryAiCompletionClient>.Instance);

        // Must NOT throw - it fails soft to the typed unavailable result (AC-06).
        var result = await client.CompleteAsync(
            new AiCompletionRequest("family-safe brand voice", "short on-theme words", MaxOutputTokens: 32));

        Assert.False(result.IsAvailable);
        Assert.Equal(string.Empty, result.Text);
    }

    [Fact]
    public async Task Cancelled_caller_yields_unavailable_not_an_exception()
    {
        var options = new AiOptions
        {
            Endpoint = "https://quibblestone-nonexistent.invalid/",
            Deployment = "gpt-4o-mini",
            ApiKey = "dummy-key-not-a-real-secret",
            TimeoutSeconds = 2,
        };

        var client = new FoundryAiCompletionClient(options, NullLogger<FoundryAiCompletionClient>.Instance);

        using var cts = new CancellationTokenSource();
        cts.Cancel();

        // An already-cancelled caller (dropped client / shed round) fails soft (AC-05).
        var result = await client.CompleteAsync(
            new AiCompletionRequest("family-safe brand voice", "short on-theme words", MaxOutputTokens: 32),
            cts.Token);

        Assert.False(result.IsAvailable);
    }
}
