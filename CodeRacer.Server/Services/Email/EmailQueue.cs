using System.Threading.Channels;
using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;

namespace CodeRacer.Server.Services.Email;

/// <summary>
/// In-memory queue between the requests that produce emails and the <see cref="EmailDispatcher"/>
/// that sends them. When the queue is full (a mail server that stays down), new emails are dropped
/// and logged instead of making requests wait.
/// </summary>
public sealed class EmailQueue(ILogger<EmailQueue> logger) : IEmailQueue
{
    private const int Capacity = 100;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true
        });

    public ChannelReader<EmailMessage> Reader => _channel.Reader;

    public void Enqueue(EmailMessage message)
    {
        if (!_channel.Writer.TryWrite(message))
        {
            logger.LogWarning("The email queue is full; an email was dropped.");
            _ = EmailFailureHandler.RunAsync(message, logger, CancellationToken.None);
        }
    }
}
