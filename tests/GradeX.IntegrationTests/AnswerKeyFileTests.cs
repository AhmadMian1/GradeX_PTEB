using System.Text.Json;
using GradeX.Domain.Academics;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

/// <summary>The official answer key uploaded as a file, read on this server, checked by a person and used in the draft key.</summary>
public partial class ScanningTests
{
    /// <summary>A PDF with real text, as a typed answer key exported from a word processor would be.</summary>
    private static byte[] TextPdf(params string[] lines)
    {
        using var stream = new MemoryStream();
        using (var document = SKDocument.CreatePdf(stream))
        {
            var canvas = document.BeginPage(595, 842);
            using var font = new SKFont(SKTypeface.FromFamilyName("Arial"), 12);
            using var ink = new SKPaint { Color = SKColors.Black, IsAntialias = true };
            for (var i = 0; i < lines.Length; i++) canvas.DrawText(lines[i], 50, 60 + i * 22, SKTextAlign.Left, font, ink);
            document.EndPage();
            document.Close();
        }
        return stream.ToArray();
    }

    private static async Task<JsonElement> WaitKeyFileReadAsync(ApiUser user, int keyId)
    {
        for (var i = 0; i < 300; i++)
        {
            var file = (await OkJsonAsync(user.GetAsync($"/api/answer-keys/{keyId}/files")))[0];
            if (file.GetProperty("status").GetString() is not ("queued" or "processing")) return file;
            await Task.Delay(200);
        }
        throw new TimeoutException("The answer key file was not read in time.");
    }

    [Fact]
    public async Task Official_answers_uploaded_as_a_file_are_read_checked_and_used_in_the_draft_key()
    {
        var setup = await SeedAsync("49", approvedMarking: false);
        var versionId = await Api.QueryAsync(async db =>
        {
            var version = await db.PaperVersions.SingleAsync(v => v.PaperId == setup.PaperId);
            var part = new PaperPart { PaperVersionId = version.Id, SortOrder = 1, Title = "Part I", MaximumMarks = 10 };
            var one = new Question { Part = part, SortOrder = 1, Number = "1", Text = "Choose the correct answer.", AnswerType = AnswerType.Short, MaximumMarks = 2 };
            one.Children.Add(new Question { Part = part, Parent = one, SortOrder = 1, Number = "i", Text = "The unit of power is", AnswerType = AnswerType.Short, MaximumMarks = 1 });
            one.Children.Add(new Question { Part = part, Parent = one, SortOrder = 2, Number = "ii", Text = "The unit of charge is", AnswerType = AnswerType.Short, MaximumMarks = 1 });
            part.Questions.Add(one);
            part.Questions.Add(new Question { Part = part, SortOrder = 2, Number = "2", Text = "Name the current that changes direction.", AnswerType = AnswerType.Short, MaximumMarks = 3 });
            part.Questions.Add(new Question { Part = part, SortOrder = 3, Number = "3", Text = "Find the power drawn at 230 V and 2 A.", AnswerType = AnswerType.Numerical, MaximumMarks = 5 });
            db.PaperParts.Add(part);
            await db.SaveChangesAsync();
            return version.Id;
        });
        // A Super Admin uploads here, to show that uploading alone makes them a maker who cannot approve.
        var uploader = await Api.CreateApproverAsync("key.uploader");
        var writer = await Api.CreateStaffAsync("key.writer");
        var checker = await Api.CreateApproverAsync("key.checker");
        var keyId = (await OkJsonAsync(writer.PostAsync($"/api/paper-versions/{versionId}/answer-keys", new { }))).GetProperty("id").GetInt32();

        // The file is stored and read on this server; every question number of the paper is followed.
        var pdf = TextPdf("OFFICIAL ANSWER KEY - SAMPLE FOR TESTING", "Q1. (i) b (ii) c", "Q2 AC", "Q3 P = V x I = 230 x 2", "P = 460 W");
        using (var form = new MultipartFormDataContent { { new ByteArrayContent(pdf), "file", "answer-key.pdf" } })
            await OkJsonAsync(uploader.Http.PostAsync($"/api/answer-keys/{keyId}/files", form));
        using (var again = new MultipartFormDataContent { { new ByteArrayContent(pdf), "file", "answer-key.pdf" } })
            await RefusedAsync(uploader.Http.PostAsync($"/api/answer-keys/{keyId}/files", again), Conflict, "already uploaded");
        var file = await WaitKeyFileReadAsync(uploader, keyId);
        Assert.True("needsReview" == file.GetProperty("status").GetString(), file.GetRawText());
        Assert.Equal(4, file.GetProperty("found").GetInt32());
        var fileId = file.GetProperty("id").GetInt32();
        Assert.Equal("image/png", (await uploader.GetAsync($"/api/answer-key-files/{fileId}/pages/1")).Content.Headers.ContentType?.MediaType);

        var detail = await OkJsonAsync(writer.GetAsync($"/api/answer-key-files/{fileId}"));
        var rows = detail.GetProperty("suggestions").EnumerateArray().ToDictionary(s => s.GetProperty("number").GetString()!);
        Assert.Equal("(b)", rows["1(i)"].GetProperty("text").GetString());
        Assert.Equal("(c)", rows["1(ii)"].GetProperty("text").GetString());
        Assert.Equal(460m, rows["3"].GetProperty("numericalAnswer").GetDecimal());
        Assert.Equal("W", rows["3"].GetProperty("unit").GetString());
        Assert.True(rows["2"].GetProperty("needsReview").GetBoolean(), "A two-letter answer needs a person to look at it.");
        Assert.Empty(detail.GetProperty("missing").EnumerateArray());

        // An unsure answer is used only once someone has compared it with the file.
        object Use(JsonElement row, bool isChecked) => new
        {
            suggestionId = row.GetProperty("id").GetInt32(), text = row.GetProperty("text").GetString(),
            numericalAnswer = row.GetProperty("numericalAnswer").ValueKind == JsonValueKind.Null ? (decimal?)null : row.GetProperty("numericalAnswer").GetDecimal(),
            unit = row.GetProperty("unit").GetString(), @checked = isChecked
        };
        await RefusedAsync(writer.PostAsync($"/api/answer-key-files/{fileId}/use", new { answers = rows.Values.Select(r => Use(r, false)) }), UnprocessableEntity, "low confidence");
        Assert.Equal(4, (await OkJsonAsync(writer.PostAsync($"/api/answer-key-files/{fileId}/use", new { answers = rows.Values.Select(r => Use(r, true)) }))).GetProperty("used").GetInt32());

        var key = await OkJsonAsync(writer.GetAsync($"/api/answer-keys/{keyId}"));
        Assert.All(key.GetProperty("rows").EnumerateArray(), r => Assert.Equal(JsonValueKind.Null, r.GetProperty("issue").ValueKind));
        Assert.Contains(key.GetProperty("rows").EnumerateArray(), r => r.GetProperty("answer").GetProperty("modelAnswer").GetString() == "AC");

        // Uploading the official answers is work on the key: the uploader cannot approve it; someone else can.
        await OkJsonAsync(writer.PostAsync($"/api/answer-keys/{keyId}/submit", new { rowVersion = key.GetProperty("rowVersion").GetString() }));
        key = await OkJsonAsync(writer.GetAsync($"/api/answer-keys/{keyId}"));
        await RefusedAsync(uploader.PostAsync($"/api/answer-keys/{keyId}/approve", new { rowVersion = key.GetProperty("rowVersion").GetString() }), UnprocessableEntity, "another person");
        await OkJsonAsync(checker.PostAsync($"/api/answer-keys/{keyId}/approve", new { rowVersion = key.GetProperty("rowVersion").GetString() }));

        // An approved key takes no more answers from the file.
        await RefusedAsync(writer.PostAsync($"/api/answer-key-files/{fileId}/use", new { answers = rows.Values.Take(1).Select(r => Use(r, true)) }), UnprocessableEntity, "");
    }
}
