#nullable enable
using System;
using UnityEngine;

namespace Camitan.Content
{
    /// <summary>Maps sound names to interchangeable clips. Built from the Audio folder by <c>SoundThemeBuilder</c>.</summary>
    public sealed class SoundTheme : ScriptableObject
    {
        [SerializeField] private Entry[] entries = Array.Empty<Entry>();

        /// <summary>Clips registered under <paramref name="name"/> (empty when unknown).</summary>
        public AudioClip[] Clips(string name)
        {
            foreach (var entry in entries)
                if (entry.name == name) return entry.clips;
            return Array.Empty<AudioClip>();
        }

        public void SetEntries(Entry[] value) => entries = value ?? throw new ArgumentNullException(nameof(value));

        [Serializable]
        public struct Entry
        {
            public string name;
            public AudioClip[] clips;
        }
    }
}
