using System.IO.Compression;
using System.Net;
using System.Text;
using Camitan.Online;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;
using NUnit.Framework;

namespace Camitan.Server.Tests;

/// <summary>The real server over real sockets.</summary>
public sealed class ServerAppTests
{
    [Test]
    public async Task ServesTheWebPlayerAndAMatchOnOneAddress()
    {
        var root = Directory.CreateTempSubdirectory("gatan-web");
        try
        {
            Directory.CreateDirectory(Path.Combine(root.FullName, "Build"));
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "index.html"), "<p>gatan</p>");
            await using (var file = new GZipStream(File.Create(Path.Combine(root.FullName, "Build", "abc.wasm.gz")), CompressionLevel.Fastest))
                file.Write("wasm"u8);
            await File.WriteAllTextAsync(Path.Combine(root.FullName, "Build", "table.bundle"), "bundle");

            await using var app = ServerApp.Create(["--Urls", "http://127.0.0.1:0", "--WebPlayer", root.FullName]);
            await app.StartAsync();
            var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
            using var http = new HttpClient(new HttpClientHandler { AutomaticDecompression = DecompressionMethods.GZip }) { BaseAddress = new Uri(address) };

            var page = await http.GetAsync("/");
            Assert.That(await page.Content.ReadAsStringAsync(), Does.Contain("gatan"));
            Assert.That(page.Headers.CacheControl!.NoCache, Is.True);
            var wasm = await http.GetAsync("/Build/abc.wasm.gz");
            Assert.That(wasm.Content.Headers.ContentType!.MediaType, Is.EqualTo("application/wasm"));
            Assert.That(await wasm.Content.ReadAsStringAsync(), Is.EqualTo("wasm"), "The browser must be told the file is gzipped.");
            Assert.That(wasm.Headers.CacheControl!.MaxAge, Is.GreaterThan(TimeSpan.FromDays(300)));
            Assert.That((await http.GetAsync("/Build/table.bundle")).StatusCode, Is.EqualTo(HttpStatusCode.OK));
            Assert.That((await http.GetAsync("/ws")).StatusCode, Is.EqualTo(HttpStatusCode.BadRequest));

            var socket = new Uri(address.Replace("http://", "ws://") + "/ws");
            using var bia = new OnlineClient(() => OnlineTransport.Open(socket));
            using var leo = new OnlineClient(() => OnlineTransport.Open(socket));
            foreach (var (client, name) in new[] { (bia, "Bia"), (leo, "Leo") })
            {
                client.Connect(name);
                client.JoinQueue();
            }
            await Until(() => bia.Queue?.Players.Count == 2 && leo.Queue?.Players.Count == 2, bia, leo);
            Assert.That(await http.GetStringAsync("/healthz"), Does.Contain("\"queued\":2"));
            bia.StartWithBots(true);
            leo.StartWithBots(true);
            await Until(() => bia.Match != null && leo.Match != null, bia, leo);
            Assert.That(bia.Match!.MatchId, Is.EqualTo(leo.Match!.MatchId));

            using var flood = OnlineTransport.Open(socket);
            await Until(() => flood.State == TransportState.Open, bia, leo);
            flood.Send(MessageCodec.Encode(new HelloMessage { Protocol = MessageCodec.ProtocolVersion, Nickname = new string('x', 9000) }));
            await Until(() => flood.State == TransportState.Closed, bia, leo);
            await app.StopAsync();
        }
        finally
        {
            root.Delete(true);
        }
    }

    private static async Task Until(Func<bool> condition, params OnlineClient[] clients)
    {
        var deadline = DateTime.UtcNow.AddSeconds(20);
        while (!condition())
        {
            Assert.That(DateTime.UtcNow, Is.LessThan(deadline), "Timed out.");
            foreach (var client in clients) client.Poll(0.02f);
            await Task.Delay(20);
        }
    }
}
