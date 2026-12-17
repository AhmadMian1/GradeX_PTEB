using System.Net;
using System.Net.Mail;
using System.Threading.Channels;
using GradeX.Application.Common;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace GradeX.Infrastructure.Email;

public sealed class EmailOptions
{
    public const string Section = "Email";
    public string From { get; set; } = "no-reply@gradex.local";
    /// <summary>When set, messages are written here as .eml files instead of being sent. For development.</summary>
    public string? PickupDirectory { get; set; }
    public string? Host { get; set; }
    public int Port { get; set; } = 587;
    public bool UseTls { get; set; } = true;
    public string? Username { get; set; }
    public string? Password { get; set; }
}

/// <summary>Sends in the background, so response time never reveals whether a message was sent.</summary>
public sealed class EmailQueue(IOptions<EmailOptions> options, ILogger<EmailQueue> logger) : BackgroundService, IEmailQueue
{
    private readonly EmailOptions _options = options.Value;
    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(1000);

    public void Enqueue(EmailMessage message)
    {
        if (!_channel.Writer.TryWrite(message)) logger.LogError("Email queue is full; a message was dropped");
    }

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        await foreach (var message in _channel.Reader.ReadAllAsync(ct))
        {
            try { await SendAsync(message, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException) { logger.LogError(ex, "Sending email failed"); }
        }
    }

    private async Task SendAsync(EmailMessage message, CancellationToken ct)
    {
        using var client = new SmtpClient();
        if (!string.IsNullOrEmpty(_options.PickupDirectory))
        {
            client.DeliveryMethod = SmtpDeliveryMethod.SpecifiedPickupDirectory;
            client.PickupDirectoryLocation = Directory.CreateDirectory(_options.PickupDirectory).FullName;
        }
        else if (!string.IsNullOrEmpty(_options.Host))
        {
            client.Host = _options.Host;
            client.Port = _options.Port;
            client.EnableSsl = _options.UseTls;
            if (!string.IsNullOrEmpty(_options.Username))
                client.Credentials = new NetworkCredential(_options.Username, _options.Password);
        }
        else
        {
            logger.LogError("Email is not configured. Set Email:Host or Email:PickupDirectory");
            return;
        }

        using var mail = new MailMessage(_options.From, message.To, message.Subject, message.Body);
        await client.SendMailAsync(mail, ct);
    }
}
