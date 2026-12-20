#pragma once

namespace MergeTown::Domain
{
    enum class CellState
    {
        Empty = 0,
        Occupied = 1,
        Locked = 2,
        Generator = 3,
    };

    struct CellModel
    {
        int ItemId = 0;
        int Level = 0;
        CellState State = CellState::Empty;
        double GeneratorReadyAt = 0.0;

        CellModel() = default;

        CellModel(int itemId, int level, CellState state, double generatorReadyAt = 0.0)
            : ItemId(itemId),
              Level(level),
              State(state),
              GeneratorReadyAt(generatorReadyAt)
        {
        }

        static CellModel Empty()
        {
            return CellModel();
        }

        bool IsEmpty() const
        {
            return State == CellState::Empty;
        }

        bool operator==(const CellModel& other) const
        {
            return ItemId == other.ItemId &&
                   Level == other.Level &&
                   State == other.State &&
                   GeneratorReadyAt == other.GeneratorReadyAt;
        }

        bool operator!=(const CellModel& other) const
        {
            return !(*this == other);
        }
    };
}
