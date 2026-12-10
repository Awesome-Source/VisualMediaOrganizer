using System.Net.ServerSentEvents;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Options;
using VisualMediaOrganizer.Application.Jobs;
using VisualMediaOrganizer.Domain.Jobs;
using VisualMediaOrganizer.Infrastructure.Jobs;

namespace VisualMediaOrganizer.Api.Jobs;

/// <summary>
/// Server-Sent Event streams. On connect each stream sends a snapshot of the current state, then every event of the
/// <see cref="JobEventBus"/> (all connected clients get all events), and a "ping" every 20 seconds.
/// Event types: snapshot, progress, finished, ping.
/// </summary>
public sealed class JobEventStreams
{
    private static readonly TimeSpan PingInterval = TimeSpan.FromSeconds(20);

    private readonly JobEventBus _bus;
    private readonly JobQueryService _jobs;
    private readonly JsonSerializerOptions _json;

    public JobEventStreams(JobEventBus bus, JobQueryService jobs, IOptions<Microsoft.AspNetCore.Http.Json.JsonOptions> jsonOptions)
    {
        _bus = bus;
        _jobs = jobs;
        _json = jsonOptions.Value.SerializerOptions;
    }

    /// <summary>The global stream of the background-jobs indicator: all job progress.</summary>
    public async IAsyncEnumerable<SseItem<string>> GlobalAsync([EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = CreateChannel();
        using var subscription = _bus.Subscribe(e => channel.Writer.TryWrite(e));

        yield return Item("snapshot", _jobs.Overview());
        await foreach (var jobEvent in ReadAsync(channel.Reader, cancellationToken))
        {
            switch (jobEvent)
            {
                case null:
                    yield return Item("ping", new { });
                    break;
                case JobProgressEvent progress:
                    yield return Item("progress", progress.Progress);
                    break;
            }
        }
    }

    /// <summary>The progress of one job. A finished job sends its final state ("finished") and the stream ends.</summary>
    public async IAsyncEnumerable<SseItem<string>> JobAsync(int jobId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var channel = CreateChannel();
        using var subscription = _bus.Subscribe(e =>
        {
            if (e is JobProgressEvent progress && progress.Progress.JobId == jobId)
            {
                channel.Writer.TryWrite(e);
            }
        });

        var live = _jobs.LiveProgress(jobId);
        if (live == null)
        {
            yield return Item("finished", JobResponse.From(_jobs.Get(jobId)));
            yield break;
        }

        yield return Item("progress", live);
        await foreach (var jobEvent in ReadAsync(channel.Reader, cancellationToken))
        {
            if (jobEvent is not JobProgressEvent progress)
            {
                yield return Item("ping", new { });
                continue;
            }

            yield return Item("progress", progress.Progress);
            if (progress.Progress.Status != JobStatus.Running)
            {
                yield return Item("finished", JobResponse.From(_jobs.Get(jobId)));
                yield break;
            }
        }
    }

    private SseItem<string> Item(string eventType, object payload)
    {
        return new SseItem<string>(JsonSerializer.Serialize(payload, payload.GetType(), _json), eventType);
    }

    private static Channel<JobEvent> CreateChannel()
    {
        return Channel.CreateBounded<JobEvent>(new BoundedChannelOptions(512)
        {
            FullMode = BoundedChannelFullMode.DropOldest,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    /// <summary>Yields the events of the channel, null when nothing arrived within the ping interval; ends on cancellation.</summary>
    private static async IAsyncEnumerable<JobEvent?> ReadAsync(ChannelReader<JobEvent> reader, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        while (true)
        {
            var outcome = await WaitAsync(reader, cancellationToken);
            if (outcome == WaitOutcome.Closed)
            {
                yield break;
            }

            if (outcome == WaitOutcome.Timeout)
            {
                yield return null;
                continue;
            }

            while (reader.TryRead(out var jobEvent))
            {
                yield return jobEvent;
            }
        }
    }

    private static async Task<WaitOutcome> WaitAsync(ChannelReader<JobEvent> reader, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(PingInterval);
        try
        {
            return await reader.WaitToReadAsync(timeout.Token) ? WaitOutcome.Data : WaitOutcome.Closed;
        }
        catch (OperationCanceledException)
        {
            return cancellationToken.IsCancellationRequested ? WaitOutcome.Closed : WaitOutcome.Timeout;
        }
    }

    private enum WaitOutcome
    {
        Data,
        Timeout,
        Closed
    }
}
