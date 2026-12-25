// ----------------------------------------------------------------------------
//  AzureTextSafety - ITextSafety backed by Azure AI Content Safety
//  (ai-on-demand-generation/01).
//
//  Two REST calls, so no extra SDK:
//    POST contentsafety/text:analyze       -> a severity for each of four categories
//    POST contentsafety/text:shieldPrompt  -> whether the text attacks the AI's instructions
//
//  STRICTEST SETTING: any severity above 0 in any category is Unsafe, and an answer that
//  leaves out a category is Unknown rather than assumed clean.
//
//  FAILS CLOSED: a timeout, an error status (the free tier answers 429 once its monthly
//  allowance is used), or an unreadable reply is Unknown. There is no retry: a family
//  can tap again, and a retry would spend the allowance twice.
//
//  SIGN-IN: ContentSafety:Key when set (local development only), otherwise the app's
//  managed identity, which infra/ai.bicep grants access to.
//
//  PRIVACY: the text is sent to Azure for the check and is never logged here.
//
//  Prose: hyphens / colons / parentheses, never em dashes.
// ----------------------------------------------------------------------------

using System.Net.Http.Headers;
using System.Text.Json;
using Azure.Core;

namespace QuibbleStone.Api.Ai.TextSafety;

/// <summary>Azure AI Content Safety over REST. Singleton.</summary>
public sealed class AzureTextSafety : ITextSafety
{
    private const string ApiVersion = "2024-09-01";
    private static readonly string[] Categories = ["Hate", "SelfHarm", "Sexual", "Violence"];
    private static readonly string[] Scopes = ["https://cognitiveservices.azure.com/.default"];

    private readonly HttpClient _http;
    private readonly string? _key;
    private readonly TokenCredential _identity;
    private readonly ILogger<AzureTextSafety> _logger;

    /// <summary>Constructs the client.</summary>
    /// <param name="http">A client whose base address is the resource endpoint and whose timeout bounds each check.</param>
    /// <param name="key">The resource key, or null to sign in as <paramref name="identity"/>.</param>
    /// <param name="identity">The app's own identity.</param>
    /// <param name="logger">For failures only. Never receives the text.</param>
    public AzureTextSafety(HttpClient http, string? key, TokenCredential identity, ILogger<AzureTextSafety> logger)
    {
        _http = http;
        _key = string.IsNullOrWhiteSpace(key) ? null : key;
        _identity = identity;
        _logger = logger;
    }

    /// <inheritdoc />
    public bool IsConfigured => true;

    /// <inheritdoc />
    public Task<TextSafetyVerdict> CheckContentAsync(string text, CancellationToken cancellationToken = default) =>
        AskAsync("text:analyze", new { text, categories = Categories, outputType = "FourSeverityLevels" }, ReadSeverities, cancellationToken);

    /// <inheritdoc />
    public Task<TextSafetyVerdict> CheckForTakeoverAsync(string text, CancellationToken cancellationToken = default) =>
        AskAsync("text:shieldPrompt", new { userPrompt = text, documents = Array.Empty<string>() }, ReadAttack, cancellationToken);

    private async Task<TextSafetyVerdict> AskAsync(
        string operation,
        object body,
        Func<JsonElement, TextSafetyVerdict> read,
        CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, $"contentsafety/{operation}?api-version={ApiVersion}")
            {
                Content = JsonContent.Create(body),
            };
            await SignInAsync(request, cancellationToken);

            using var response = await _http.SendAsync(request, cancellationToken);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("Content Safety {Operation} answered {Status}. Treating the text as unchecked.", operation, (int)response.StatusCode);
                return TextSafetyVerdict.Unknown;
            }

            using var reply = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cancellationToken));
            return read(reply.RootElement);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            _logger.LogWarning(ex, "Content Safety {Operation} failed. Treating the text as unchecked.", operation);
            return TextSafetyVerdict.Unknown;
        }
    }

    private async Task SignInAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (_key is not null)
        {
            request.Headers.Add("Ocp-Apim-Subscription-Key", _key);
            return;
        }

        var token = await _identity.GetTokenAsync(new TokenRequestContext(Scopes), cancellationToken);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
    }

    private static TextSafetyVerdict ReadSeverities(JsonElement reply)
    {
        var severities = reply.GetProperty("categoriesAnalysis")
            .EnumerateArray()
            .ToDictionary(item => item.GetProperty("category").GetString() ?? string.Empty, item => item.GetProperty("severity").GetInt32());
        return severities.Values.Any(severity => severity > 0) ? TextSafetyVerdict.Unsafe
            : Categories.All(severities.ContainsKey) ? TextSafetyVerdict.Safe
            : TextSafetyVerdict.Unknown;
    }

    private static TextSafetyVerdict ReadAttack(JsonElement reply) =>
        reply.GetProperty("userPromptAnalysis").GetProperty("attackDetected").GetBoolean()
            ? TextSafetyVerdict.Unsafe
            : TextSafetyVerdict.Safe;
}
