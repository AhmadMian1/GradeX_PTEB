using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using static System.Net.HttpStatusCode;

namespace GradeX.IntegrationTests;

[Collection("api")]
public class AcademicTests(ApiFixture api) : ApiTest(api)
{
    private static int _next;
    private ApiUser Admin => Api.Admin;

    /// <summary>One examination with its own technology, subjects and candidates, so tests do not affect each other.</summary>
    private sealed record Setup(string Tag, int ExamId, int TechnologyId, int[] SubjectIds);

    private async Task<int> CreateAsync(string url, object body)
    {
        var response = await Admin.PostAsync(url, body);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync()}");
        return (await response.JsonAsync()).GetProperty("id").GetInt32();
    }
    private async Task<JsonElement> GetAsync(string url)
    {
        var response = await Admin.GetAsync(url);
        Assert.True(response.IsSuccessStatusCode, $"{url}: {await response.Content.ReadAsStringAsync()}");
        return await response.JsonAsync();
    }
    private static async Task OkAsync(Task<HttpResponseMessage> request)
    {
        var response = await request;
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
    }
    private static async Task RejectedAsync(Task<HttpResponseMessage> request, string because, System.Net.HttpStatusCode status = UnprocessableEntity)
    {
        var response = await request;
        var body = await response.Content.ReadAsStringAsync();
        Assert.True(status == response.StatusCode, body);
        Assert.Contains(because, body);
    }

    private async Task<Setup> NewExamAsync(int subjects = 1, bool open = true)
    {
        var tag = $"T{Interlocked.Increment(ref _next)}";
        var session = await CreateAsync("/api/sessions", new { name = $"Session {tag}", startDate = "2026-09-01", endDate = "2027-08-31" });
        var technology = await CreateAsync("/api/technologies", new { code = tag, name = $"Technology {tag}" });
        var subjectIds = new int[subjects];
        for (var i = 0; i < subjects; i++)
            subjectIds[i] = await CreateAsync("/api/subjects", new { code = $"{tag}-{i + 1}", name = $"Subject {tag} {i + 1}", maximumMarks = 100, passingMarks = 40, technologyIds = new[] { technology } });
        var exam = await CreateAsync("/api/examinations", new { code = $"EX-{tag}", name = $"Exam {tag}", academicSessionId = session, startDate = "2027-05-01", endDate = "2027-05-31" });
        await OkAsync(Admin.PutAsync($"/api/examinations/{exam}/technologies/{technology}", new { subjectIds }));
        if (open)
        {
            await OkAsync(Admin.PutAsync($"/api/examinations/{exam}/status", new { status = "scheduled" }));
            await OkAsync(Admin.PutAsync($"/api/examinations/{exam}/registration", new { isOpen = true }));
        }
        return new Setup(tag, exam, technology, subjectIds);
    }

    private async Task<JsonElement> ImportAsync(int examId, string csv)
    {
        using var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "list.csv" } };
        var response = await Admin.Http.PostAsync($"/api/examinations/{examId}/official-roll-numbers", form);
        Assert.True(response.IsSuccessStatusCode, await response.Content.ReadAsStringAsync());
        return await response.JsonAsync();
    }
    private static string List(Setup s, params string[] rolls) => "RollNumber,RegistrationNumber,CandidateName,FatherName,TechnologyCode\n"
        + string.Join("\n", rolls.Select(r => $"{r},REG-{s.Tag}-{r},Candidate {r},Father {r},{s.Tag}"));

    private object NewPaper(Setup s, int subject = 0, string type = "A", string? date = null, string? time = null, int marks = 10) => new
    {
        examinationId = s.ExamId, subjectId = s.SubjectIds[subject], title = $"Paper {s.Tag} {subject + 1} {type}", paperType = type, totalMarks = marks,
        examDate = date, startTime = time, durationMinutes = 180
    };

    /// <summary>Creates and approves a 10-mark paper: any two out of three 3-mark questions, then one numerical question worth 4.</summary>
    private async Task<(int Paper, int Version)> ApprovedPaperAsync(Setup s, int subject = 0, string type = "A", string? date = null)
    {
        var paper = await CreateAsync("/api/papers", NewPaper(s, subject, type, date, date is null ? null : "09:00:00"));
        var version = (await GetAsync($"/api/papers/{paper}")).GetProperty("versions")[0].GetProperty("id").GetInt32();
        var first = await CreateAsync($"/api/paper-versions/{version}/parts", new { title = "Part I: Short Questions", maximumMarks = 6, attemptCount = 2 });
        await CreateAsync($"/api/paper-parts/{first}/questions", new { number = "1", text = "Define stress.", answerType = "short", maximumMarks = 3, count = 3 });
        var second = await CreateAsync($"/api/paper-versions/{version}/parts", new { title = "Part II: Long Questions", maximumMarks = 4 });
        await CreateAsync($"/api/paper-parts/{second}/questions", new { number = "4", text = "Find the load.", answerType = "numerical", maximumMarks = 4 });
        await ApproveAsync($"/api/paper-versions/{version}");
        return (paper, version);
    }
    private async Task<object> VersionOf(string url) => new { rowVersion = (await GetAsync(url)).GetProperty("rowVersion").GetString() };

    /// <summary>The admin makes everything in these tests, so a second person has to approve it.</summary>
    private async Task ApproveAsync(string url)
    {
        if (url.StartsWith("/api/paper-versions/")) await PrepareForSubmitAsync(int.Parse(url.Split('/')[3]));
        await OkAsync(Admin.PostAsync($"{url}/submit", await VersionOf(url)));
        await OkAsync((await CheckerAsync()).PostAsync($"{url}/approve", await VersionOf(url)));
    }

    /// <summary>A paper is submitted only with a verified original and a confirmed structure.</summary>
    private async Task PrepareForSubmitAsync(int version)
    {
        var url = $"/api/paper-versions/{version}";
        var v = await GetAsync(url);
        if (v.GetProperty("sourceUploadId").ValueKind == JsonValueKind.Null) await Uploads.AttachOriginalAsync(Admin, v.GetProperty("paperId").GetInt32());
        if ((await GetAsync(url)).GetProperty("structureConfirmedAt").ValueKind == JsonValueKind.Null) await OkAsync(Admin.PostAsync($"{url}/confirm-structure", await VersionOf(url)));
    }

    private static ApiUser? _checker;
    private bool _checkerSignedIn;
    private async Task<ApiUser> CheckerAsync()
    {
        if (_checker is null) _checker = await Api.CreateReadyUserAsync("acad.checker", ExamAdmin);
        else if (!_checkerSignedIn) await _checker.SignInAsync();
        _checkerSignedIn = true;
        return _checker;
    }

    private async Task<int> ApprovedKeyAsync(int version)
    {
        var key = await CreateAsync($"/api/paper-versions/{version}/answer-keys", new { });
        foreach (var row in (await GetAsync($"/api/answer-keys/{key}")).GetProperty("rows").EnumerateArray())
            await OkAsync(Admin.PutAsync($"/api/answer-keys/{key}/questions/{row.GetProperty("question").GetProperty("id")}",
                new { modelAnswer = "Force per unit area.", acceptedAlternatives = new[] { "F/A", " " }, keyPoints = new[] { "force", "area" }, numericalAnswer = 12.5, unit = "kN" }));
        await ApproveAsync($"/api/answer-keys/{key}");
        return key;
    }

    [Fact]
    public async Task Academic_endpoints_enforce_permissions()
    {
        var s = await NewExamAsync();
        var examAdmin = await Api.CreateReadyUserAsync("acad.admin", ExamAdmin);
        var head = await Api.CreateReadyUserAsync("acad.head", 5);
        var examiner = await Api.CreateReadyUserAsync("acad.examiner", Examiner);
        foreach (var url in new[] { "/api/examinations", $"/api/examinations/{s.ExamId}", "/api/candidates", "/api/registrations", "/api/sessions", "/api/subjects", "/api/papers", "/api/assignments" })
        {
            Assert.Equal(Unauthorized, (await Api.NewBrowser().GetAsync(url)).StatusCode);
            Assert.Equal(Forbidden, (await examiner.GetAsync(url)).StatusCode);
            Assert.Equal(OK, (await examAdmin.GetAsync(url)).StatusCode);
        }
        Assert.Equal(OK, (await examiner.GetAsync("/api/assignments/mine")).StatusCode);

        var (_, version) = await ApprovedPaperAsync(s);
        Assert.Equal(OK, (await head.PostAsync($"/api/paper-versions/{version}/answer-keys")).StatusCode);
        var key = (await GetAsync($"/api/paper-versions/{version}/answer-keys"))[0].GetProperty("id").GetInt32();
        Assert.Equal(Forbidden, (await head.PostAsync($"/api/answer-keys/{key}/approve", new { rowVersion = "AAAAAAAAAAA=" })).StatusCode);
        Assert.Equal(Forbidden, (await head.PostAsync("/api/papers", NewPaper(s, type: "B"))).StatusCode);
        Assert.Equal(Forbidden, (await head.GetAsync("/api/candidates")).StatusCode);
    }

    [Fact]
    public async Task Setup_records_are_validated()
    {
        var s = await NewExamAsync();
        await RejectedAsync(Admin.PostAsync("/api/subjects", new { code = $"{s.Tag}-1", name = "Same", maximumMarks = 50, passingMarks = 20, technologyIds = new[] { s.TechnologyId } }), "already exists", Conflict);
        await RejectedAsync(Admin.PostAsync("/api/subjects", new { code = "PASS", name = "P", maximumMarks = 50, passingMarks = 60, technologyIds = new[] { s.TechnologyId } }), "cannot exceed", BadRequest);
        await RejectedAsync(Admin.PostAsync("/api/sessions", new { name = "Backwards", startDate = "2027-01-01", endDate = "2026-01-01" }), "after the start", BadRequest);
        await RejectedAsync(Admin.PostAsync("/api/examinations", new { code = $"ex-{s.Tag}", name = "Same code", academicSessionId = 1, startDate = "2027-05-01", endDate = "2027-05-02" }), "already exists", Conflict);

        var subject = (await GetAsync($"/api/subjects?search={s.Tag}-1")).GetProperty("items")[0];
        object Edit(int marks) => new { code = $"{s.Tag}-1", name = "Renamed", maximumMarks = marks, passingMarks = 30, technologyIds = new[] { s.TechnologyId }, rowVersion = subject.GetProperty("rowVersion").GetString() };
        await OkAsync(Admin.PutAsync($"/api/subjects/{s.SubjectIds[0]}", Edit(75)));
        await RejectedAsync(Admin.PutAsync($"/api/subjects/{s.SubjectIds[0]}", Edit(80)), "changed by someone else", Conflict);
        // The examination keeps the marks it was set up with.
        var examined = (await GetAsync($"/api/examinations/{s.ExamId}")).GetProperty("technologies")[0].GetProperty("subjects")[0];
        Assert.Equal(100, examined.GetProperty("maximumMarks").GetDecimal());
    }

    [Fact]
    public async Task Examination_life_cycle_is_enforced()
    {
        var s = await NewExamAsync(open: false);
        var url = $"/api/examinations/{s.ExamId}";
        await RejectedAsync(Admin.PutAsync($"{url}/registration", new { isOpen = true }), "only while the examination is scheduled");
        await RejectedAsync(Admin.PutAsync($"{url}/status", new { status = "inProgress" }), "cannot go from draft");
        await OkAsync(Admin.PutAsync($"{url}/status", new { status = "scheduled" }));
        await OkAsync(Admin.PutAsync($"{url}/registration", new { isOpen = true }));
        await RejectedAsync(Admin.PutAsync($"{url}/status", new { status = "inProgress" }), "Examination information is complete");
        var (paper, _) = await ApprovedPaperAsync(s);
        await RejectedAsync(Admin.PutAsync($"{url}/status", new { status = "inProgress" }), "cannot be activated");

        var rowVersion = (await GetAsync($"{url}/schedule"))[0].GetProperty("rowVersion").GetString();
        await RejectedAsync(Admin.PutAsync($"/api/papers/{paper}/schedule", new { examDate = "2027-06-15", startTime = "09:00:00", durationMinutes = 180, rowVersion }), "must be between");
        await RejectedAsync(Admin.PutAsync($"/api/papers/{paper}/schedule", new { examDate = "2027-05-03", startTime = "09:00:00", durationMinutes = 120, rowVersion }), "Start a new version");
        await OkAsync(Admin.PutAsync($"/api/papers/{paper}/schedule", new { examDate = "2027-05-03", startTime = "09:00:00", durationMinutes = 180, rowVersion }));

        var readiness = await GetAsync($"{url}/readiness");
        bool Met(string key) => readiness.GetProperty("checks").EnumerateArray().Single(c => c.GetProperty("key").GetString() == key).GetProperty("isMet").GetBoolean();
        Assert.True(Met("upload") && Met("approved") && Met("structure"));
        Assert.False(Met("registrations") || Met("answerKeys") || Met("rubrics") || Met("examiners"));
        Assert.False(readiness.GetProperty("canActivate").GetBoolean());
    }

    [Fact]
    public async Task Papers_of_one_technology_cannot_overlap()
    {
        var s = await NewExamAsync(2);
        await CreateAsync("/api/papers", NewPaper(s, 0, date: "2027-05-04", time: "09:00:00"));
        await RejectedAsync(Admin.PostAsync("/api/papers", NewPaper(s, 1, date: "2027-05-04", time: "11:00:00")), "overlaps");
        await RejectedAsync(Admin.PostAsync("/api/papers", NewPaper(s, 0, date: "2027-05-05", time: "09:00:00")), "already has a paper A", Conflict);
        await RejectedAsync(Admin.PostAsync("/api/papers", NewPaper(s, 1, time: "10:00:00")), "date as well as the start time", BadRequest);
        await RejectedAsync(Admin.PostAsync("/api/papers", NewPaper(s, 1, date: "2027-05-04", time: "09:00:00")), "overlaps");
        await CreateAsync("/api/papers", NewPaper(s, 1, date: "2027-05-04", time: "14:00:00"));
        Assert.Equal(2, (await GetAsync($"/api/examinations/{s.ExamId}/schedule")).GetArrayLength());
    }

    [Fact]
    public async Task Official_list_import_can_keep_valid_rows_and_checks_centres_and_subjects()
    {
        var s = await NewExamAsync(2);
        var url = $"/api/examinations/{s.ExamId}";
        var exam = await GetAsync(url);
        await OkAsync(Admin.PutAsync(url, new
        {
            code = $"EX-{s.Tag}", name = $"Exam {s.Tag}", academicSessionId = exam.GetProperty("academicSessionId").GetInt32(), startDate = "2027-05-01", endDate = "2027-05-31",
            programme = "DAE, 1st Year", board = "PBTE Lahore", centres = new[] { "Lahore", "Multan" }, rowVersion = exam.GetProperty("rowVersion").GetString()
        }));
        var csv = "RollNumber,RegistrationNumber,CandidateName,TechnologyCode,Centre,SubjectCodes\n"
            + $"800,REG-{s.Tag}-800,Candidate 800,{s.Tag},Lahore,{s.Tag}-1\n801,REG-{s.Tag}-801,Candidate 801,{s.Tag},Karachi,\n802,REG-{s.Tag}-802,Candidate 802,{s.Tag},Multan,NOPE-1";
        var all = await ImportAsync(s.ExamId, csv);
        Assert.False(all.GetProperty("saved").GetBoolean());
        Assert.Equal(2, all.GetProperty("failed").GetInt32());
        Assert.Equal(["added", "failed", "failed"], all.GetProperty("rows").EnumerateArray().Select(r => r.GetProperty("status").GetString()!));

        using var form = new MultipartFormDataContent { { new ByteArrayContent(Encoding.UTF8.GetBytes(csv)), "file", "list.csv" }, { new StringContent("true"), "validOnly" } };
        var valid = await (await Admin.Http.PostAsync($"{url}/official-roll-numbers", form)).JsonAsync();
        Assert.True(valid.GetProperty("saved").GetBoolean());
        Assert.Equal(1, (await GetAsync($"{url}/official-roll-numbers")).GetProperty("totalCount").GetInt32());

        // The candidate is entered for one of the two subjects only.
        var lookup = await GetAsync($"{url}/roll-numbers/800");
        Assert.True(lookup.GetProperty("canRegister").GetBoolean());
        Assert.Equal([true, false], lookup.GetProperty("subjects").EnumerateArray().Select(x => x.GetProperty("isEntered").GetBoolean()));
        var other = lookup.GetProperty("subjects")[1].GetProperty("examinationSubjectId").GetInt32();
        await RejectedAsync(Admin.PostAsync($"{url}/roll-numbers/800/register", new { examinationSubjectIds = new[] { other } }), "enters this candidate for");
        await OkAsync(Admin.PostAsync($"{url}/roll-numbers/800/register", new { }));
        Assert.Equal(1, (await GetAsync($"/api/registrations/lookup?examinationId={s.ExamId}&rollNumber=800")).GetProperty("subjects").GetArrayLength());
        Assert.Contains("Already registered", (await GetAsync($"{url}/roll-numbers/800")).GetProperty("problems")[0].GetString());
        Assert.Equal(NotFound, (await Admin.GetAsync($"{url}/roll-numbers/999")).StatusCode);
    }

    [Fact]
    public async Task Official_list_import_is_all_or_nothing()
    {
        var s = await NewExamAsync();
        var bad = await ImportAsync(s.ExamId, List(s, "100", "100", "101") + "\n102,REG-X,Name,,NOPE");
        Assert.Equal(2, bad.GetProperty("errors").GetArrayLength());
        Assert.Contains("Line 3", bad.GetProperty("errors")[0].GetString());
        Assert.Equal(0, (await GetAsync($"/api/examinations/{s.ExamId}/official-roll-numbers")).GetProperty("totalCount").GetInt32());

        Assert.Equal(2, (await ImportAsync(s.ExamId, List(s, "100", "101"))).GetProperty("added").GetInt32());
        var again = await ImportAsync(s.ExamId, List(s, "100", "101").Replace("Father 101", "Another"));
        Assert.Equal((0, 1, 1), (again.GetProperty("added").GetInt32(), again.GetProperty("updated").GetInt32(), again.GetProperty("unchanged").GetInt32()));
    }

    [Fact]
    public async Task Roll_numbers_are_checked_against_the_official_list()
    {
        var s = await NewExamAsync(2);
        await ImportAsync(s.ExamId, List(s, "500", "501"));
        var candidate = await CreateAsync("/api/candidates", new { registrationNumber = $"REG-{s.Tag}-500", fullName = "Candidate 500", technologyId = s.TechnologyId });
        Task<HttpResponseMessage> Register(string roll) => Admin.PostAsync("/api/registrations", new { examinationId = s.ExamId, candidateId = candidate, rollNumber = roll });

        await RejectedAsync(Register("999"), "not on the official list");
        await RejectedAsync(Register("501"), "officially belongs");
        await OkAsync(Register("500"));
        await RejectedAsync(Register("500"), "already registered", Conflict);

        var found = await GetAsync($"/api/registrations/lookup?examinationId={s.ExamId}&rollNumber=500");
        Assert.Equal(2, found.GetProperty("subjects").GetArrayLength());
        Assert.Equal(NotFound, (await Admin.GetAsync($"/api/registrations/lookup?examinationId={s.ExamId}&rollNumber=501")).StatusCode);

        var id = found.GetProperty("id").GetInt32();
        var one = found.GetProperty("subjects")[0].GetProperty("examinationSubjectId").GetInt32();
        await OkAsync(Admin.PutAsync($"/api/registrations/{id}/subjects", new { examinationSubjectIds = new[] { one }, rowVersion = found.GetProperty("rowVersion").GetString() }));
        await RejectedAsync(Admin.PutAsync($"/api/candidates/{candidate}", new
        {
            registrationNumber = "OTHER", fullName = "Candidate 500", technologyId = s.TechnologyId,
            rowVersion = (await GetAsync($"/api/candidates/{candidate}")).GetProperty("rowVersion").GetString()
        }), "cannot change");

        await OkAsync(Admin.PostAsync($"/api/registrations/{id}/cancel"));
        await OkAsync(Register("500"));
        await OkAsync(Admin.PutAsync($"/api/examinations/{s.ExamId}/registration", new { isOpen = false }));
        await RejectedAsync(Admin.PostAsync($"/api/registrations/{id}/cancel"), "closed");
    }

    [Fact]
    public async Task Bulk_registration_creates_candidates_and_reports_mismatches()
    {
        var s = await NewExamAsync();
        await ImportAsync(s.ExamId, List(s, "700", "701", "702"));
        await CreateAsync("/api/candidates", new { registrationNumber = $"REG-{s.Tag}-701", fullName = "Somebody Else", technologyId = s.TechnologyId });
        var result = await (await Admin.PostAsync($"/api/examinations/{s.ExamId}/register-official")).JsonAsync();
        Assert.Equal(2, result.GetProperty("registered").GetInt32());
        Assert.Contains("701", Assert.Single(result.GetProperty("skipped").EnumerateArray()).GetString());
        Assert.Equal(0, (await (await Admin.PostAsync($"/api/examinations/{s.ExamId}/register-official")).JsonAsync()).GetProperty("registered").GetInt32());
    }

    [Fact]
    public async Task Paper_is_approved_only_when_marks_add_up_and_is_then_locked()
    {
        var s = await NewExamAsync();
        var paper = await CreateAsync("/api/papers", NewPaper(s));
        var version = (await GetAsync($"/api/papers/{paper}")).GetProperty("versions")[0].GetProperty("id").GetInt32();
        var url = $"/api/paper-versions/{version}";
        var part = await CreateAsync($"{url}/parts", new { title = "Part I", maximumMarks = 10, attemptCount = 5 });
        await CreateAsync($"/api/paper-parts/{part}/questions", new { number = "1", text = "Q", answerType = "short", maximumMarks = 2, count = 4 });
        await RejectedAsync(Admin.PostAsync($"{url}/submit", await VersionOf(url)), "only 4 questions");

        var stale = (await GetAsync(url)).GetProperty("rowVersion").GetString();
        var fifth = await CreateAsync($"/api/paper-parts/{part}/questions", new { number = "5", text = "Q", answerType = "long", maximumMarks = 2, count = 3 });
        await RejectedAsync(Admin.PostAsync($"{url}/submit", new { rowVersion = stale }), "changed by someone else", Conflict);
        var parent = await CreateAsync($"/api/paper-parts/{part}/questions", new { parentId = fifth, number = "a", text = "Sub", answerType = "short", maximumMarks = 1, count = 2 });
        var structure = await GetAsync(url);
        Assert.Empty(structure.GetProperty("issues").EnumerateArray());
        Assert.Equal("Attempt any 5 out of 7", structure.GetProperty("parts")[0].GetProperty("attemptRule").GetString());
        Assert.Equal("5(a)", structure.GetProperty("parts")[0].GetProperty("questions")[4].GetProperty("children")[0].GetProperty("fullNumber").GetString());
        await ApproveAsync(url);

        await RejectedAsync(Admin.PostAsync($"{url}/parts", new { title = "Late", maximumMarks = 1 }), "locked");
        Assert.Equal(UnprocessableEntity, (await Admin.Http.DeleteAsync($"/api/questions/{parent}")).StatusCode);
    }

    [Fact]
    public async Task Evaluation_package_needs_access_to_both_rubrics_and_answer_keys()
    {
        async Task<System.Net.HttpStatusCode> StatusFor(string name, params string[] permissions)
        {
            var role = (await (await Admin.PostAsync("/api/roles", new { name, description = name })).JsonAsync()).GetProperty("id").GetInt32();
            await OkAsync(Admin.PutAsync($"/api/roles/{role}/permissions", new { permissions }));
            var user = await Api.CreateReadyUserAsync($"pkg.{name.ToLowerInvariant()}", role);
            return (await user.GetAsync("/api/papers/999999/evaluation-package")).StatusCode;
        }
        Assert.Equal(Forbidden, await StatusFor("PkgRubric", "Rubrics.View"));
        Assert.Equal(Forbidden, await StatusFor("PkgKey", "AnswerKeys.View"));
        Assert.Equal(System.Net.HttpStatusCode.NotFound, await StatusFor("PkgBoth", "Rubrics.View", "AnswerKeys.View"));
    }

    [Fact]
    public async Task Evaluation_needs_an_approved_key_and_rubric_and_new_versions_start_from_them()
    {
        var s = await NewExamAsync();
        var (paper, version) = await ApprovedPaperAsync(s);
        var package = $"/api/papers/{paper}/evaluation-package";
        Assert.NotEqual(JsonValueKind.Null, (await GetAsync($"/api/paper-versions/{version}")).GetProperty("sourceUploadId").ValueKind);
        await RejectedAsync(Admin.GetAsync(package), "no approved answer key");
        var key = await ApprovedKeyAsync(version);
        await RejectedAsync(Admin.GetAsync(package), "no approved marking rubric");

        var rubric = await CreateAsync($"/api/paper-versions/{version}/rubrics", new { });
        var rows = (await GetAsync($"/api/rubrics/{rubric}")).GetProperty("rows").EnumerateArray().ToList();
        Assert.Equal(4, rows.Count);
        async Task SaveRule(JsonElement row, decimal marks, string? rowVersion = null) =>
            await OkAsync(Admin.PutAsync($"/api/rubrics/{rubric}/questions/{row.GetProperty("question").GetProperty("id")}", new
            {
                points = new[] { new { description = "Method", marks = 1m }, new { description = "Result", marks = marks - 1 } }, partialMarkingRules = "Half for the method.",
                alternativeMethods = new[] { "Graphical" }, commonMistakes = new[] { "Wrong unit" }, numericalTolerance = 2, toleranceType = "percent", rowVersion
            }));
        foreach (var row in rows.Take(3)) await SaveRule(row, 3);
        await RejectedAsync(Admin.PostAsync($"/api/rubrics/{rubric}/submit", await VersionOf($"/api/rubrics/{rubric}")), "Question 4 has no marking points");
        await RejectedAsync(Admin.PutAsync($"/api/rubrics/{rubric}/questions/{rows[3].GetProperty("question").GetProperty("id")}",
            new { points = new[] { new { description = "Too much", marks = 9 } } }), "but the question carries 4");
        await SaveRule(rows[3], 4);
        await SaveRule(rows[3], 4, (await GetAsync($"/api/rubrics/{rubric}")).GetProperty("rows")[3].GetProperty("rule").GetProperty("rowVersion").GetString());
        await ApproveAsync($"/api/rubrics/{rubric}");

        var ready = await GetAsync(package);
        Assert.Equal(4, ready.GetProperty("rubric").GetProperty("rows").GetArrayLength());
        Assert.Equal(["F/A"], ready.GetProperty("answerKey").GetProperty("rows")[0].GetProperty("answer").GetProperty("acceptedAlternatives").EnumerateArray().Select(a => a.GetString()!));
        await RejectedAsync(Admin.PutAsync($"/api/answer-keys/{key}/questions/{rows[0].GetProperty("question").GetProperty("id")}", new { modelAnswer = "x" }), "locked");

        // A second key version replaces the first only when approved.
        var second = await CreateAsync($"/api/paper-versions/{version}/answer-keys", new { });
        Assert.Equal(key, (await GetAsync(package)).GetProperty("answerKey").GetProperty("id").GetInt32());
        await ApproveAsync($"/api/answer-keys/{second}");
        Assert.Equal(second, (await GetAsync(package)).GetProperty("answerKey").GetProperty("id").GetInt32());

        // A new paper version carries both over as drafts, and stays unusable until they are approved again.
        var next = await CreateAsync($"/api/papers/{paper}/versions", new { });
        var copied = (await GetAsync($"/api/paper-versions/{next}/rubrics"))[0];
        Assert.Equal("draft", copied.GetProperty("status").GetString());
        await ApproveAsync($"/api/paper-versions/{next}");
        await RejectedAsync(Admin.GetAsync(package), "no approved answer key");
        await ApproveAsync($"/api/answer-keys/{(await GetAsync($"/api/paper-versions/{next}/answer-keys"))[0].GetProperty("id")}");
        await ApproveAsync($"/api/rubrics/{copied.GetProperty("id")}");
        Assert.Equal(2, (await GetAsync(package)).GetProperty("paper").GetProperty("versionNumber").GetInt32());
        Assert.Equal(["approved", "superseded"], (await GetAsync($"/api/papers/{paper}")).GetProperty("versions").EnumerateArray().Select(v => v.GetProperty("status").GetString()!));
    }

    [Fact]
    public async Task Nobody_reviews_a_paper_key_or_rubric_they_worked_on()
    {
        var s = await NewExamAsync();
        var checker = await CheckerAsync();
        var editor = await Api.CreateReadyUserAsync("mc.editor", ExamAdmin);
        var head = await Api.CreateReadyUserAsync("mc.head", 5);
        var paper = await CreateAsync("/api/papers", NewPaper(s));
        var version = (await GetAsync($"/api/papers/{paper}")).GetProperty("versions")[0].GetProperty("id").GetInt32();
        var url = $"/api/paper-versions/{version}";
        var part = await CreateAsync($"{url}/parts", new { title = "Part I", maximumMarks = 10 });
        // A second person adds a question, which makes them a maker too.
        await OkAsync(editor.PostAsync($"/api/paper-parts/{part}/questions", new { number = "1", text = "Find the load.", answerType = "numerical", maximumMarks = 10 }));

        await RejectedAsync(checker.PostAsync($"{url}/approve", await VersionOf(url)), "Submit this version");
        await RejectedAsync(Admin.PostAsync($"{url}/submit", await VersionOf(url)), "official question paper");
        await PrepareForSubmitAsync(version);
        await OkAsync(Admin.PostAsync($"{url}/submit", await VersionOf(url)));
        await RejectedAsync(Admin.PostAsync($"{url}/parts", new { title = "Late", maximumMarks = 1 }), "waiting for approval");
        await RejectedAsync(Admin.PostAsync($"/api/papers/{paper}/versions"), "waiting for approval");
        foreach (var maker in new[] { Admin, editor })
        {
            await RejectedAsync(maker.PostAsync($"{url}/approve", await VersionOf(url)), "another person must review");
            await RejectedAsync(maker.PostAsync($"{url}/reject", new { rowVersion = (await GetAsync(url)).GetProperty("rowVersion").GetString(), reason = "No" }), "another person must review");
        }

        // The queue shows it to everyone who may approve papers, and marks it as own work for its makers.
        async Task<JsonElement> Queued(ApiUser user) => (await (await user.GetAsync("/api/approvals?pageSize=100")).JsonAsync()).GetProperty("items").EnumerateArray()
            .Single(i => i.GetProperty("kind").GetString() == "paper" && i.GetProperty("id").GetInt32() == version);
        Assert.True((await Queued(editor)).GetProperty("isOwnWork").GetBoolean());
        Assert.False((await Queued(checker)).GetProperty("isOwnWork").GetBoolean());
        // Head examiners approve rubrics, so their queue has rubrics but no papers.
        Assert.DoesNotContain("\"kind\":\"paper\"", await (await head.GetAsync("/api/approvals?pageSize=100")).Content.ReadAsStringAsync());

        var current = (await GetAsync(url)).GetProperty("rowVersion").GetString();
        await RejectedAsync(checker.PostAsync($"{url}/reject", new { rowVersion = current, reason = " " }), "Say what has to change", BadRequest);
        await OkAsync(checker.PostAsync($"{url}/reject", new { rowVersion = current, reason = "State the units." }));
        await OkAsync(Admin.PostAsync($"{url}/submit", await VersionOf(url)));
        await OkAsync(editor.PostAsync($"{url}/withdraw", await VersionOf(url)));
        await ApproveAsync(url);

        var history = await GetAsync($"{url}/history");
        Assert.Equal(["approved", "submitted", "withdrawn", "submitted", "rejected", "submitted", "edited", "edited", "edited", "edited", "created"],
            history.GetProperty("events").EnumerateArray().Select(e => e.GetProperty("type").GetString()!));
        Assert.Contains("State the units.", history.GetRawText());
        Assert.True(history.GetProperty("isOwnWork").GetBoolean());
        var log = await (await Admin.GetAsync("/api/audit-logs?action=Paper.Rejected")).Content.ReadAsStringAsync();
        Assert.Contains("acad.checker", log);

        // The same rule for an answer key written by a head examiner and a rubric: the submitter cannot approve, others can.
        var key = (await (await head.PostAsync($"{url}/answer-keys")).JsonAsync()).GetProperty("id").GetInt32();
        var question = (await GetAsync($"/api/answer-keys/{key}")).GetProperty("rows")[0].GetProperty("question").GetProperty("id").GetInt32();
        await OkAsync(head.PutAsync($"/api/answer-keys/{key}/questions/{question}", new { modelAnswer = "12.5 kN", numericalAnswer = 12.5 }));
        await OkAsync(Admin.PostAsync($"/api/answer-keys/{key}/submit", await VersionOf($"/api/answer-keys/{key}")));
        await RejectedAsync(Admin.PostAsync($"/api/answer-keys/{key}/approve", await VersionOf($"/api/answer-keys/{key}")), "another person must review");
        await RejectedAsync(Admin.PostAsync($"{url}/answer-keys"), "waiting for approval", Conflict);
        await OkAsync(editor.PostAsync($"/api/answer-keys/{key}/approve", await VersionOf($"/api/answer-keys/{key}")));

        var rubric = await CreateAsync($"{url}/rubrics", new { });
        await OkAsync(Admin.PutAsync($"/api/rubrics/{rubric}/questions/{question}", new { points = new[] { new { description = "Result", marks = 10 } }, numericalTolerance = 0 }));
        await OkAsync(Admin.PostAsync($"/api/rubrics/{rubric}/submit", await VersionOf($"/api/rubrics/{rubric}")));
        await RejectedAsync(Admin.PostAsync($"/api/rubrics/{rubric}/approve", await VersionOf($"/api/rubrics/{rubric}")), "another person must review");
        await OkAsync(checker.PostAsync($"/api/rubrics/{rubric}/approve", await VersionOf($"/api/rubrics/{rubric}")));
    }

    [Fact]
    public async Task Database_itself_protects_separate_approval_and_its_history()
    {
        var (_, version) = await ApprovedPaperAsync(await NewExamAsync());
        async Task<string> Fails(string sql) => (await Assert.ThrowsAnyAsync<Exception>(() => Api.QueryAsync(db => db.Database.ExecuteSqlRawAsync(sql, version)))).Message;
        Assert.Contains("CK_PaperVersion_SeparateApproval", await Fails("UPDATE PaperVersions SET ApprovedBy = SubmittedBy WHERE Id = {0}"));
        Assert.Contains("cannot be changed", await Fails("UPDATE DocumentEvents SET UserId = 1 WHERE PaperVersionId = {0}"));
        Assert.Contains("cannot be changed", await Fails("DELETE DocumentEvents WHERE PaperVersionId = {0}"));
    }

    [Fact]
    public async Task Deleting_a_question_of_a_new_version_also_removes_its_copied_answer()
    {
        var s = await NewExamAsync();
        var (paper, version) = await ApprovedPaperAsync(s);
        await ApprovedKeyAsync(version);
        var next = await CreateAsync($"/api/papers/{paper}/versions", new { });
        var question = (await GetAsync($"/api/paper-versions/{next}")).GetProperty("parts")[0].GetProperty("questions")[0].GetProperty("id").GetInt32();
        await OkAsync(Admin.Http.DeleteAsync($"/api/questions/{question}"));
        var part = (await GetAsync($"/api/paper-versions/{next}")).GetProperty("parts")[1].GetProperty("id").GetInt32();
        await OkAsync(Admin.Http.DeleteAsync($"/api/paper-parts/{part}"));
        var key = (await GetAsync($"/api/paper-versions/{next}/answer-keys"))[0].GetProperty("id").GetInt32();
        Assert.Equal(2, (await GetAsync($"/api/answer-keys/{key}")).GetProperty("rows").GetArrayLength());
    }

    [Fact]
    public async Task Each_subject_of_a_candidate_can_have_a_different_examiner()
    {
        var s = await NewExamAsync(5);
        await ImportAsync(s.ExamId, List(s, "241055", "241056", "241057"));
        await OkAsync(Admin.PostAsync($"/api/examinations/{s.ExamId}/register-official"));
        for (var i = 0; i < 5; i++)
        {
            var username = $"marker.{(char)('a' + i)}";
            await Api.CreateUserAsync(username, Examiner);
            var (paper, _) = await ApprovedPaperAsync(s, i);
            var assignment = await CreateAsync("/api/assignments", new { examinerId = await Api.UserIdAsync(username), paperId = paper, workload = 50 });
            Assert.Equal(3, (await (await Admin.PostAsync($"/api/assignments/{assignment}/books", new { })).JsonAsync()).GetProperty("count").GetInt32());
        }
        var subjects = (await GetAsync($"/api/registrations/lookup?examinationId={s.ExamId}&rollNumber=241056")).GetProperty("subjects").EnumerateArray();
        Assert.Equal(["Test marker.a", "Test marker.b", "Test marker.c", "Test marker.d", "Test marker.e"],
            subjects.Select(x => x.GetProperty("papers")[0].GetProperty("examiner").GetString()!));
    }

    [Fact]
    public async Task Books_are_shared_out_once_and_within_the_workload()
    {
        var s = await NewExamAsync();
        await ImportAsync(s.ExamId, List(s, "98", "99", "100", "101", "102"));
        await OkAsync(Admin.PostAsync($"/api/examinations/{s.ExamId}/register-official"));
        var first = await Api.CreateReadyUserAsync("share.one", Examiner);
        await Api.CreateUserAsync("share.two", Examiner);
        await Api.CreateUserAsync("share.none", Student);
        var draft = await CreateAsync("/api/papers", NewPaper(s, type: "B"));
        var (paper, _) = await ApprovedPaperAsync(s);
        int one = await Api.UserIdAsync("share.one"), two = await Api.UserIdAsync("share.two");
        await RejectedAsync(Admin.PostAsync("/api/assignments", new { examinerId = one, paperId = draft, workload = 5 }), "approved version");
        await RejectedAsync(Admin.PostAsync("/api/assignments", new { examinerId = await Api.UserIdAsync("share.none"), paperId = paper, workload = 5 }), "Examiner role");

        var a = await CreateAsync("/api/assignments", new { examinerId = one, paperId = paper, workload = 2 });
        await RejectedAsync(Admin.PostAsync("/api/assignments", new { examinerId = one, paperId = paper, workload = 2 }), "already assigned", Conflict);
        await OkAsync(Admin.PostAsync($"/api/assignments/{a}/books", new { fromRollNumber = "99", toRollNumber = "101" }));
        Assert.Equal(["99", "100"], (await GetAsync($"/api/assignments/{a}/books")).GetProperty("items").EnumerateArray().Select(b => b.GetProperty("rollNumber").GetString()!));
        await RejectedAsync(Admin.PostAsync($"/api/assignments/{a}/books", new { }), "workload is full");

        var b = await CreateAsync("/api/assignments", new { examinerId = two, paperId = paper, workload = 50 });
        Assert.Equal(3, (await (await Admin.PostAsync($"/api/assignments/{b}/books", new { })).JsonAsync()).GetProperty("count").GetInt32());
        Assert.Equal(0, (await GetAsync($"/api/assignments/{b}")).GetProperty("unallocated").GetInt32());

        var mine = (await (await first.GetAsync("/api/assignments/mine")).JsonAsync()).GetProperty("items");
        Assert.Equal(a, Assert.Single(mine.EnumerateArray()).GetProperty("id").GetInt32());

        await OkAsync(Admin.PutAsync($"/api/assignments/{a}/status", new { status = "cancelled" }));
        Assert.Equal(2, (await GetAsync($"/api/assignments/{b}")).GetProperty("unallocated").GetInt32());
        await CreateAsync("/api/assignments", new { examinerId = one, paperId = paper, workload = 2 });
    }

    [Fact]
    public async Task Dashboard_counts_academic_records()
    {
        await NewExamAsync();
        var dashboard = await GetAsync("/api/dashboard");
        Assert.True(dashboard.GetProperty("activeExaminations").GetInt32() >= 1);
        Assert.True(dashboard.GetProperty("registeredSubjects").GetInt32() >= 1);
        Assert.Equal(JsonValueKind.Number, dashboard.GetProperty("totalCandidates").ValueKind);
    }
}
