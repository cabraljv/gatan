using System;
using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Newtonsoft.Json.Serialization;

namespace Camitan.Online
{
    // ---- client → server ----

    /// <summary>First message on every connection. The token of an earlier welcome resumes that identity and its match.</summary>
    public sealed class HelloMessage
    {
        public int Protocol { get; set; }
        public string Nickname { get; set; } = string.Empty;
        public string? Token { get; set; }
    }

    public sealed class JoinQueueMessage { }

    public sealed class LeaveQueueMessage { }

    /// <summary>Votes for filling the empty seats with bots right away.</summary>
    public sealed class StartWithBotsMessage
    {
        public bool Enabled { get; set; }
    }

    /// <summary>A decision, tied to the update it was made on so it can never apply to a newer situation.</summary>
    public sealed class SubmitCommandMessage
    {
        public int BasedOn { get; set; }
        public JObject? Command { get; set; }
    }

    public sealed class LeaveMatchMessage { }

    // ---- server → client ----

    public sealed class WelcomeMessage
    {
        public string Token { get; set; } = string.Empty;
        public string Nickname { get; set; } = string.Empty;
        /// <summary>True when a <see cref="MatchStartedMessage"/> for a running match follows.</summary>
        public bool InMatch { get; set; }
    }

    public sealed class QueueStatusMessage
    {
        public string[] Players { get; set; } = Array.Empty<string>();
        public int SeatCount { get; set; }
        /// <summary>How many of the waiting players asked to start with bots.</summary>
        public int BotVotes { get; set; }
        /// <summary>Time until bots take the empty seats, or null while too few people wait.</summary>
        public int? BotsInMilliseconds { get; set; }
    }

    public sealed class SeatDocument
    {
        public int Player { get; set; }
        public string Nickname { get; set; } = string.Empty;
        public bool IsBot { get; set; }
        public bool IsConnected { get; set; }
    }

    /// <summary>The public start of a match, also sent when a player comes back to one.</summary>
    public sealed class MatchStartedMessage
    {
        public string MatchId { get; set; } = string.Empty;
        public int Seat { get; set; }
        public SeatDocument[] Seats { get; set; } = Array.Empty<SeatDocument>();
        public JObject? Board { get; set; }
        public int VictoryPointTarget { get; set; }
        public MatchUpdateMessage? Update { get; set; }
    }

    /// <summary>One accepted command as this seat may see it: what happened, the state after it, and what the seat may do next.</summary>
    public sealed class MatchUpdateMessage
    {
        public int Sequence { get; set; }
        public JObject? View { get; set; }
        public JObject? Legal { get; set; }
        public JArray? Events { get; set; }
        public int RemainingMilliseconds { get; set; }
        public int TotalMilliseconds { get; set; }
    }

    public sealed class SeatsChangedMessage
    {
        public SeatDocument[] Seats { get; set; } = Array.Empty<SeatDocument>();
    }

    public sealed class CommandRejectedMessage
    {
        public int BasedOn { get; set; }
    }

    public sealed class ErrorMessage
    {
        public string Code { get; set; } = string.Empty;
    }

    /// <summary>Codes of <see cref="ErrorMessage"/>. The server closes the connection after each of them.</summary>
    public static class OnlineErrors
    {
        public const string InvalidNickname = "invalid-nickname";
        public const string OutdatedClient = "outdated-client";
        public const string OpenedElsewhere = "opened-elsewhere";
        public const string ServerFull = "server-full";
        public const string BadRequest = "bad-request";
    }

    /// <summary>JSON envelope: every message is one text frame with a "type" next to its fields.</summary>
    public static class MessageCodec
    {
        /// <summary>Raise when messages change incompatibly; the server turns away clients with another version.</summary>
        public const int ProtocolVersion = 1;

        private static readonly Dictionary<string, Type> Types = new Dictionary<string, Type>(StringComparer.Ordinal)
        {
            ["hello"] = typeof(HelloMessage),
            ["queue.join"] = typeof(JoinQueueMessage),
            ["queue.leave"] = typeof(LeaveQueueMessage),
            ["queue.bots"] = typeof(StartWithBotsMessage),
            ["match.command"] = typeof(SubmitCommandMessage),
            ["match.leave"] = typeof(LeaveMatchMessage),
            ["welcome"] = typeof(WelcomeMessage),
            ["queue.status"] = typeof(QueueStatusMessage),
            ["match.started"] = typeof(MatchStartedMessage),
            ["match.update"] = typeof(MatchUpdateMessage),
            ["match.seats"] = typeof(SeatsChangedMessage),
            ["match.rejected"] = typeof(CommandRejectedMessage),
            ["error"] = typeof(ErrorMessage)
        };

        private static readonly Dictionary<Type, string> Names = CreateNames();

        private static readonly JsonSerializer Serializer = JsonSerializer.Create(new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore,
            ContractResolver = new CamelCasePropertyNamesContractResolver(),
            MaxDepth = 16
        });

        public static string Encode(object message)
        {
            if (message == null) throw new ArgumentNullException(nameof(message));
            if (!Names.TryGetValue(message.GetType(), out var name))
                throw new ArgumentException($"'{message.GetType().Name}' is not a protocol message.", nameof(message));
            var json = JObject.FromObject(message, Serializer);
            json.AddFirst(new JProperty("type", name));
            return json.ToString(Formatting.None);
        }

        /// <summary>Decodes a frame; null when it is not a known, well-formed message.</summary>
        public static object? Decode(string text)
        {
            try
            {
                var json = JsonConvert.DeserializeObject<JObject>(text, new JsonSerializerSettings { MaxDepth = 16 });
                if (json == null || !(json["type"] is JValue { Value: string name }) || !Types.TryGetValue(name, out var type)) return null;
                return json.ToObject(type, Serializer);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static Dictionary<Type, string> CreateNames()
        {
            var names = new Dictionary<Type, string>();
            foreach (var pair in Types) names.Add(pair.Value, pair.Key);
            return names;
        }
    }
}
