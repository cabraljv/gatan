namespace Camitan.Server;

/// <summary>Composition root of the server: the game loop, the WebSocket endpoint, and the web player's files.</summary>
public static class ServerApp
{
    public static void Main(string[] args) => Create(args).Run();

    public static WebApplication Create(string[] args)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = args,
            // Settings live next to the program, wherever it is started from.
            ContentRootPath = AppContext.BaseDirectory
        });
        builder.Services.AddSingleton(builder.Configuration.GetSection(ServerOptions.Section).Get<ServerOptions>() ?? new ServerOptions());
        builder.Services.AddSingleton<GameServer>();
        builder.Services.AddSingleton<GameLoop>();
        builder.Services.AddHostedService(services => services.GetRequiredService<GameLoop>());

        var app = builder.Build();
        app.UseWebSockets(new WebSocketOptions { KeepAliveInterval = TimeSpan.FromSeconds(15), KeepAliveTimeout = TimeSpan.FromSeconds(15) });
        app.MapGet("/healthz", (GameServer server) => Results.Json(new
        {
            status = "ok",
            players = server.ConnectedPlayers,
            queued = server.QueuedPlayers,
            matches = server.RunningMatches
        }));
        app.Map("/ws", async (HttpContext context, GameLoop loop, IHostApplicationLifetime lifetime) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
            {
                context.Response.StatusCode = StatusCodes.Status400BadRequest;
                return;
            }
            using var socket = await context.WebSockets.AcceptWebSocketAsync();
            using var ended = CancellationTokenSource.CreateLinkedTokenSource(context.RequestAborted, lifetime.ApplicationStopping);
            await new WebSocketConnection(socket).RunAsync(loop, ended.Token);
        });
        if (FindWebPlayer(app.Configuration["WebPlayer"]) is { } folder) app.UseWebPlayer(folder);
        else app.Logger.LogWarning("No web player found; only the game server is running.");
        return app;
    }

    /// <summary>A relative folder is looked up from where the server was started, then next to the program.</summary>
    private static string? FindWebPlayer(string? folder) => string.IsNullOrEmpty(folder)
        ? null
        : new[] { Path.GetFullPath(folder), Path.GetFullPath(folder, AppContext.BaseDirectory) }.FirstOrDefault(Directory.Exists);
}
