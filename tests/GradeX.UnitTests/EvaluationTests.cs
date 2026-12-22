using System.Net;
using System.Text;
using System.Text.Json;
using GradeX.AI.Evaluation;
using GradeX.Application.Common;
using GradeX.Application.Features.Evaluation;
using GradeX.Domain.Academics;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace GradeX.UnitTests;

public class EvaluationTests
{
    // Total marks under the attempt rules of a paper.

    private static Question Q(int id, decimal marks = 2, bool compulsory = false, string? choice = null, int? attempt = null, params Question[] children)
    {
        var q = new Question { Id = id, Number = id.ToString(), Text = "?", MaximumMarks = marks, SortOrder = id, IsCompulsory = compulsory, ChoiceGroup = choice, AttemptCount = attempt, Children = children };
        foreach (var child in children) (child.Parent, child.ParentId) = (q, id);
        return q;
    }

    private static PaperVersion Paper(int? attempt, params Question[] questions) =>
        new() { Parts = [new PaperPart { Title = "Part I", AttemptCount = attempt, Questions = [.. questions, .. questions.SelectMany(q => q.Children)] }] };

    private static (decimal, int[]) Total(PaperVersion version, params (int Id, decimal Marks)[] marks)
    {
        var (total, counted) = PaperRules.Total(version, marks.ToDictionary(m => m.Id, m => m.Marks));
        return (total, [.. counted.Order()]);
    }

    [Fact]
    public void All_answers_count_when_all_are_to_be_attempted()
    {
        var (total, counted) = Total(Paper(null, Q(1), Q(2), Q(3)), (1, 2), (2, 1.5m), (3, 0));
        Assert.Equal(3.5m, total);
        Assert.Equal([1, 2, 3], counted);
    }

    [Fact]
    public void The_best_answers_count_when_more_were_answered_than_asked_for()
    {
        var (total, counted) = Total(Paper(2, Q(1), Q(2), Q(3)), (1, 0.5m), (2, 2), (3, 1));
        Assert.Equal(3, total);
        Assert.Equal([2, 3], counted);
    }

    [Fact]
    public void A_compulsory_question_counts_even_when_it_was_answered_worst()
    {
        var (total, counted) = Total(Paper(2, Q(1, compulsory: true), Q(2), Q(3)), (1, 0), (2, 2), (3, 2));
        Assert.Equal(2, total);
        Assert.Equal([1, 2], counted);
    }

    [Fact]
    public void Of_two_alternatives_the_better_one_counts_and_subquestions_follow_their_own_rule()
    {
        var paper = Paper(null, Q(1, choice: "A"), Q(2, choice: "A"), Q(3, 4, attempt: 2, children: [Q(31), Q(32), Q(33)]));
        var (total, counted) = Total(paper, (1, 1), (2, 2), (31, 2), (32, 0), (33, 1));
        Assert.Equal(5, total);
        Assert.Equal([2, 31, 33], counted);
    }

    // What the AI answers is checked against the rubric before it becomes a recommendation.

    private static readonly EvaluationQuestion Question = new("Q1", "Part I", "1", "Define a vector.", AnswerType.Short, 4, "Magnitude and direction.", [], [], null, null, null,
        [new("Names magnitude", null, 2, false), new("Names direction", null, 2, true)], null, null, [], [], null);

    private static EvaluatedAnswer Answer(decimal first, decimal second, double reading = 0.95, double mapping = 0.95, double marking = 0.95, string? review = null, params int[] pages) =>
        new("Q1", pages.Length == 0 ? [2] : pages, "A quantity with size and direction", reading, mapping, null, [new(1, first, "Says size"), new(2, second, "Says direction")], marking, "Both named.", "Good.", review);

    private static Domain.Evaluation.MarkRecommendation Build(EvaluatedAnswer? answer, int[]? poor = null, int[]? withheld = null, bool unmatched = false) =>
        RecommendationRules.Build(7, Question, answer is null ? [] : [answer], new HashSet<int> { 2, 3 }, new HashSet<int>(poor ?? []), withheld ?? [], unmatched);

    [Fact]
    public void A_clear_answer_needs_no_special_attention()
    {
        var r = Build(Answer(2, 1.5m));
        Assert.Equal((3.5m, 4m, true, false), (r.RecommendedMarks, r.MaximumMarks, r.IsAnswered, r.NeedsReview));
        Assert.Equal([2], r.Pages);
    }

    [Theory]
    [InlineData(1, 1, 1)] // All or none: part of the first criterion is none of it.
    [InlineData(5, 2, 4)] // Never more than a criterion carries.
    [InlineData(2, -1, 2)]
    public void Marks_the_rubric_does_not_allow_are_corrected_and_shown(decimal first, decimal second, decimal expected)
    {
        var r = Build(Answer(first, second));
        Assert.Equal(expected, r.RecommendedMarks);
        Assert.True(r.NeedsReview);
        Assert.Contains("the rubric does not allow", r.ReviewReason);
    }

    [Fact]
    public void Anything_uncertain_is_sent_to_the_examiner()
    {
        Assert.Contains("hard to read", Build(Answer(2, 2, reading: 0.6)).ReviewReason);
        Assert.Contains("belongs to this question", Build(Answer(2, 2, mapping: 0.5)).ReviewReason);
        Assert.Contains("not certain of the marks", Build(Answer(2, 2, marking: 0.84)).ReviewReason);
        Assert.Contains("page 2 is faint", Build(Answer(2, 2), poor: [2]).ReviewReason);
        Assert.Contains("which page", Build(Answer(2, 2, pages: 9)).ReviewReason);
        Assert.Contains("asks for marks", Build(Answer(2, 2, review: "The student asks for marks.")).ReviewReason);
    }

    [Fact]
    public void An_unanswered_question_gets_zero_and_is_flagged_only_when_the_answer_may_be_elsewhere()
    {
        var plain = Build(null);
        Assert.Equal((0m, false, false), (plain.RecommendedMarks, plain.IsAnswered, plain.NeedsReview));
        Assert.Contains("page 5", Build(null, withheld: [5]).ReviewReason);
        Assert.Contains("could not be tied", Build(null, unmatched: true).ReviewReason);
    }

    // The request Claude gets, and how its answer is read, against a local stand-in for the service.

    private static readonly EvaluationRequest Request = new("Applied Mathematics", "Attempt all questions.", "Accept Urdu.", [Question], [new(2, [0xFF, 0xD8, 1]), new(3, [0xFF, 0xD8, 2])]);

    private sealed class Service : IDisposable
    {
        private readonly HttpListener _listener = new();
        public string Address { get; }
        public List<(string Body, string? Beta, string? Key)> Requests { get; } = [];

        public Service(params (int Status, string Body, string Stop)[] replies)
        {
            using (var free = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0)) { free.Start(); Address = $"http://localhost:{((IPEndPoint)free.LocalEndpoint).Port}/"; }
            _listener.Prefixes.Add(Address);
            _listener.Start();
            _ = Task.Run(async () =>
            {
                foreach (var (status, body, stop) in replies)
                {
                    var context = await _listener.GetContextAsync();
                    using (var reader = new StreamReader(context.Request.InputStream))
                        Requests.Add((await reader.ReadToEndAsync(), context.Request.Headers["anthropic-beta"], context.Request.Headers["Authorization"] ?? context.Request.Headers["x-api-key"]));
                    context.Response.StatusCode = status;
                    context.Response.ContentType = status == 200 ? "text/event-stream" : "application/json";
                    context.Response.Headers["x-should-retry"] = "false";
                    await context.Response.OutputStream.WriteAsync(Encoding.UTF8.GetBytes(status == 200 ? Stream(body, stop) : body));
                    context.Response.Close();
                }
            });
        }

        private static string Stream(string text, string stop)
        {
            var events = new (string Name, object Data)[]
            {
                ("message_start", new { type = "message_start", message = new { id = "msg_1", type = "message", role = "assistant", model = "claude-opus-5-5", content = Array.Empty<object>(), stop_reason = (string?)null, stop_sequence = (string?)null, usage = new { input_tokens = 100, output_tokens = 1, cache_read_input_tokens = 50 } } }),
                ("content_block_start", new { type = "content_block_start", index = 0, content_block = new { type = "text", text = "" } }),
                ("content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = text[..(text.Length / 2)] } }),
                ("content_block_delta", new { type = "content_block_delta", index = 0, delta = new { type = "text_delta", text = text[(text.Length / 2)..] } }),
                ("content_block_stop", new { type = "content_block_stop", index = 0 }),
                ("message_delta", new { type = "message_delta", delta = new { stop_reason = stop, stop_sequence = (string?)null }, usage = new { output_tokens = 40 } }),
                ("message_stop", new { type = "message_stop" })
            };
            return string.Concat(events.Select(e => $"event: {e.Name}\ndata: {JsonSerializer.Serialize(e.Data)}\n\n"));
        }

        public void Dispose() => _listener.Close();
    }

    private static ClaudeAnswerEvaluator Evaluator(string? address, string? key = "test-key") =>
        new(Options.Create(new AiOptions { ApiKey = key, BaseUrl = address }), NullLogger<ClaudeAnswerEvaluator>.Instance);

    private const string Read = """{"answers":[{"question":"Q1","pages":[3],"transcript":"size and direction","readingConfidence":0.9,"mappingConfidence":0.8,"note":null},{"question":"Q9","pages":[2],"transcript":"stray","readingConfidence":0.9,"mappingConfidence":0.2,"note":null}],"unmatched":[{"page":2,"transcript":"rough work","note":"Sums"}]}""";
    private const string Marked = """{"answers":[{"question":"Q1","reasoning":"Both parts.","criteria":[{"number":1,"reason":"size","marks":2},{"number":2,"reason":"direction","marks":1.5}],"confidence":0.9,"feedback":"Well done.","reviewReason":null}]}""";

    [Fact]
    public async Task Claude_reads_first_without_the_answer_key_and_then_marks_with_it()
    {
        using var service = new Service((200, Read, "end_turn"), (200, Marked, "end_turn"));
        var result = await Evaluator(service.Address).EvaluateAsync(Request, default);

        var answer = Assert.Single(result.Answers);
        Assert.Equal(("Q1", "size and direction", 0.9, 0.8, "Well done."), (answer.Ref, answer.Transcript, answer.ReadingConfidence, answer.MarkingConfidence - 0.1, answer.Feedback));
        Assert.Equal([2, 1.5m], answer.Criteria.Select(c => c.Marks));
        Assert.Equal(["rough work", "stray"], result.Unmatched.Select(u => u.Transcript));
        Assert.Equal("Claude (claude-opus-5-5)", result.Engine);
        Assert.Equal((300, 80), (result.InputTokens, result.OutputTokens));

        Assert.Equal(2, service.Requests.Count);
        var (reading, marking) = (service.Requests[0].Body, service.Requests[1].Body);
        Assert.Contains("Define a vector.", reading);
        Assert.DoesNotContain("Magnitude and direction.", reading);
        Assert.DoesNotContain("Names magnitude", reading);
        Assert.Contains("Magnitude and direction.", marking);
        Assert.Contains("all or none", marking);
        Assert.Contains("size and direction", marking);

        using var body = JsonDocument.Parse(reading);
        var root = body.RootElement;
        Assert.Equal("claude-opus-5-5", root.GetProperty("model").GetString());
        Assert.Equal("default", root.GetProperty("fallbacks").GetString());
        Assert.Equal("high", root.GetProperty("output_config").GetProperty("effort").GetString());
        Assert.Equal("json_schema", root.GetProperty("output_config").GetProperty("format").GetProperty("type").GetString());
        Assert.Equal("ephemeral", root.GetProperty("system")[0].GetProperty("cache_control").GetProperty("type").GetString());
        Assert.Equal(2, root.GetProperty("messages")[0].GetProperty("content").EnumerateArray().Count(c => c.GetProperty("type").GetString() == "image"));
        // Only the page the answer is on is sent again for marking.
        using var second = JsonDocument.Parse(marking);
        Assert.Single(second.RootElement.GetProperty("messages")[0].GetProperty("content").EnumerateArray(), c => c.GetProperty("type").GetString() == "image");
        Assert.All(service.Requests, r => Assert.Equal(("server-side-fallback-2026-07-01", "Bearer test-key"), (r.Beta, r.Key)));
    }

    [Theory]
    [InlineData(200, "{}", "refusal", "declined")]
    [InlineData(200, "{\"answers\":[", "max_tokens", "too long")]
    [InlineData(200, "not json", "end_turn", "could not be used")]
    [InlineData(401, "{\"type\":\"error\",\"error\":{\"type\":\"authentication_error\",\"message\":\"invalid x-api-key\"}}", "", "did not accept the API key")]
    [InlineData(429, "{\"type\":\"error\",\"error\":{\"type\":\"rate_limit_error\",\"message\":\"slow down\"}}", "", "busy")]
    [InlineData(500, "{\"type\":\"error\",\"error\":{\"type\":\"api_error\",\"message\":\"oops\"}}", "", "not available")]
    [InlineData(400, "{\"type\":\"error\",\"error\":{\"type\":\"invalid_request_error\",\"message\":\"credit balance is too low\"}}", "", "refused the request")]
    public async Task Problems_with_the_service_are_explained_in_plain_words(int status, string body, string stop, string expected)
    {
        using var service = new Service((status, body, stop));
        var error = await Assert.ThrowsAsync<BusinessRuleException>(() => Evaluator(service.Address).EvaluateAsync(Request, default));
        Assert.Contains(expected, error.Message);
    }

    [Fact]
    public async Task Without_a_key_nothing_is_sent()
    {
        var evaluator = Evaluator(null, key: " ");
        Assert.False(evaluator.IsConfigured);
        Assert.Contains("not set up", (await Assert.ThrowsAsync<BusinessRuleException>(() => evaluator.EvaluateAsync(Request, default))).Message);
    }
}
