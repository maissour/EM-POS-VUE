using System.Threading.Channels;
using Service.Interface;

namespace Service.Application;

/// <summary>In-memory email queue read by the host's background sender (see Presentation/Email).</summary>
public sealed class EmailQueue : IEmailQueue
{
    private const int Capacity = 500;

    private readonly Channel<EmailMessage> _channel = Channel.CreateBounded<EmailMessage>(
        new BoundedChannelOptions(Capacity)
        {
            FullMode = BoundedChannelFullMode.DropWrite,
            SingleReader = true,
        });

    public bool TryEnqueue(EmailMessage message) => _channel.Writer.TryWrite(message);

    /// <summary>Read side, used by the background sender.</summary>
    public ChannelReader<EmailMessage> Reader => _channel.Reader;
}
