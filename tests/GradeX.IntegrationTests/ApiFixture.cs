using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using GradeX.Application.Common;
using GradeX.Infrastructure.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OtpNet;

namespace GradeX.IntegrationTests;

/// <summary>Real time plus an offset that tests move forward.</summary>
public sealed class TestClock : TimeProvider
{
    private TimeSpan _offset;
    public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _offset;
    public void Advance(TimeSpan by) => _offset += by;
}

public sealed class CapturedEmail : IEmailQueue
{
    public ConcurrentQueue<EmailMessage> Messages { get; } = new();
    public void Enqueue(EmailMessage message) => Messages.Enqueue(message);
}

/// <summary>
/// Stands in for the AI service, which costs money and needs an internet connection. Answers are set per paper title; it
/// keeps every request, so tests can look at what would have left the server.
/// </summary>
public sealed class FakeEvaluator : IAnswerEvaluator
{
    public ConcurrentDictionary<string, Func<ReadingRequest, ReadingResult>> Readings { get; } = new();
    public ConcurrentDictionary<string, Func<MarkingRequest, MarkingResult>> Markings { get; } = new();
    public ConcurrentQueue<ReadingRequest> ReadingRequests { get; } = new();
    public ConcurrentQueue<MarkingRequest> MarkingRequests { get; } = new();
    /// <summary>Set false to act as a server without an AI key.</summary>
    public bool IsConfigured { get; set; } = true;
    public bool IsAutomatic => true;

    public Task<ReadingResult> ReadAsync(ReadingRequest request, CancellationToken ct)
    {
        ReadingRequests.Enqueue(request);
        return Task.FromResult(Readings.TryGetValue(request.Subject, out var answer) ? answer(request) : new ReadingResult("Test evaluator", [], 0, 0));
    }

    public Task<MarkingResult> MarkAsync(MarkingRequest request, CancellationToken ct)
    {
        MarkingRequests.Enqueue(request);
        return Task.FromResult(Markings.TryGetValue(request.Subject, out var answer) ? answer(request) : new MarkingResult("Test evaluator", [], 0, 0));
    }
}

/// <summary>Runs the real API against a throwaway SQL Server database. Override the server with GRADEX_TEST_SQL.</summary>
public sealed class ApiFixture : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly string SqlServer = Environment.GetEnvironmentVariable("GRADEX_TEST_SQL")
        ?? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";
    private const string AdminPassword = "First#Password1";
    public string StoragePath { get; } = Path.Combine(Path.GetTempPath(), $"gradex-test-{Guid.NewGuid():N}");
    private readonly string _connectionString =
        new SqlConnectionStringBuilder(SqlServer) { InitialCatalog = $"GradeX_Test_{Guid.NewGuid():N}" }.ConnectionString;

    public TestClock Clock { get; } = new();
    public CapturedEmail Email { get; } = new();
    public FakeEvaluator Evaluator { get; } = new();
    public ApiUser Admin { get; private set; } = null!;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        var key = Convert.ToBase64String(Enumerable.Range(1, 32).Select(i => (byte)i).ToArray());
        foreach (var (name, value) in new Dictionary<string, string>
        {
            ["ConnectionStrings:GradeX"] = _connectionString, ["Database:MigrateOnStartup"] = "true",
            ["Security:JwtSigningKey"] = key, ["Security:EncryptionKey"] = key, ["Security:PublicUrl"] = "https://gradex.test",
            ["Security:AuthRequestsPerMinute"] = "100000", ["Swagger:Enabled"] = "true",
            ["BootstrapAdmin:Username"] = "superadmin", ["BootstrapAdmin:Email"] = "admin@gradex.test",
            ["BootstrapAdmin:Password"] = AdminPassword, ["Storage:Path"] = StoragePath
        }) builder.UseSetting(name, value);

        builder.ConfigureTestServices(services =>
        {
            services.AddSingleton<TimeProvider>(Clock);
            services.AddSingleton<IEmailQueue>(Email);
            services.AddSingleton<IAnswerEvaluator>(Evaluator);
        });
    }

    public ApiUser NewBrowser(string username = "nobody", string password = "nothing") =>
        new(this, CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false }),
            username, password);

    /// <summary>
    /// Creates a user and takes them through enrollment and the forced password change. An Exam Admin is given every Exam Admin
    /// permission, as a Super Admin would tick them; use <see cref="CreateNewExamAdminAsync"/> for one with only the defaults.
    /// </summary>
    public Task<ApiUser> CreateReadyUserAsync(string username, params int[] roleIds) => ReadyAsync(username, roleIds.Contains(2), roleIds);

    private async Task<ApiUser> ReadyAsync(string username, bool grantAll, int[] roleIds)
    {
        var password = await CreateUserAsync(username, roleIds);
        if (grantAll) await GrantAllExamAdminPermissionsAsync(await UserIdAsync(username));
        var user = NewBrowser(username, password);
        await user.CompleteFirstSignInAsync($"Chosen#{username}1A");
        return user;
    }

    /// <summary>An Exam Admin given every Exam Admin permission by the Super Admin, signed in and ready.</summary>
    public Task<ApiUser> CreateStaffAsync(string username) => ReadyAsync(username, true, [2]);

    /// <summary>A new Exam Admin, with only what a new Exam Admin starts with (front-page scanning).</summary>
    public Task<ApiUser> CreateNewExamAdminAsync(string username) => ReadyAsync(username, false, [2]);

    public async Task GrantAllExamAdminPermissionsAsync(int userId)
    {
        var choices = (await (await Admin.GetAsync($"/api/users/{userId}/permissions")).JsonAsync()).GetProperty("choices").EnumerateArray()
            .Select(c => c.GetProperty("code").GetString()!).ToArray();
        var response = await Admin.PutAsync($"/api/users/{userId}/permissions", new { codes = choices });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    /// <summary>A second Super Admin, for approving work the shared admin did itself.</summary>
    public Task<ApiUser> CreateApproverAsync(string username) => CreateReadyUserAsync(username, 1);

    public async Task<string> CreateUserAsync(string username, params int[] roleIds)
    {
        var response = await Admin.PostAsync("/api/users", new { username, fullName = $"Test {username}", email = $"{username}@gradex.test", roleIds });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.JsonAsync()).GetProperty("temporaryPassword").GetString()!;
    }

    public async Task<T> QueryAsync<T>(Func<GradeXDbContext, Task<T>> query)
    {
        using var scope = Services.CreateScope();
        return await query(scope.ServiceProvider.GetRequiredService<GradeXDbContext>());
    }

    public Task<int> UserIdAsync(string username) => QueryAsync(db => db.Users.Where(u => u.Username == username).Select(u => u.Id).SingleAsync());

    async Task IAsyncLifetime.InitializeAsync()
    {
        Admin = NewBrowser("superadmin", AdminPassword);
        await Admin.CompleteFirstSignInAsync("Chosen#Password1");
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        await QueryAsync(db => db.Database.EnsureDeletedAsync());
        await base.DisposeAsync();
        if (Directory.Exists(StoragePath)) Directory.Delete(StoragePath, recursive: true);
    }
}

[CollectionDefinition("api")]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>;

/// <summary>Signs the shared admin in afresh, because other tests move the clock past the admin's session.</summary>
public abstract class ApiTest(ApiFixture api) : IAsyncLifetime
{
    protected const int SuperAdmin = 1, ExamAdmin = 2, Student = 6;
    protected ApiFixture Api { get; } = api;
    public Task InitializeAsync() => Api.Admin.SignInAsync();
    public Task DisposeAsync() => Task.CompletedTask;
}

/// <summary>One person at one browser: keeps cookies, the access token and the authenticator secret.</summary>
public sealed class ApiUser(ApiFixture api, HttpClient http, string username, string password)
{
    private string _secret = "";
    public string Username { get; } = username;
    public string Password { get; set; } = password;
    public IReadOnlyList<string> RecoveryCodes { get; private set; } = [];
    public HttpClient Http => http;

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) => http.PostAsJsonAsync(url, body ?? new { });
    public Task<HttpResponseMessage> PutAsync(string url, object body) => http.PutAsJsonAsync(url, body);
    public Task<HttpResponseMessage> GetAsync(string url) => http.GetAsync(url);
    public Task<HttpResponseMessage> LoginAsync(string? password = null) =>
        PostAsync("/api/auth/login", new { username = Username, password = password ?? Password });

    /// <summary>Moves to the next time step first, because a code is accepted only once.</summary>
    public string NextCode()
    {
        api.Clock.Advance(TimeSpan.FromSeconds(31));
        return new Totp(Base32Encoding.ToBytes(_secret)).ComputeTotp(api.Clock.GetUtcNow().UtcDateTime);
    }

    public async Task<string> PasswordStepAsync(string expectedStep)
    {
        var response = await LoginAsync();
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var json = await response.JsonAsync();
        Assert.Equal(expectedStep, json.GetProperty("nextStep").GetString());
        return json.GetProperty("mfaToken").GetString()!;
    }

    public async Task EnrollAsync()
    {
        var mfaToken = await PasswordStepAsync("enroll");
        var enrollment = await (await PostAsync("/api/auth/mfa/enroll", new { mfaToken })).JsonAsync();
        _secret = enrollment.GetProperty("manualKey").GetString()!.Replace(" ", "");
        var confirmed = await (await PostAsync("/api/auth/mfa/enroll/confirm", new { mfaToken, code = NextCode() })).JsonAsync();
        RecoveryCodes = [.. confirmed.GetProperty("recoveryCodes").EnumerateArray().Select(c => c.GetString()!)];
        UseSession(confirmed.GetProperty("session"));
    }

    public async Task CompleteFirstSignInAsync(string newPassword)
    {
        await EnrollAsync();
        var response = await PostAsync("/api/auth/change-password", new { currentPassword = Password, newPassword });
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Password = newPassword;
    }

    public async Task SignInAsync()
    {
        var mfaToken = await PasswordStepAsync("verify");
        var response = await PostAsync("/api/auth/mfa/verify", new { mfaToken, code = NextCode() });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        UseSession(await response.JsonAsync());
    }

    public async Task<HttpResponseMessage> RefreshAsync()
    {
        var response = await PostAsync("/api/auth/refresh");
        if (response.IsSuccessStatusCode) UseSession(await response.JsonAsync());
        return response;
    }

    private void UseSession(JsonElement session) =>
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", session.GetProperty("accessToken").GetString());
}

public static class HttpExtensions
{
    public static async Task<JsonElement> JsonAsync(this HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
}
