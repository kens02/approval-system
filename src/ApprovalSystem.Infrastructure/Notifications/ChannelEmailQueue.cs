using System.Threading.Channels;
using ApprovalSystem.Application.Notifications;

namespace ApprovalSystem.Infrastructure.Notifications;

public class ChannelEmailQueue : IEmailQueue
{
    private readonly Channel<EmailMessage> _channel = Channel.CreateUnbounded<EmailMessage>(
        new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });

    public ValueTask EnqueueAsync(EmailMessage message, CancellationToken ct = default)
        => _channel.Writer.WriteAsync(message, ct);

    public IAsyncEnumerable<EmailMessage> ReadAllAsync(CancellationToken ct)
        => _channel.Reader.ReadAllAsync(ct);

    // テスト・グレースフルシャットダウン用
    public int PendingCount => _channel.Reader.Count;
}
