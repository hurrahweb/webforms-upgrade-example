using System.Net.Sockets;
using System.Threading.Channels;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;
using WebFormsUpgrade.Domain;

namespace WebFormsUpgrade.Mail;

public record MailText(string To, string Subject, string Text);

// a page adds a message and does not wait for the mail server
public sealed class MailQueue
{
    private readonly Channel<MailText> _mails = Channel.CreateBounded<MailText>(new BoundedChannelOptions(10_000) { FullMode = BoundedChannelFullMode.DropWrite });

    public ChannelReader<MailText> Mails => _mails.Reader;

    public void Add(MailText mail) => _mails.Writer.TryWrite(mail);
}

public sealed class MailSender(MailQueue queue, Settings settings, ILogger<MailSender> log) : BackgroundService
{
    private static readonly TimeSpan[] Waits = [TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(30)];

    protected override async Task ExecuteAsync(CancellationToken stopping)
    {
        await foreach (MailText mail in queue.Mails.ReadAllAsync(stopping))
        {
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    await SendAsync(mail, stopping);
                    break;
                }
                // the log never holds the text, because it can hold a one-time link
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    bool canRetry = attempt < Waits.Length && error is IOException or SocketException or ServiceNotConnectedException or SmtpProtocolException;
                    log.Log(canRetry ? LogLevel.Warning : LogLevel.Error, error, "Could not send the email {Subject}. Another try follows: {CanRetry}", mail.Subject, canRetry);
                    if (!canRetry) break;
                    await Task.Delay(Waits[attempt], stopping);
                }
            }
        }
    }

    private async Task SendAsync(MailText mail, CancellationToken stopping)
    {
        string server = await settings.TextAsync("SMTPServer");
        string from = await settings.TextAsync("HostEmailAddress");
        if (server == "" || from == "") throw new InvalidOperationException("Set the mail server and the host email address in the settings.");

        using MimeMessage message = new();
        message.From.Add(MailboxAddress.Parse(from));
        message.To.Add(MailboxAddress.Parse(mail.To));
        message.Subject = mail.Subject;
        message.Body = new TextPart("plain") { Text = mail.Text };

        int port = await settings.NumberAsync("SMTPPort");
        SecureSocketOptions security = !await settings.IsOnAsync("SMTPUseSSL") ? SecureSocketOptions.None : port == 465 ? SecureSocketOptions.SslOnConnect : SecureSocketOptions.StartTls;
        using SmtpClient client = new();
        await client.ConnectAsync(server, port, security, stopping);
        if (await settings.IsOnAsync("SMTPAuthentication"))
            await client.AuthenticateAsync(await settings.TextAsync("SMTPUsername"), await settings.TextAsync("SMTPPassword"), stopping);
        await client.SendAsync(message, stopping);
        await client.DisconnectAsync(true, stopping);
    }
}
