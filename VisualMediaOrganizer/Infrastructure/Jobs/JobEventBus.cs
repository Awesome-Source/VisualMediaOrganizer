using Microsoft.Extensions.Logging;

namespace VisualMediaOrganizer.Infrastructure.Jobs;

/// <summary>In-process publish/subscribe of job progress. Every event goes to all subscribers.</summary>
public sealed class JobEventBus
{
    private readonly object _lock = new();
    private readonly List<Action<JobEvent>> _subscribers = [];
    private readonly ILogger<JobEventBus> _logger;

    public JobEventBus(ILogger<JobEventBus> logger)
    {
        _logger = logger;
    }

    public IDisposable Subscribe(Action<JobEvent> handler)
    {
        lock (_lock)
        {
            _subscribers.Add(handler);
        }

        return new Subscription(this, handler);
    }

    public void Publish(JobEvent jobEvent)
    {
        Action<JobEvent>[] subscribers;
        lock (_lock)
        {
            subscribers = _subscribers.ToArray();
        }

        foreach (var subscriber in subscribers)
        {
            try
            {
                subscriber(jobEvent);
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "A job event subscriber failed");
            }
        }
    }

    private void Unsubscribe(Action<JobEvent> handler)
    {
        lock (_lock)
        {
            _subscribers.Remove(handler);
        }
    }

    private sealed class Subscription(JobEventBus bus, Action<JobEvent> handler) : IDisposable
    {
        public void Dispose()
        {
            bus.Unsubscribe(handler);
        }
    }
}
