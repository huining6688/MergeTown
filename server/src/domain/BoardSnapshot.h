#pragma once

#include <vector>

#include "CellModel.h"

namespace MergeTown::Domain
{
    class BoardSnapshot
    {
    public:
        BoardSnapshot(int width, int height, std::vector<CellModel> cells);

        int Width() const
        {
            return width_;
        }

        int Height() const
        {
            return height_;
        }

        int CellCount() const
        {
            return static_cast<int>(cells_.size());
        }

        bool IsValid(int x, int y) const;
        int IndexOf(int x, int y) const;

        CellModel GetCellModel(int x, int y) const;
        bool TryGetCellModel(int x, int y, CellModel& cell) const;

        bool operator==(const BoardSnapshot& other) const;

        bool operator!=(const BoardSnapshot& other) const
        {
            return !(*this == other);
        }

    private:
        int width_;
        int height_;
        std::vector<CellModel> cells_;
    };
}
