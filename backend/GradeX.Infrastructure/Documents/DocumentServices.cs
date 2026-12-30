using System.Security.Cryptography;
using System.Text;
using System.Threading.Channels;
using ExcelDataReader;
using GradeX.Application.Common;
using GradeX.Application.Features.Evaluation;
using GradeX.Application.Features.PaperUploads;
using GradeX.Application.Features.Scanning;
using GradeX.Application.Security;
using MediatR;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GradeX.Infrastructure.Documents;

/// <summary>
/// Files on disk outside the web root, each encrypted with AES-256-GCM under the application's encryption key, so a
/// copied folder reveals nothing. Layout: nonce (12) + tag (16) + ciphertext.
/// </summary>
public sealed class EncryptedDocumentStorage(IOptions<SecurityOptions> options, IConfiguration configuration, Microsoft.AspNetCore.Hosting.IWebHostEnvironment? environment = null) : IDocumentStorage
{
    private const int NonceSize = 12, TagSize = 16;
    private readonly byte[] _key = Convert.FromBase64String(options.Value.EncryptionKey);
    private readonly string _root = Path.GetFullPath(configuration["Storage:Path"] is { Length: > 0 } path ? path
        : Path.Combine(environment?.ContentRootPath ?? AppContext.BaseDirectory, "App_Data", "documents"));

    public async Task<string> SaveAsync(byte[] content, CancellationToken ct)
    {
        var key = $"{DateTime.UtcNow:yyyy}/{Guid.NewGuid():N}.bin";
        var output = new byte[NonceSize + TagSize + content.Length];
        RandomNumberGenerator.Fill(output.AsSpan(0, NonceSize));
        using (var aes = new AesGcm(_key, TagSize))
            aes.Encrypt(output.AsSpan(0, NonceSize), content, output.AsSpan(NonceSize + TagSize), output.AsSpan(NonceSize, TagSize), Encoding.ASCII.GetBytes(key));
        var file = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllBytesAsync(file, output, ct);
        return key;
    }

    public async Task<byte[]> ReadAsync(string key, CancellationToken ct)
    {
        var file = PathOf(key);
        if (!File.Exists(file)) throw new NotFoundException("The stored file");
        var input = await File.ReadAllBytesAsync(file, ct);
        var plain = new byte[input.Length - NonceSize - TagSize];
        using var aes = new AesGcm(_key, TagSize);
        // The key is authenticated too, so a file cannot be swapped for another one.
        aes.Decrypt(input.AsSpan(0, NonceSize), input.AsSpan(NonceSize + TagSize), input.AsSpan(NonceSize, TagSize), plain, Encoding.ASCII.GetBytes(key));
        return plain;
    }

    public void Delete(string key)
    {
        var file = PathOf(key);
        if (File.Exists(file)) File.Delete(file);
    }

    private string PathOf(string key)
    {
        var file = Path.GetFullPath(Path.Combine(_root, key));
        return file.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? file : throw new InvalidOperationException("Invalid storage key.");
    }
}

/// <summary>
/// Works through a queue one item at a time in the background, so uploading returns at once. Woken by Notify, and every
/// 30 seconds in case a signal was missed. Work cut off by a restart is queued again on start.
/// </summary>
public abstract class QueueWorker(IServiceScopeFactory scopes, ILogger logger, string what) : BackgroundService
{
    private static readonly TimeSpan Poll = TimeSpan.FromSeconds(30);
    private readonly Channel<bool> _signal = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    protected abstract IRequest Requeue { get; }
    /// <summary>Processes one item; false when nothing is waiting.</summary>
    protected abstract IRequest<bool> Next { get; }

    public void Notify() => _signal.Writer.TryWrite(true);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await Task.Yield();
        try { await SendAsync(Requeue, ct); }
        catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Could not requeue interrupted {What}", what); }
        while (!ct.IsCancellationRequested)
        {
            try
            {
                while (await SendAsync(Next, ct)) { }
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { return; }
            catch (Exception ex) { logger.LogError(ex, "Processing {What} failed", what); }
            using var wait = CancellationTokenSource.CreateLinkedTokenSource(ct);
            wait.CancelAfter(Poll);
            try { await _signal.Reader.ReadAsync(wait.Token); }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested) { }
            catch (OperationCanceledException) { return; }
        }
    }

    private async Task<T> SendAsync<T>(IRequest<T> request, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
    }

    private async Task SendAsync(IRequest request, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        await scope.ServiceProvider.GetRequiredService<ISender>().Send(request, ct);
    }
}

/// <summary>Reads uploaded question papers.</summary>
public sealed class ExtractionWorker(IServiceScopeFactory scopes, ILogger<ExtractionWorker> logger) : QueueWorker(scopes, logger, "uploaded papers"), IExtractionQueue
{
    protected override IRequest Requeue => new RequeueInterruptedPapersCommand();
    protected override IRequest<bool> Next => new ReadNextPaperCommand();
}

/// <summary>Reads uploaded official answer keys, to suggest the answer to each question.</summary>
public sealed class AnswerKeyWorker(IServiceScopeFactory scopes, ILogger<AnswerKeyWorker> logger) : QueueWorker(scopes, logger, "answer key files"), IAnswerKeyReadingQueue
{
    protected override IRequest Requeue => new GradeX.Application.Features.Marking.RequeueInterruptedAnswerKeyFilesCommand();
    protected override IRequest<bool> Next => new GradeX.Application.Features.Marking.ReadNextAnswerKeyFileCommand();
}

/// <summary>Reads scanned answer books, and sorts piles of answer pages into them: barcode, cover and pages.</summary>
public sealed class AnswerBookWorker(IServiceScopeFactory scopes, ILogger<AnswerBookWorker> logger) : QueueWorker(scopes, logger, "scanned answer books"), IScanProcessingQueue
{
    protected override IRequest Requeue => new RequeueInterruptedAnswerBooksCommand();
    protected override IRequest<bool> Next => new ProcessNextAnswerBookCommand();
}

/// <summary>Has handed-over answer books evaluated.</summary>
public sealed class EvaluationWorker(IServiceScopeFactory scopes, ILogger<EvaluationWorker> logger) : QueueWorker(scopes, logger, "answer book evaluations"), IEvaluationQueue
{
    protected override IRequest Requeue => new RequeueInterruptedEvaluationsCommand();
    protected override IRequest<bool> Next => new EvaluateNextAnswerBookCommand();
}

/// <summary>Reads question papers uploaded as the checking reference of a subject (three-step checking flow).</summary>
public sealed class CheckingPaperWorker(IServiceScopeFactory scopes, ILogger<CheckingPaperWorker> logger) : QueueWorker(scopes, logger, "checking question papers"), ICheckingPaperQueue
{
    protected override IRequest Requeue => new GradeX.Application.Features.Checking.RequeueCheckingPapersCommand();
    protected override IRequest<bool> Next => new GradeX.Application.Features.Checking.ReadNextCheckingPaperCommand();
}

/// <summary>Has answer books of the three-step checking flow read and marked by the AI.</summary>
public sealed class CheckingWorker(IServiceScopeFactory scopes, ILogger<CheckingWorker> logger) : QueueWorker(scopes, logger, "answer checking"), ICheckingQueue
{
    protected override IRequest Requeue => new GradeX.Application.Features.Checking.RequeueSubmissionsCommand();
    protected override IRequest<bool> Next => new GradeX.Application.Features.Checking.CheckNextSubmissionCommand();
}

/// <summary>CSV, or the first sheet of an Excel workbook (.xlsx or .xls), recognized from the content.</summary>
public sealed class TableReader : ITableReader
{
    static TableReader() => Encoding.RegisterProvider(CodePagesEncodingProvider.Instance);

    public List<(int Line, List<string> Fields)> Read(byte[] content)
    {
        var isZip = content.AsSpan().StartsWith("PK\u0003\u0004"u8);
        var isOle = content.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xD0, 0xCF, 0x11, 0xE0]);
        if (!isZip && !isOle)
        {
            if (content.Contains((byte)0)) throw new BusinessRuleException("Upload a CSV or Excel file.");
            return CsvReader.Parse(Encoding.UTF8.GetString(content));
        }
        try
        {
            using var stream = new MemoryStream(content);
            using var reader = ExcelReaderFactory.CreateReader(stream);
            var rows = new List<(int, List<string>)>();
            var line = 0;
            while (reader.Read())
            {
                line++;
                var fields = Enumerable.Range(0, reader.FieldCount).Select(i => Cell(reader.GetValue(i))).ToList();
                if (fields.Any(f => f.Length > 0)) rows.Add((line, fields));
            }
            return rows;
        }
        catch (Exception ex) when (ex is not BusinessRuleException) { throw new BusinessRuleException("This Excel file cannot be read. Save it again as .xlsx or CSV."); }
    }

    private static string Cell(object? value) => value switch
    {
        null => "",
        double d when d == Math.Floor(d) && Math.Abs(d) < 1e15 => ((long)d).ToString(System.Globalization.CultureInfo.InvariantCulture),
        IFormattable f => f.ToString(null, System.Globalization.CultureInfo.InvariantCulture),
        _ => value.ToString()!.Trim()
    };
}
