using System;
using System.Linq;
using Camitan.Content;
using Camitan.Game.Rules;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Camitan.Presentation.Audio.Tests
{
    public sealed class SoundCuesTests
    {
        private static readonly PlayerId Me = new PlayerId(0);
        private static readonly PlayerId Rival = new PlayerId(1);

        [Test]
        public void EveryCueHasAClipInTheSoundTheme()
        {
            var theme = AssetDatabase.LoadAssetAtPath<SoundTheme>("Packages/com.camitan.content/Themes/GatanSounds.asset");

            foreach (var cue in Enum.GetValues(typeof(SoundCue)).Cast<SoundCue>().Where(cue => cue != SoundCue.None))
                Assert.That(theme.Clips(SoundCues.ClipName(cue)), Is.Not.Empty, cue.ToString());
            Assert.That(theme.Clips("music"), Has.Length.EqualTo(1));
        }

        [Test]
        public void TurnAndVictorySoundsDependOnTheListener()
        {
            Assert.That(SoundCues.For(new TurnEndedEvent(Rival, Me), Me), Is.EqualTo(SoundCue.Turn));
            Assert.That(SoundCues.For(new TurnEndedEvent(Me, Rival), Me), Is.EqualTo(SoundCue.None));
        }

        [Test]
        public void MutedPlayerPlaysNothing()
        {
            var root = new GameObject("Audio Test");
            try
            {
                var player = root.AddComponent<GameAudioPlayer>();
                player.Theme = AssetDatabase.LoadAssetAtPath<SoundTheme>("Packages/com.camitan.content/Themes/GatanSounds.asset");
                Assert.That(player.Play(SoundCue.Click), Is.True);
                player.SoundEnabled = false;
                Assert.That(player.Play(SoundCue.Card), Is.False);
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }
    }
}
