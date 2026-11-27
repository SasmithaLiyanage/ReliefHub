using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using ReliefHub.Application.Interfaces;

namespace ReliefHub.Infrastructure.Services.Email;

/// <summary>
/// <see cref="IEmailSender"/> that hands messages to a background worker.
/// The HTTP request returns without waiting for SMTP, so response time doesn't reveal whether an
/// email address has an account (forgot-password enumeration via timing) and slow SMTP can't block users.
/// Messages live only in memory; anything queued is lost if the process stops before delivery.
/// </summary>
public sealed class QueuedEmailSender : IEmailSender
{
    private readonly Channel<EmailMessage> _channel =
        Channel.CreateBounded<EmailMessage>(new BoundedChannelOptions(500)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true
        });

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public Task SendAsync(EmailMessage message, CancellationToken ct = default)
    {
        if (!_channel.Writer.TryWrite(message))
            throw new InvalidOperationException("Email queue is full.");
        return Task.CompletedTask;
    }
}

/// <summary>Background worker that drains <see cref="QueuedEmailSender"/> and delivers via <see cref="IEmailTransport"/>.</summary>
public sealed class EmailDispatchWorker : BackgroundService
{
    private readonly QueuedEmailSender _queue;
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly ILogger<EmailDispatchWorker> _logger;

    public EmailDispatchWorker(QueuedEmailSender queue, IServiceScopeFactory scopeFactory, ILogger<EmailDispatchWorker> logger)
    {
        _queue = queue;
        _scopeFactory = scopeFactory;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var message in _queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var transport = scope.ServiceProvider.GetRequiredService<IEmailTransport>();
                await transport.DeliverAsync(message, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                // Log subject, exception type and SMTP status only — never bodies, recipients or links.
                var status = ex is System.Net.Mail.SmtpException smtp ? smtp.StatusCode.ToString() : "n/a";
                _logger.LogError("Failed to deliver email '{Subject}': {ErrorType} (SMTP status: {SmtpStatus}).",
                    message.Subject, ex.GetType().Name, status);
            }
        }
    }
}
