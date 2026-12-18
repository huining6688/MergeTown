using System;

namespace MergeTown.Gameplay.Board.Replay
{
    public enum BoardCommandKind
    {
        Merge = 0,
        Spawn = 1,
        Refill = 2,
    }

    public readonly struct BoardCommand : IEquatable<BoardCommand>
    {
        public readonly BoardCommandKind Kind;
        public readonly int FromX;
        public readonly int FromY;
        public readonly int ToX;
        public readonly int ToY;

        private BoardCommand(BoardCommandKind kind, int fromX, int fromY, int toX, int toY)
        {
            Kind = kind;
            FromX = fromX;
            FromY = fromY;
            ToX = toX;
            ToY = toY;
        }

        public static BoardCommand Merge(int fromX, int fromY, int toX, int toY)
        {
            return new BoardCommand(BoardCommandKind.Merge, fromX, fromY, toX, toY);
        }

        public static BoardCommand Spawn(int X, int Y)
        {
            return new BoardCommand(BoardCommandKind.Spawn, X, Y, -1, -1);
        }

        public static BoardCommand Refill()
        {
            return new BoardCommand(BoardCommandKind.Refill, -1, -1, -1, -1);
        }

        public bool Equals(BoardCommand other)
        {
            return Kind == other.Kind &&
            FromX == other.FromX &&
            FromY == other.FromY &&
            ToX == other.ToX &&
            ToY == other.ToY;
        }

        public override bool Equals(object obj)
        {
            return obj is BoardCommand other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Kind;
                hash = (hash * 397) ^ FromX;
                hash = (hash * 397) ^ FromY;
                hash = (hash * 397) ^ ToX;
                hash = (hash * 397) ^ ToY;
                return hash;
            }
        }

        public override string ToString()
        {
            switch (Kind)
            {
                case BoardCommandKind.Merge:
                    return $"Merge({FromX},{FromY}->{ToX},{ToY})";
                case BoardCommandKind.Spawn:
                    return $"Spawn({FromX},{FromY})";
                default:
                    return "Refill";
            }
        }
    }

    public readonly struct BoardCommandEntry
    {
        public readonly BoardCommand Command;
        public readonly int Frame;
        public readonly double ClockTime;

        public BoardCommandEntry(BoardCommand command, int frame, double clockTime = 0)
        {
            Command = command;
            Frame = frame;
            ClockTime = clockTime;
        }
    }
}