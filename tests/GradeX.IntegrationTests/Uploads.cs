using System.Text;
using System.Text.Json;

namespace GradeX.IntegrationTests;

/// <summary>Uploads the sample question paper of documentation/samples and waits for it to be read.</summary>
public static class Uploads
{
    private static readonly Lazy<byte[]> Sample = new(() => File.ReadAllBytes(Path.Combine(FindRepository(), "documentation", "samples", "sample-question-paper.pdf")));

    private static string FindRepository()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (Directory.Exists(Path.Combine(dir.FullName, "documentation", "samples"))) return dir.FullName;
        throw new DirectoryNotFoundException("documentation/samples was not found above the test folder.");
    }

    /// <summary>The sample with a comment after its end, so each copy has a different fingerprint and is not refused as a duplicate.</summary>
    public static byte[] UniqueSample() => [.. Sample.Value, .. Encoding.ASCII.GetBytes($"\n%{Guid.NewGuid():N}\n")];

    public static async Task<HttpResponseMessage> UploadAsync(ApiUser user, byte[] content, string name = "paper.pdf", int? paperId = null)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(content), "file", name } };
        if (paperId is { } id) form.Add(new StringContent(id.ToString()), "paperId");
        return await user.Http.PostAsync("/api/paper-uploads", form);
    }

    public static async Task<JsonElement> WaitUntilReadAsync(ApiUser user, int id)
    {
        for (var i = 0; i < 300; i++)
        {
            var upload = await (await user.GetAsync($"/api/paper-uploads/{id}")).JsonAsync();
            if (upload.GetProperty("status").GetString() is not ("queued" or "processing")) return upload;
            await Task.Delay(200);
        }
        throw new TimeoutException("The uploaded paper was not read in time.");
    }

    /// <summary>Uploads an original for an existing draft paper, enters its official details over what was read, and verifies it.</summary>
    public static async Task AttachOriginalAsync(ApiUser admin, int paperId)
    {
        async Task<JsonElement> Get(string url) => await (await admin.GetAsync(url)).JsonAsync();
        var paper = await Get($"/api/papers/{paperId}");
        var exam = await Get($"/api/examinations/{paper.GetProperty("examinationId").GetInt32()}");
        var version = await Get($"/api/paper-versions/{paper.GetProperty("versions")[0].GetProperty("id").GetInt32()}");
        var technology = exam.GetProperty("technologies").EnumerateArray().First(t => t.GetProperty("subjects").EnumerateArray()
            .Any(x => x.GetProperty("subjectId").GetInt32() == paper.GetProperty("subjectId").GetInt32())).GetProperty("name").GetString();

        var response = await UploadAsync(admin, UniqueSample(), paperId: paperId);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        var id = (await response.JsonAsync()).GetProperty("id").GetInt32();
        var upload = await WaitUntilReadAsync(admin, id);

        var values = new Dictionary<string, string?>
        {
            ["examinationName"] = exam.GetProperty("name").GetString(), ["session"] = exam.GetProperty("session").GetString(),
            ["examDate"] = paper.GetProperty("examDate").GetString() ?? "2027-05-10", ["startTime"] = null,
            ["programme"] = exam.GetProperty("programme").GetString() ?? "Diploma of Associate Engineer, 1st Year",
            ["board"] = exam.GetProperty("board").GetString() ?? "PBTE Lahore", ["technology"] = technology,
            ["subjectName"] = paper.GetProperty("subjectName").GetString(), ["subjectCode"] = paper.GetProperty("subjectCode").GetString(),
            ["paperType"] = paper.GetProperty("paperType").GetString(), ["duration"] = paper.GetProperty("durationMinutes").GetInt32().ToString(),
            ["totalMarks"] = version.GetProperty("totalMarks").GetDecimal().ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["centres"] = exam.GetProperty("centres").GetArrayLength() == 0 ? "All centres" : string.Join("; ", exam.GetProperty("centres").EnumerateArray().Select(c => c.GetString())),
            ["instructions"] = null
        };
        var saved = await admin.PutAsync($"/api/paper-uploads/{id}/fields", new
        {
            fields = values.Select(v => new { field = v.Key, value = v.Value, isConfirmed = v.Value is not null }), rowVersion = upload.GetProperty("rowVersion").GetString()
        });
        Assert.True(saved.IsSuccessStatusCode, await saved.Content.ReadAsStringAsync());
        var verified = await admin.PostAsync($"/api/paper-uploads/{id}/verify", new { rowVersion = (await Get($"/api/paper-uploads/{id}")).GetProperty("rowVersion").GetString() });
        Assert.True(verified.IsSuccessStatusCode, await verified.Content.ReadAsStringAsync());
    }
}
