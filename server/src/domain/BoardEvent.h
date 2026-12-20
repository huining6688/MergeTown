#pragma once

#include <utility>
#include <vector>

#include "CellModel.h"

namespace MergeTown::Domain
{
    struct CellChange
    {
        int X = 0;
        int Y = 0;
        CellModel Cell;

        CellChange() = default;

        CellChange(int x, int y, const CellModel& cell)
            : X(x),
              Y(y),
              Cell(cell)
        {
        }
    };

    struct BoardChangedEvent
    {
        std::vector<CellChange> ChangedCells;

        BoardChangedEvent() = default;

        explicit BoardChangedEvent(std::vector<CellChange> changedCells)
            : ChangedCells(std::move(changedCells))
        {
        }
    };
}
