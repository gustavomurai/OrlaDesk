using System.Net;
using System.Net.Mail;
using System.Threading.Channels;

namespace OrlaDesk.Api.Security;

public sealed record ConfirmationMessage(string Email, Guid UserId, string Token);

public interface IConfirmationEmailSender
{
    bool IsConfigured { get; }
    Task SendAsync(ConfirmationMessage message, CancellationToken cancellationToken);
}

internal sealed class SmtpConfirmationEmailSender(IConfiguration configuration) : IConfirmationEmailSender
{
    private readonly IConfigurationSection _settings = configuration.GetSection("Identity:Email");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_settings["Host"])
        && MailAddress.TryCreate(_settings["From"], out _)
        && string.IsNullOrEmpty(_settings["Username"]) == string.IsNullOrEmpty(_settings["Password"])
        && (_settings["Port"] is null || int.TryParse(_settings["Port"], out var port) && port is > 0 and <= 65535);

    public async Task SendAsync(ConfirmationMessage confirmation, CancellationToken cancellationToken)
    {
        using var smtp = new SmtpClient(_settings["Host"]!, _settings.GetValue("Port", 587))
        {
            EnableSsl = true
        };
        if (!string.IsNullOrEmpty(_settings["Username"]))
        {
            smtp.Credentials = new NetworkCredential(_settings["Username"], _settings["Password"]);
        }

        using var message = new MailMessage(new MailAddress(_settings["From"]!), new MailAddress(confirmation.Email))
        {
            Subject = "Confirmação de cadastro do OrlaDesk",
            Body = $"Confirme o cadastro iniciado por você.\nIdentificador: {confirmation.UserId:D}\nCódigo: {confirmation.Token}"
        };
        await smtp.SendMailAsync(message, cancellationToken);
    }
}

public sealed class ConfirmationEmailQueue(IConfirmationEmailSender sender, ILogger<ConfirmationEmailQueue> logger)
    : BackgroundService
{
    private const int MaxAttempts = 3;
    private readonly Channel<ConfirmationMessage> _messages = Channel.CreateBounded<ConfirmationMessage>(64);
    private int _stopped;

    public bool IsAvailable => Volatile.Read(ref _stopped) == 0 && sender.IsConfigured;

    public void Enqueue(ConfirmationMessage message)
    {
        if (!_messages.Writer.TryWrite(message))
        {
            logger.LogWarning("The confirmation email queue could not accept a message.");
        }
    }

    public override Task StopAsync(CancellationToken cancellationToken)
    {
        Volatile.Write(ref _stopped, 1);
        _messages.Writer.TryComplete();
        return base.StopAsync(cancellationToken);
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _messages.Reader.ReadAllAsync(stoppingToken))
        {
            for (var attempt = 1; attempt <= MaxAttempts && !stoppingToken.IsCancellationRequested; attempt++)
            {
                try
                {
                    using var timeout = CancellationTokenSource.CreateLinkedTokenSource(stoppingToken);
                    timeout.CancelAfter(TimeSpan.FromSeconds(15));
                    await sender.SendAsync(message, timeout.Token);
                    break;
                }
                catch (Exception) when (!stoppingToken.IsCancellationRequested)
                {
                    if (attempt == MaxAttempts)
                    {
                        logger.LogWarning("A confirmation email could not be delivered after {Attempts} attempts.", attempt);
                        break;
                    }

                    await Task.Delay(TimeSpan.FromSeconds(attempt), stoppingToken);
                }
            }
        }
    }
}
