using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.Extensions.Options;
using MailKit;
using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace MvcMovie.Services;

public sealed class EmailSender : IEmailSender
{
    private readonly MailSettings _settings;

    public EmailSender(IOptions<MailSettings> settings)
    {
        _settings = settings.Value;
    }

    public async Task SendEmailAsync(string email, string subject, string htmlMessage)
    {
        var mail = _settings.Mail?.Trim();
        var password = _settings.Password?.Replace(" ", "", StringComparison.Ordinal);

        if (string.IsNullOrWhiteSpace(mail) || string.IsNullOrWhiteSpace(password))
        {
            throw new InvalidOperationException(
                "MailSettings:Mail và MailSettings:Password đang trống. Hãy cấu hình địa chỉ Gmail và App Password qua User Secrets hoặc biến môi trường.");
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.DisplayName, mail));
        message.To.Add(MailboxAddress.Parse(email));
        message.Subject = subject;
        message.Body = new BodyBuilder
        {
            HtmlBody = htmlMessage
        }.ToMessageBody();

        var secureSocketOptions = _settings.Port switch
        {
            587 => SecureSocketOptions.StartTls,
            465 => SecureSocketOptions.SslOnConnect,
            _ => SecureSocketOptions.Auto
        };

        using var client = new SmtpClient();
        await client.ConnectAsync(_settings.Host, _settings.Port, secureSocketOptions);
        try
        {
            await client.AuthenticateAsync(mail, password);
            await client.SendAsync(FormatOptions.Default, message);
        }
        finally
        {
            if (client.IsConnected)
            {
                await client.DisconnectAsync(true);
            }
        }
    }
}
