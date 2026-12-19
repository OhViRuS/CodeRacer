using CodeRacer.Server.Interfaces;
using CodeRacer.Server.Models;
using CodeRacer.Server.Services.Email;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using NSubstitute.ExceptionExtensions;

namespace CodeRacer.Server.Tests.Unit;

/// <summary>
/// Tests for the email queue and the background worker that sends the queued emails.
/// </summary>
public class EmailDispatcherTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private readonly EmailQueue _queue = new(NullLogger<EmailQueue>.Instance);
    private readonly IEmailSender _sender = Substitute.For<IEmailSender>();

    private EmailDispatcher CreateDispatcher() =>
        new(_queue, _sender, NullLogger<EmailDispatcher>.Instance);

    [Fact]
    public async Task QueuedEmail_IsSentByTheWorker()
    {
        // Arrange
        var sent = new TaskCompletionSource<EmailMessage>(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.SendAsync(Arg.Do<EmailMessage>(message => sent.TrySetResult(message)), Arg.Any<CancellationToken>())
            .Returns(Task.CompletedTask);
        using var dispatcher = CreateDispatcher();
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        _queue.Enqueue(new EmailMessage("racer@example.com", "Subject", "Body"));
        var message = await sent.Task.WaitAsync(Timeout);
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        Assert.Equal("racer@example.com", message.To);
        Assert.Equal("Subject", message.Subject);
    }

    [Fact]
    public async Task FailedEmail_DoesNotStopTheWorker()
    {
        // Arrange - the first send fails, the second one works
        var sentSecond = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.SendAsync(Arg.Is<EmailMessage>(m => m.To == "first@example.com"), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("mail server is down"));
        _sender.SendAsync(Arg.Is<EmailMessage>(m => m.To == "second@example.com"), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                sentSecond.TrySetResult();
                return Task.CompletedTask;
            });
        using var dispatcher = CreateDispatcher();
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        _queue.Enqueue(new EmailMessage("first@example.com", "One", "Body"));
        _queue.Enqueue(new EmailMessage("second@example.com", "Two", "Body"));
        await sentSecond.Task.WaitAsync(Timeout);
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        await _sender.Received(1).SendAsync(
            Arg.Is<EmailMessage>(m => m.To == "second@example.com"),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task StoppingTheWorker_WithAnEmptyQueue_FinishesWithoutError()
    {
        // Arrange
        using var dispatcher = CreateDispatcher();
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        await _sender.DidNotReceiveWithAnyArgs().SendAsync(default!, default);
    }

    [Fact]
    public void Enqueue_WhenTheQueueIsFull_DropsTheEmailInsteadOfBlocking()
    {
        // Act - far more than the queue holds, with no worker reading
        var exception = Record.Exception(() =>
        {
            for (var i = 0; i < 500; i++)
            {
                _queue.Enqueue(new EmailMessage("racer@example.com", "Subject", "Body"));
            }
        });

        // Assert
        Assert.Null(exception);
    }

    [Fact]
    public async Task FailedEmail_RunsItsOnSendFailedCallback()
    {
        // Arrange
        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("mail server is down"));
        using var dispatcher = CreateDispatcher();
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        _queue.Enqueue(new EmailMessage("racer@example.com", "Subject", "Body", _ =>
        {
            released.TrySetResult();
            return Task.CompletedTask;
        }));
        await released.Task.WaitAsync(Timeout);
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        Assert.True(released.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task SentEmail_DoesNotRunItsOnSendFailedCallback()
    {
        // Arrange
        var sent = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var callbackRan = false;
        _sender.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                sent.TrySetResult();
                return Task.CompletedTask;
            });
        using var dispatcher = CreateDispatcher();
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        _queue.Enqueue(new EmailMessage("racer@example.com", "Subject", "Body", _ =>
        {
            callbackRan = true;
            return Task.CompletedTask;
        }));
        await sent.Task.WaitAsync(Timeout);
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        Assert.False(callbackRan);
    }

    [Fact]
    public async Task FailingOnSendFailedCallback_DoesNotStopTheWorker()
    {
        // Arrange - every send fails and the first callback throws as well
        var secondCallback = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _sender.SendAsync(Arg.Any<EmailMessage>(), Arg.Any<CancellationToken>())
            .ThrowsAsync(new InvalidOperationException("mail server is down"));
        using var dispatcher = CreateDispatcher();
        await dispatcher.StartAsync(CancellationToken.None);

        // Act
        _queue.Enqueue(new EmailMessage("first@example.com", "One", "Body", _ => throw new InvalidOperationException("database down")));
        _queue.Enqueue(new EmailMessage("second@example.com", "Two", "Body", _ =>
        {
            secondCallback.TrySetResult();
            return Task.CompletedTask;
        }));
        await secondCallback.Task.WaitAsync(Timeout);
        await dispatcher.StopAsync(CancellationToken.None);

        // Assert
        Assert.True(secondCallback.Task.IsCompletedSuccessfully);
    }

    [Fact]
    public async Task Enqueue_WhenTheQueueIsFull_RunsTheOnSendFailedCallbackOfTheDroppedEmail()
    {
        // Arrange - fill the queue (no worker reading)
        for (var i = 0; i < 100; i++)
        {
            _queue.Enqueue(new EmailMessage("racer@example.com", "Subject", "Body"));
        }

        var released = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        // Act - this one does not fit
        _queue.Enqueue(new EmailMessage("racer@example.com", "Subject", "Body", _ =>
        {
            released.TrySetResult();
            return Task.CompletedTask;
        }));

        // Assert
        await released.Task.WaitAsync(Timeout);
    }
}
