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
/// Has Claude read and mark an answer book in two steps. First it reads the pages and ties each answer to its question
/// without being shown the answer key, so the key cannot colour what it reads. Then it marks what was read against the key
/// and rubric. The request holds no name, roll number or barcode; see <see cref="EvaluationRequest"/>.
/// </summary>
public sealed class ClaudeAnswerEvaluator(IOptions<AiOptions> options, ILogger<ClaudeAnswerEvaluator> logger) : IAnswerEvaluator
{
    private const int MaximumTokens = 64_000;
    /// <summary>The service takes 32 MB a request; images grow by a third when encoded.</summary>
    private const long MaximumImageBytes = 22L * 1024 * 1024;

    private readonly AiOptions _options = options.Value;

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.ApiKey);
    public bool IsAutomatic => _options.AutoEvaluate;

    public async Task<EvaluationResult> EvaluateAsync(EvaluationRequest request, CancellationToken ct)
    {
        if (!IsConfigured) throw new BusinessRuleException("AI evaluation is not set up yet: the server has no API key for it.");
        if (request.Pages.Sum(p => (long)p.Jpeg.Length) > MaximumImageBytes)
            throw new BusinessRuleException("This answer book has too many pages for the AI to read at once. Mark it by hand.");
        using var client = new AnthropicClient
        {
            ApiKey = _options.ApiKey, MaxRetries = 4, Timeout = TimeSpan.FromMinutes(20),
            BaseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl) ? "https://api.anthropic.com" : _options.BaseUrl
        };
        try
        {
            var (reading, readInput, readOutput, model) = await AskAsync<Reading>(client, EvaluationPrompts.Reading(request), EvaluationPrompts.ReadingSchema,
                [.. request.Pages.SelectMany(Page), Text("Read these pages and return every answer.")], ct);
            var refs = request.Questions.Select(q => q.Ref).ToHashSet();
            var written = reading.Answers.Where(a => refs.Contains(a.Question) && !string.IsNullOrWhiteSpace(a.Transcript)).ToList();
            // An answer tied to a question that does not exist is still writing a person must look at.
            var unmatched = reading.Unmatched.Select(u => new UnmatchedWriting(u.Page, u.Transcript, u.Note))
                .Concat(reading.Answers.Where(a => !refs.Contains(a.Question)).Select(a => new UnmatchedWriting(a.Pages.FirstOrDefault(), a.Transcript, "Not tied to a question of this paper."))).ToList();
            var engine = $"Claude ({model})";
            if (written.Count == 0) return new EvaluationResult(engine, [], unmatched, readInput, readOutput);

            var pages = written.SelectMany(a => a.Pages).ToHashSet();
            var (marking, markInput, markOutput, _) = await AskAsync<Marking>(client, EvaluationPrompts.Marking(request), EvaluationPrompts.MarkingSchema,
                [.. request.Pages.Where(p => pages.Contains(p.Number)).SelectMany(Page), Text(EvaluationPrompts.Answers(written))], ct);

            var marks = marking.Answers.GroupBy(a => a.Question).ToDictionary(g => g.Key, g => g.First());
            return new EvaluationResult(engine, [.. written.Select(a =>
            {
                var mark = marks.GetValueOrDefault(a.Question);
                return new EvaluatedAnswer(a.Question, a.Pages, a.Transcript, a.ReadingConfidence, a.MappingConfidence, a.Note,
                    [.. (mark?.Criteria ?? []).Select(c => new CriterionMark(c.Number, c.Marks, c.Reason))], mark?.Confidence ?? 0, mark?.Reasoning ?? "", mark?.Feedback ?? "",
                    mark is null ? "The AI read this answer but did not mark it." : mark.ReviewReason);
            })], unmatched, readInput + markInput, readOutput + markOutput);
        }
        catch (AnthropicApiException ex)
        {
            logger.LogError("The AI service answered {Status}: {Message}", ex.StatusCode, ex.Message);
            throw new BusinessRuleException(ex switch
            {
                AnthropicUnauthorizedException or AnthropicForbiddenException => "The AI service did not accept the API key. Ask the system administrator to check it.",
                AnthropicRateLimitException => "The AI service is busy: the limit of the account was reached. Start the evaluation again later.",
                Anthropic5xxException => "The AI service is not available at the moment. Start the evaluation again later.",
                _ => "The AI service refused the request. Ask the system administrator to check the account and the server log."
            });
        }
        catch (AnthropicIOException ex)
        {
            logger.LogError("The AI service could not be reached: {Message}", ex.Message);
            throw new BusinessRuleException("The AI service could not be reached. Check the internet connection of the server, then start the evaluation again.");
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
