#nullable enable
using System;
using System.Collections.Generic;
using Camitan.Game.Rules;
using UnityEngine;

namespace Camitan.Presentation.Board
{
    /// <summary>Serializes game events for presentation consumers and exposes 1x, 2x and skip controls.</summary>
    [DisallowMultipleComponent]
    public sealed class BoardEventAnimationQueue : MonoBehaviour
    {
        [SerializeField, Min(0.01f)] private float eventDurationSeconds = 0.55f;

        private readonly Queue<GameEvent> pendingEvents = new Queue<GameEvent>();
        private GameEvent? currentEvent;
        private float remainingSeconds;
        private float currentDurationSeconds;
        private float diceEventDurationSeconds = 1.2f;
        private float playbackSpeed = 1f;

        public event Action<GameEvent>? AnimationStarted;
        public event Action<GameEvent>? AnimationCompleted;

        /// <summary>Optional length in seconds for events with their own sequence; shorter results keep the default duration.</summary>
        public Func<GameEvent, float>? SequenceDuration { get; set; }

        public int PendingCount => pendingEvents.Count;
        public GameEvent? CurrentEvent => currentEvent;
        public bool IsAnimating => currentEvent != null;
        public bool IsPaused { get; set; }
        public bool IsSuspended { get; set; }
        public float PlaybackSpeed => playbackSpeed;
        public float EventDurationSeconds
        {
            get => eventDurationSeconds;
            set => eventDurationSeconds = Mathf.Max(0.01f, value);
        }

        /// <summary>Minimum length of a dice roll; the dice view stretches it to its longest throw.</summary>
        public float DiceEventDurationSeconds
        {
            get => diceEventDurationSeconds;
            set => diceEventDurationSeconds = Mathf.Max(0.01f, value);
        }

        /// <summary>Speed-scaled seconds the current event has played; presentation samples its animation here.</summary>
        public float CurrentEventElapsedSeconds => currentEvent == null ? 0f : currentDurationSeconds - remainingSeconds;

        private void Update() => Advance(Time.unscaledDeltaTime);

        public void EnqueueEvents(IReadOnlyList<GameEvent> events)
        {
            if (events == null) throw new ArgumentNullException(nameof(events));
            for (var i = 0; i < events.Count; i++)
            {
                if (events[i] == null) throw new ArgumentException("The event batch cannot contain null entries.", nameof(events));
                pendingEvents.Enqueue(events[i]);
            }
        }

        public void SetSpeed(float speed)
        {
            if (speed != 1f && speed != 2f)
                throw new ArgumentOutOfRangeException(nameof(speed), "Supported playback speeds are 1x and 2x.");
            playbackSpeed = speed;
        }

        public void Advance(float unscaledSeconds)
        {
            if (unscaledSeconds < 0f) throw new ArgumentOutOfRangeException(nameof(unscaledSeconds));
            if (IsPaused || IsSuspended) return;
            var scaledSeconds = unscaledSeconds * playbackSpeed;
            while (scaledSeconds > 0f)
            {
                if (currentEvent == null && !BeginNextEvent()) return;
                if (scaledSeconds < remainingSeconds)
                {
                    remainingSeconds -= scaledSeconds;
                    return;
                }

                scaledSeconds -= remainingSeconds;
                CompleteCurrentEvent();
            }
        }

        /// <summary>Completes only the event on screen; the rest of the queue plays on.</summary>
        public void SkipCurrent() => CompleteCurrentEvent();

        /// <summary>Completes the current and all queued events immediately, preserving event order.</summary>
        public void SkipAll()
        {
            while (currentEvent != null || pendingEvents.Count > 0)
            {
                if (currentEvent == null) BeginNextEvent();
                CompleteCurrentEvent();
            }
        }

        public void Clear()
        {
            pendingEvents.Clear();
            currentEvent = null;
            remainingSeconds = 0f;
        }

        private bool BeginNextEvent()
        {
            if (pendingEvents.Count == 0) return false;
            currentEvent = pendingEvents.Dequeue();
            remainingSeconds = currentEvent is DiceRolledEvent
                ? Mathf.Max(diceEventDurationSeconds, eventDurationSeconds)
                : Mathf.Max(eventDurationSeconds, SequenceDuration?.Invoke(currentEvent) ?? 0f);
            currentDurationSeconds = remainingSeconds;
            AnimationStarted?.Invoke(currentEvent);
            return true;
        }

        private void CompleteCurrentEvent()
        {
            if (currentEvent == null) return;
            var completed = currentEvent;
            currentEvent = null;
            remainingSeconds = 0f;
            AnimationCompleted?.Invoke(completed);
        }
    }
}
