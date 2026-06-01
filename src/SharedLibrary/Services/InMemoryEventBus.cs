using System.Collections.Concurrent;
using System.Threading.Channels;

namespace SharedLibrary.Services;

/// <summary>
/// Interface for event bus operations supporting pub/sub messaging.
/// </summary>
public interface IEventBus
{
    /// <summary>
    /// Publishes an event to all subscribers of type T.
    /// </summary>
    /// <typeparam name="T">The event type.</typeparam>
    /// <param name="evt">The event to publish.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    Task PublishAsync<T>(T evt, CancellationToken cancellationToken = default) where T : class;

    /// <summary>
    /// Subscribes to events of type T. Returns an async enumerable that yields events as they are published.
    /// </summary>
    /// <typeparam name="T">The event type to subscribe to.</typeparam>
    /// <param name="cancellationToken">Cancellation token to stop receiving events.</param>
    /// <returns>An async enumerable of events.</returns>
    IAsyncEnumerable<T> SubscribeAsync<T>(CancellationToken cancellationToken = default) where T : class;
}

/// <summary>
/// In-memory event bus implementation for development and testing.
/// Uses System.Threading.Channels for efficient async pub/sub.
/// Thread-safe and supports multiple subscribers per event type.
/// </summary>
public class InMemoryEventBus : IEventBus
{
    private readonly ConcurrentDictionary<Type, List<object>> _subscribers = new();
    private readonly object _subscriberLock = new();

    /// <summary>
    /// Publishes an event to all subscribers of type T.
    /// </summary>
    /// <typeparam name="T">The event type.</typeparam>
    /// <param name="evt">The event to publish.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    public async Task PublishAsync<T>(T evt, CancellationToken cancellationToken = default) where T : class
    {
        ArgumentNullException.ThrowIfNull(evt);

        var eventType = typeof(T);

        List<Channel<T>> subscriberChannels;
        lock (_subscriberLock)
        {
            if (!_subscribers.TryGetValue(eventType, out var subscribers))
            {
                // No subscribers for this event type
                return;
            }

            subscriberChannels = subscribers.Cast<Channel<T>>().ToList();
        }

        // Publish to all subscribers
        foreach (var channel in subscriberChannels)
        {
            try
            {
                await channel.Writer.WriteAsync(evt, cancellationToken).ConfigureAwait(false);
            }
            catch (ChannelClosedException)
            {
                // Subscriber has unsubscribed or closed unexpectedly - this is expected
                // during normal subscription lifecycle when consumers cancel their subscriptions
            }
        }
    }

    /// <summary>
    /// Subscribes to events of type T. Returns an async enumerable that yields events as they are published.
    /// The subscription is automatically cleaned up when the enumeration is disposed or cancelled.
    /// </summary>
    /// <typeparam name="T">The event type to subscribe to.</typeparam>
    /// <param name="cancellationToken">Cancellation token to stop receiving events.</param>
    /// <returns>An async enumerable of events.</returns>
    public async IAsyncEnumerable<T> SubscribeAsync<T>(
        [System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default) where T : class
    {
        var eventType = typeof(T);
        var channel = Channel.CreateUnbounded<T>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });

        // Register the channel
        lock (_subscriberLock)
        {
            if (!_subscribers.TryGetValue(eventType, out var subscribers))
            {
                subscribers = [];
                _subscribers[eventType] = subscribers;
            }

            subscribers.Add(channel);
        }

        try
        {
            await foreach (var evt in channel.Reader.ReadAllAsync(cancellationToken).ConfigureAwait(false))
            {
                yield return evt;
            }
        }
        finally
        {
            // Unregister the channel when done
            lock (_subscriberLock)
            {
                if (_subscribers.TryGetValue(eventType, out var subscribers))
                {
                    subscribers.Remove(channel);
                    if (subscribers.Count == 0)
                    {
                        _subscribers.TryRemove(eventType, out _);
                    }
                }
            }

            // Close the channel
            channel.Writer.TryComplete();
        }
    }

    /// <summary>
    /// Gets the count of active subscribers for a specific event type.
    /// Useful for testing and diagnostics.
    /// </summary>
    /// <typeparam name="T">The event type.</typeparam>
    /// <returns>Number of active subscribers.</returns>
    public int GetSubscriberCount<T>() where T : class
    {
        lock (_subscriberLock)
        {
            if (_subscribers.TryGetValue(typeof(T), out var subscribers))
            {
                return subscribers.Count;
            }

            return 0;
        }
    }

    /// <summary>
    /// Gets the total count of all active subscriptions across all event types.
    /// Useful for testing and diagnostics.
    /// </summary>
    /// <returns>Total number of active subscriptions.</returns>
    public int GetTotalSubscriberCount()
    {
        lock (_subscriberLock)
        {
            return _subscribers.Values.Sum(s => s.Count);
        }
    }
}
