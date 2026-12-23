using System.Text;
using System.Text.Json;
using Anthropic;
using Anthropic.Exceptions;
using Anthropic.Helpers;
using Anthropic.Models.Beta.Messages;
using GradeX.Application.Common;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GradeX.AI.Evaluation;

/// <summary>The "Ai" section of the configuration. Keep the key in user secrets or an environment variable, never in a file of the repository.</summary>
public sealed class AiOptions
{
    public const string Section = "Ai";
    public string? ApiKey { get; set; }
    public string Model { get; set; } = "claude-opus-5-5";
    /// <summary>Evaluate every book as soon as it is handed over. Off: an administrator starts it.</summary>
    public bool AutoEvaluate { get; set; } = true;
    /// <summary>Another address for the service, for a proxy or a test.</summary>
    public string? BaseUrl { get; set; }
}

/// <summary>
/// Has Claude read and mark an answer book in two separate steps. First it reads the pages and ties each answer to its
/// question without being shown the answer key, so the key cannot colour what it reads. After the ties are confirmed it
/// marks them against the key and rubric. No request holds a name, roll number or barcode; see <see cref="ReadingRequest"/>.
/// </summary>
public sealed class ClaudeAnswerEvaluator(IOptions<AiOptions> options, ILogger<ClaudeAnswerEvaluator> logger) : IAnswerEvaluator
{
    private const int MaximumTokens = 64_000;
    /// <summary>The service takes 32 MB a request; images grow by a third when encoded.</summary>
    private const long MaximumImageBytes = 22L * 1024 * 1024;

    private readonly AiOptions _options = options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);
    public bool IsAutomatic => _options.AutoEvaluate;

    public Task<ReadingResult> ReadAsync(ReadingRequest request, CancellationToken ct) => CallAsync(request.Pages, async client =>
    {
        var (reading, input, output, model) = await AskAsync<Reading>(client, EvaluationPrompts.Reading(request), EvaluationPrompts.ReadingSchema,
            [.. request.Pages.SelectMany(Page), Text("Read these pages and return every answer.")], ct);
        var refs = request.Questions.Select(q => q.Ref).ToHashSet();
        var sent = request.Pages.Select(p => p.Number).ToHashSet();
        // Writing tied to a question that does not exist is still writing a person must look at.
        var answers = reading.Answers.Where(a => !string.IsNullOrWhiteSpace(a.Transcript))
            .Select(a => refs.Contains(a.Question)
                ? new ReadResult(a.Question, [.. a.Pages.Where(sent.Contains).Distinct().Order()], a.Transcript, a.ReadingConfidence, a.MappingConfidence, a.Note)
                : new ReadResult(null, [.. a.Pages.Where(sent.Contains).Distinct().Order()], a.Transcript, a.ReadingConfidence, 0, Join(a.Note, $"Tied to \"{a.Question}\", which is not a question of this paper.")))
            .Concat(reading.Unmatched.Where(u => !string.IsNullOrWhiteSpace(u.Transcript))
                .Select(u => new ReadResult(null, sent.Contains(u.Page) ? [u.Page] : [], u.Transcript, 1, 0, u.Note)));
        return new ReadingResult($"Claude ({model})", [.. answers], input, output);
    });

    public Task<MarkingResult> MarkAsync(MarkingRequest request, CancellationToken ct) => CallAsync(request.Pages, async client =>
    {
        var (marking, input, output, model) = await AskAsync<Marking>(client, EvaluationPrompts.Marking(request), EvaluationPrompts.MarkingSchema,
            [.. request.Pages.SelectMany(Page), Text(EvaluationPrompts.Answers(request.Answers))], ct);
        return new MarkingResult($"Claude ({model})",
            [.. marking.Answers.Select(a => new MarkResult(a.Question, [.. a.Criteria.Select(c => new CriterionMark(c.Number, c.Marks, c.Reason))], a.Confidence, a.Reasoning, a.Feedback, a.ReviewReason))],
            input, output);
    });

    private static string Join(string? first, string second) => string.IsNullOrWhiteSpace(first) ? second : $"{first} {second}";

    private async Task<T> CallAsync<T>(IReadOnlyList<EvaluationPage> pages, Func<AnthropicClient, Task<T>> call)
    {
        if (!IsConfigured) throw new BusinessRuleException("AI evaluation is not set up yet: the server has no API key for it.");
        if (pages.Sum(p => (long)p.Jpeg.Length) > MaximumImageBytes)
            throw new BusinessRuleException("This answer book has too many pages for the AI to read at once. Mark it by hand.");
        using var client = new AnthropicClient
        {
            ApiKey = _options.ApiKey, MaxRetries = 4, Timeout = TimeSpan.FromMinutes(20),
            BaseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl) ? "https://api.anthropic.com" : _options.BaseUrl
        };
        try
        {
            return await call(client);
        }
        catch (AnthropicApiException ex)
        {
            logger.LogError("The AI service answered {Status}: {Message}", ex.StatusCode, ex.Message);
            throw ex switch
            {
                AnthropicUnauthorizedException or AnthropicForbiddenException => new BusinessRuleException("The AI service did not accept the API key. Ask the system administrator to check it."),
                AnthropicRateLimitException => new ServiceBusyException("The AI service is busy: the limit of the account was reached."),
                Anthropic5xxException => new ServiceBusyException("The AI service is not available at the moment."),
                _ => new BusinessRuleException("The AI service refused the request. Ask the system administrator to check the account and the server log.")
            };
        }
        catch (AnthropicIOException ex)
        {
            logger.LogError("The AI service could not be reached: {Message}", ex.Message);
            throw new ServiceBusyException("The AI service could not be reached. Check the internet connection of the server.");
        }
    }

    private async Task<(T Answer, long Input, long Output, string Model)> AskAsync<T>(AnthropicClient client, string system, Dictionary<string, JsonElement> schema,
        List<BetaContentBlockParam> content, CancellationToken ct)
    {
        var message = await client.Beta.Messages.CreateStreaming(new MessageCreateParams
        {
            Model = _options.Model,
            MaxTokens = MaximumTokens,
            // Another Claude model takes over a request the first one declines, inside the same call.
            Betas = ["server-side-fallback-2026-07-01"],
            Fallbacks = new Default(),
            // The instructions and the paper are the same for every book, so they are cached between books.
            System = new List<BetaTextBlockParam> { new() { Text = system, CacheControl = new BetaCacheControlEphemeral() } },
            OutputConfig = new BetaOutputConfig { Effort = Effort.High, Format = new BetaJsonOutputFormat { Schema = schema } },
            Messages = [new BetaUserMessageParam { Content = content }]
        }, ct).Aggregate();

        var usage = message.Usage;
        var input = usage.InputTokens + (usage.CacheCreationInputTokens ?? 0) + (usage.CacheReadInputTokens ?? 0);
        var stop = message.StopReason?.Raw();
        logger.LogInformation("AI request finished: {Stop}, {Input} tokens in, {Output} out", stop, input, usage.OutputTokens);
        if (stop == "refusal") throw new BusinessRuleException("The AI declined to evaluate this answer book. Mark it by hand.");
        if (stop is "max_tokens" or "model_context_window_exceeded") throw new BusinessRuleException("This answer book is too long for the AI to evaluate. Mark it by hand.");

        // After a hand-over to another model only what follows it counts.
        var text = new StringBuilder();
        foreach (var block in message.Content)
        {
            if (block.TryPickFallback(out _)) text.Clear();
            else if (block.TryPickText(out var part)) text.Append(part.Text);
        }
        try
        {
            return (JsonSerializer.Deserialize<T>(text.ToString(), JsonSerializerOptions.Web) ?? throw new JsonException(), input, usage.OutputTokens, message.Model.Raw());
        }
        catch (JsonException) { throw new BusinessRuleException("The AI gave an answer that could not be used. Start the evaluation again."); }
    }

    private static BetaContentBlockParam Text(string text) => new BetaTextBlockParam { Text = text };

    private static IEnumerable<BetaContentBlockParam> Page(EvaluationPage page) =>
    [
        Text($"Page {page.Number}:"),
        new BetaImageBlockParam { Source = new BetaBase64ImageSource { Data = Convert.ToBase64String(page.Jpeg), MediaType = MediaType.ImageJpeg } }
    ];

    internal sealed record ReadAnswer(string Question, List<int> Pages, string Transcript, double ReadingConfidence, double MappingConfidence, string? Note);
    internal sealed record ReadUnmatched(int Page, string Transcript, string Note);
    internal sealed record Reading(List<ReadAnswer> Answers, List<ReadUnmatched> Unmatched);
    internal sealed record MarkedCriterion(int Number, decimal Marks, string Reason);
    internal sealed record MarkedAnswer(string Question, string Reasoning, List<MarkedCriterion> Criteria, double Confidence, string Feedback, string? ReviewReason);
    internal sealed record Marking(List<MarkedAnswer> Answers);
}
