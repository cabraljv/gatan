#nullable enable
using System.Collections.Generic;
using Camitan.Content;
using Camitan.Game.Rules;
using UnityEngine;

namespace Camitan.Presentation.Audio
{
    /// <summary>Plays cues from a <see cref="SoundTheme"/> through a small voice pool and loops the sea ambience.</summary>
    [DisallowMultipleComponent]
    public sealed class GameAudioPlayer : MonoBehaviour
    {
        private const int Voices = 10;
        private const string AmbienceName = "waves";
        /// <summary>The same cue is not restarted within this time, so skipping events never stacks into noise.</summary>
        private const float RepeatSeconds = 0.05f;

        [SerializeField] private SoundTheme? theme;
        [SerializeField, Range(0f, 1f)] private float effectsVolume = 0.8f;
        [SerializeField, Range(0f, 1f)] private float ambienceVolume = 0.22f;

        private readonly List<AudioSource> voices = new List<AudioSource>();
        private readonly Dictionary<SoundCue, float> lastPlayed = new Dictionary<SoundCue, float>();
        private AudioSource? ambience;
        private int nextVoice;
        private int variant;
        private bool soundEnabled = true;

        public SoundTheme? Theme
        {
            get => theme;
            set => theme = value;
        }

        /// <summary>Master switch from the options screen; turning it off silences what is playing.</summary>
        public bool SoundEnabled
        {
            get => soundEnabled;
            set
            {
                soundEnabled = value;
                if (!value) foreach (var voice in voices) voice.Stop();
                UpdateAmbience();
            }
        }

        private void Start() => UpdateAmbience();

        public void PlayEvent(GameEvent gameEvent, PlayerId listener) => Play(SoundCues.For(gameEvent, listener));

        /// <summary>Plays a cue with a little pitch variation; returns false when it is muted, unknown, or repeated too soon.</summary>
        public bool Play(SoundCue cue)
        {
            if (!soundEnabled || cue == SoundCue.None || theme == null) return false;
            var now = Time.unscaledTime;
            if (lastPlayed.TryGetValue(cue, out var last) && now - last < RepeatSeconds) return false;
            var clips = theme.Clips(SoundCues.ClipName(cue));
            if (clips.Length == 0) return false;
            lastPlayed[cue] = now;
            variant++;
            var voice = NextVoice();
            voice.clip = clips[variant % clips.Length];
            // Melodies keep their pitch; short knocks and pops vary so repeats feel hand-made.
            voice.pitch = voice.clip.length < 0.6f ? 1f + (variant * 37 % 11 - 5) * 0.012f : 1f;
            voice.volume = effectsVolume;
            voice.Play();
            return true;
        }

        private AudioSource NextVoice()
        {
            if (voices.Count < Voices)
            {
                var created = CreateSource();
                voices.Add(created);
                return created;
            }
            nextVoice = (nextVoice + 1) % voices.Count;
            return voices[nextVoice];
        }

        private void UpdateAmbience()
        {
            var clips = theme == null ? System.Array.Empty<AudioClip>() : theme.Clips(AmbienceName);
            if (!soundEnabled || clips.Length == 0)
            {
                if (ambience != null) ambience.Stop();
                return;
            }
            if (ambience == null) ambience = CreateSource();
            ambience.clip = clips[0];
            ambience.loop = true;
            ambience.volume = ambienceVolume;
            if (!ambience.isPlaying) ambience.Play();
        }

        private AudioSource CreateSource()
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            return source;
        }
    }
}
