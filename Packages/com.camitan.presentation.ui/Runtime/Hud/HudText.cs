#nullable enable
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Camitan.Presentation.UI
{
    /// <summary>
    /// A localizable text: a string-table key plus format arguments. Arguments may be literals (numbers, strings),
    /// nested <see cref="HudText"/> values (player names, resources, cards), or lists of them (joined with ", ").
    /// Keeping text structured lets the HUD re-resolve every line, including the log, when the locale changes.
    /// </summary>
    public sealed class HudText
    {
        public HudText(string key, params object[] arguments)
        {
            Key = key ?? throw new ArgumentNullException(nameof(key));
            Arguments = Array.AsReadOnly(arguments ?? Array.Empty<object>());
        }

        public string Key { get; }
        public IReadOnlyList<object> Arguments { get; }

        /// <summary>Resolves the text with <paramref name="lookup"/> (key → localized format string).</summary>
        public string Resolve(Func<string, string> lookup)
        {
            if (lookup == null) throw new ArgumentNullException(nameof(lookup));
            var format = lookup(Key);
            if (Arguments.Count == 0) return format;
            return string.Format(CultureInfo.CurrentCulture, format, ResolveArguments(lookup));
        }

        /// <summary>Resolves only the arguments, for binding the top-level key through a LocalizedString.</summary>
        public object[] ResolveArguments(Func<string, string> lookup) =>
            Arguments.Select(argument => ResolveArgument(argument, lookup)).ToArray();

        private static object ResolveArgument(object argument, Func<string, string> lookup)
        {
            switch (argument)
            {
                case HudText text: return text.Resolve(lookup);
                case IEnumerable<HudText> list: return string.Join(", ", list.Select(item => item.Resolve(lookup)));
                default: return argument;
            }
        }

        public override string ToString() => Key;
    }
}
