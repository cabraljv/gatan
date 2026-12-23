# Presentation: audio

`com.camitan.presentation.audio` turns game events and board moments into sound. It knows no other presentation module; the app connects them.

- `SoundCues.For(GameEvent, PlayerId listener)` picks the cue of an event (dice, trade, card, bandit, steal, your turn, win or lose). Building sounds are not in this map: `ActionSequenceView.CuePlayed` triggers them on the exact strike.
- `GameAudioPlayer` plays cues from a `SoundTheme` through ten voices, alternates variants, varies the pitch of short sounds, and drops a cue repeated within 0.05 s so skipping never piles up noise. `SoundEnabled` (options screen) mutes effects and music.
- The music is one calm loop (`music.wav`, 107 s) composed by `art/audio/build_music.py`: electric piano, bass, and kalimba, without any noise source. It replaced a synthesized sea that sounded like hiss. It adds about 1 MB to the download; browsers decode it completely (about 40 MB of memory), so keep it to one loop of this length.
- Clips are synthesized by `art/audio/build_sounds.py` ([ADR 0019](../adr/0019-action-sequences-and-procedural-sound.md)). To add one: add it to `SOUNDS`, run the script, run `Camitan/Content/Rebuild Sound Theme`, add a `SoundCue`.

Tests: `Tests/Editor/SoundCuesTests.cs` (every cue has a clip, listener-dependent cues, mute).
