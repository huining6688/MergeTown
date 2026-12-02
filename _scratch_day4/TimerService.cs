using System;
using UnityEngine;

namespace MergeTown.Core.Timer
{
    public sealed class TimerService : ITimerService
    {
        private const int DefaultGeneration = 1;

        private readonly TimerHeap _heap = new TimerHeap();
        private readonly Action<Exception> _onCallbackError;

        private double _now;
        private int _nextId = 1;

        public TimerService(Action<Exception> onCallbackError = null)
        {
            _onCallbackError = onCallbackError ?? (ex => Debug.LogException(ex));
        }

        public double Now => _now;
        public int ActiveCount => _heap.Count;

        public TimerHandle Schedule(double delaySeconds, Action onComplete,
                                    TimerFlags flags = TimerFlags.None,
                                    double intervalSeconds = 0)
        {
            if (onComplete == null)
                throw new ArgumentNullException(nameof(onComplete));

            if ((flags & TimerFlags.Repeat) != 0 && intervalSeconds <= 0)
                throw new ArgumentException("Repeat timer requires intervalSeconds > 0.", nameof(intervalSeconds));

            int id = _nextId++;

            _heap.Push(new TimerEntry
            {
                Id = id,
                Generation = DefaultGeneration,
                DueTime = _now + (delaySeconds > 0 ? delaySeconds : 0),
                Interval = intervalSeconds,
                Callback = onComplete,
                Flags = flags,
            });

            return new TimerHandle(id, DefaultGeneration);
        }

        public bool Cancel(TimerHandle handle)
        {
            return handle.IsValid && _heap.Remove(handle.Id);
        }

        public void Tick(double unscaledDelta, double scaledDelta)
        {
            _now += scaledDelta;

            while (!_heap.IsEmpty && _heap.Peek().DueTime <= _now)
            {
                TimerEntry entry = _heap.Pop();

                if ((entry.Flags & TimerFlags.Repeat) != 0 && entry.Interval > 0)
                {
                    entry.DueTime += entry.Interval;
                    _heap.Push(entry);
                }

                try
                {
                    entry.Callback?.Invoke();
                }
                catch (Exception ex)
                {
                    _onCallbackError(ex);
                }
            }
        }

        public void FastForward(double elapsedSeconds)
        {
            if (elapsedSeconds <= 0) return;

            _now += elapsedSeconds;
            Tick(0, 0);
        }
    }
}
