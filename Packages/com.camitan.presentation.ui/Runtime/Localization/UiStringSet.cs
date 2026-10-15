#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;

namespace Camitan.Presentation.UI
{
    /// <summary>One feature's default EN and PT-BR strings for the "Camitan UI" localization table.</summary>
    public sealed class UiStringSet
    {
        public UiStringSet(string name, IReadOnlyDictionary<string, string> english, IReadOnlyDictionary<string, string> portuguese)
        {
            Name = name ?? throw new ArgumentNullException(nameof(name));
            English = english ?? throw new ArgumentNullException(nameof(english));
            Portuguese = portuguese ?? throw new ArgumentNullException(nameof(portuguese));
        }

        public string Name { get; }
        public IReadOnlyDictionary<string, string> English { get; }
        public IReadOnlyDictionary<string, string> Portuguese { get; }
    }

    /// <summary>
    /// Every UI string set. The editor bootstrapper installs the merged sets into the "Camitan UI" table.
    /// Add one line here per feature set; keys must be unique across sets.
    /// </summary>
    public static class UiStringCatalog
    {
        public const string TableName = "Camitan UI";

        public static IReadOnlyList<UiStringSet> Sets => new[]
        {
            CommonStrings.Set,
            HudStrings.Set,
            MenuStrings.Set
        };

        public static IReadOnlyDictionary<string, string> MergedEnglish() => Merge(set => set.English);

        public static IReadOnlyDictionary<string, string> MergedPortuguese() => Merge(set => set.Portuguese);

        private static IReadOnlyDictionary<string, string> Merge(Func<UiStringSet, IReadOnlyDictionary<string, string>> select)
        {
            var merged = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var set in Sets)
            foreach (var pair in select(set))
            {
                if (merged.ContainsKey(pair.Key))
                    throw new InvalidOperationException($"Duplicate UI string key '{pair.Key}' in set '{set.Name}'.");
                merged.Add(pair.Key, pair.Value);
            }
            return merged;
        }

        /// <summary>Keys present in one locale but missing in the other, for parity tests.</summary>
        public static IReadOnlyList<string> MissingTranslations()
        {
            var english = MergedEnglish();
            var portuguese = MergedPortuguese();
            return english.Keys.Except(portuguese.Keys).Concat(portuguese.Keys.Except(english.Keys))
                .OrderBy(key => key, StringComparer.Ordinal).ToArray();
        }
    }
}
