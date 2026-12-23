using System.Diagnostics;
using System.Threading.Channels;

namespace Camitan.Server;

/// <summary>Runs <see cref="GameServer"/> on a single task: connections post their input, and time advances ten times a second.</summary>
public sealed class GameLoop(GameServer server, ILogger<GameLoop> logger) : BackgroundService
{
    private static readonly TimeSpan TickLength = TimeSpan.FromMilliseconds(100);
    private readonly Channel<Action<GameServer>> _inputs = Channel.CreateUnbounded<Action<GameServer>>(new UnboundedChannelOptions { SingleReader = true });

    public void Post(Action<GameServer> input) => _inputs.Writer.TryWrite(input);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TickLength);
        var tick = timer.WaitForNextTickAsync(stoppingToken).AsTask();
        var last = Stopwatch.GetTimestamp();
        var input = _inputs.Reader.WaitToReadAsync(stoppingToken).AsTask();
        while (!stoppingToken.IsCancellationRequested)
        {
            await Task.WhenAny(tick, input);
            if (input.IsCompleted)
            {
                while (_inputs.Reader.TryRead(out var action)) Run(action);
                input = _inputs.Reader.WaitToReadAsync(stoppingToken).AsTask();
            }
            if (!tick.IsCompleted) continue;
            if (!await tick) return;
            var now = Stopwatch.GetTimestamp();
            var elapsed = Stopwatch.GetElapsedTime(last, now);
            last = now;
            Run(game => game.Tick(elapsed));
            tick = timer.WaitForNextTickAsync(stoppingToken).AsTask();
        }
    }

    private void Run(Action<GameServer> action)
    {
        try
        {
            action(server);
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "A server input failed.");
        }
    }
}
