using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Options;
using MimeKit;
using SuccessInvoice.Configuration;

namespace SuccessInvoice.Infrastructure.Email;

public interface IEmailService
{
    Task SendEmailConfirmationAsync(string toEmail, string fullName, string confirmationLink, CancellationToken cancellationToken = default);
    Task SendPasswordResetAsync(string toEmail, string fullName, string resetLink, CancellationToken cancellationToken = default);
}

public sealed class DevConsoleEmailService(ILogger<DevConsoleEmailService> logger) : IEmailService
{
    public Task SendEmailConfirmationAsync(string toEmail, string fullName, string confirmationLink, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "[DEV EMAIL] Email Confirmation for {FullName} <{Email}> | Link: {ConfirmationLink}",
            fullName, toEmail, confirmationLink);
        return Task.CompletedTask;
    }

    public Task SendPasswordResetAsync(string toEmail, string fullName, string resetLink, CancellationToken cancellationToken = default)
    {
        logger.LogInformation(
            "[DEV EMAIL] Password Reset for {FullName} <{Email}> | Link: {ResetLink}",
            fullName, toEmail, resetLink);
        return Task.CompletedTask;
    }
}

public sealed class SmtpEmailService(
    IOptions<EmailSettings> options,
    ILogger<SmtpEmailService> logger) : IEmailService
{
    private readonly EmailSettings _settings = options.Value;

    public Task SendEmailConfirmationAsync(string toEmail, string fullName, string confirmationLink, CancellationToken cancellationToken = default)
    {
        var subject = "Confirm your Success Invoice account";
        var html = $"""
            <div style="font-family:Inter,Arial,sans-serif;max-width:560px;margin:0 auto;padding:24px;background:#EEF6FF;border-radius:12px;">
              <div style="background:#FFFFFF;padding:28px;border-radius:10px;border:1px solid #BFDBFE;">
                <h2 style="color:#172554;margin-top:0;">Welcome to Success Invoice, {System.Net.WebUtility.HtmlEncode(fullName)}!</h2>
                <p style="color:#334155;line-height:1.6;">Please confirm your email address to activate your account and start creating custom invoices.</p>
                <p style="margin:24px 0;">
                  <a href="{confirmationLink}" style="background:#2563EB;color:#FFFFFF;padding:12px 24px;text-decoration:none;border-radius:8px;font-weight:600;display:inline-block;">Confirm Email Address</a>
                </p>
                <p style="color:#64748B;font-size:12px;">If you did not create this account, you can safely ignore this email.</p>
              </div>
            </div>
            """;

        return SendAsync(toEmail, fullName, subject, html, cancellationToken);
    }

    public Task SendPasswordResetAsync(string toEmail, string fullName, string resetLink, CancellationToken cancellationToken = default)
    {
        var subject = "Reset your Success Invoice password";
        var html = $"""
            <div style="font-family:Inter,Arial,sans-serif;max-width:560px;margin:0 auto;padding:24px;background:#EEF6FF;border-radius:12px;">
              <div style="background:#FFFFFF;padding:28px;border-radius:10px;border:1px solid #BFDBFE;">
                <h2 style="color:#172554;margin-top:0;">Password Reset Request</h2>
                <p style="color:#334155;line-height:1.6;">Hi {System.Net.WebUtility.HtmlEncode(fullName)}, we received a request to reset your Success Invoice password.</p>
                <p style="margin:24px 0;">
                  <a href="{resetLink}" style="background:#2563EB;color:#FFFFFF;padding:12px 24px;text-decoration:none;border-radius:8px;font-weight:600;display:inline-block;">Reset Password</a>
                </p>
                <p style="color:#64748B;font-size:12px;">This link will expire shortly. If you didn't request a password reset, please ignore this message.</p>
              </div>
            </div>
            """;

        return SendAsync(toEmail, fullName, subject, html, cancellationToken);
    }

    private async Task SendAsync(string toEmail, string toName, string subject, string htmlBody, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(_settings.SmtpHost))
        {
            logger.LogWarning("SMTP host is not configured; falling back to logging email for {Email} ({Subject})", toEmail, subject);
            return;
        }

        var message = new MimeMessage();
        message.From.Add(new MailboxAddress(_settings.FromName, _settings.FromEmail));
        message.To.Add(new MailboxAddress(toName, toEmail));
        message.Subject = subject;
        message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

        using var client = new SmtpClient();
        var secureOption = _settings.UseSsl ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto;
        await client.ConnectAsync(_settings.SmtpHost, _settings.SmtpPort, secureOption, cancellationToken);

        if (!string.IsNullOrWhiteSpace(_settings.Username))
        {
            await client.AuthenticateAsync(_settings.Username, _settings.Password ?? string.Empty, cancellationToken);
        }

        await client.SendAsync(message, cancellationToken);
        await client.DisconnectAsync(true, cancellationToken);
        logger.LogInformation("Sent email '{Subject}' to {Email}", subject, toEmail);
    }
}
