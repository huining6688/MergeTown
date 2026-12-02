using System;

namespace MergeTown.Core.Timer
{
    public readonly struct TimerHandle : IEquatable<TimerHandle>
    {
        public readonly int Id;
        public readonly int Generation;

        public TimerHandle(int id, int generation)
        {
            Id = id;
            Generation = generation;
        }

        public bool IsValid => Id > 0;

        public bool Equals(TimerHandle other) => Id == other.Id && Generation == other.Generation;

        public override bool Equals(object obj) => obj is TimerHandle other && Equals(other);

        public override int GetHashCode() => (Id * 397) ^ Generation;

        public override string ToString() => $"TimerHandle(Id={Id}, Gen={Generation})";
    }
}
