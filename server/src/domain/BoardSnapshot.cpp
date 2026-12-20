#include "BoardSnapshot.h"

#include <stdexcept>
#include <utility>

namespace MergeTown::Domain
{
    BoardSnapshot::BoardSnapshot(int width, int height, std::vector<CellModel> cells)
        : width_(width),
          height_(height),
          cells_(std::move(cells))
    {
        if (width <= 0)
        {
            throw std::invalid_argument("BoardSnapshot width must be positive");
        }
        if (height <= 0)
        {
            throw std::invalid_argument("BoardSnapshot height must be positive");
        }
        if (cells_.size() != static_cast<std::size_t>(width) * static_cast<std::size_t>(height))
        {
            throw std::invalid_argument("BoardSnapshot cell count does not match width * height");
        }
    }

    bool BoardSnapshot::IsValid(int x, int y) const
    {
        return x >= 0 && x < width_ && y >= 0 && y < height_;
    }

    int BoardSnapshot::IndexOf(int x, int y) const
    {
        return y * width_ + x;
    }

    CellModel BoardSnapshot::GetCellModel(int x, int y) const
    {
        if (!IsValid(x, y))
        {
            throw std::out_of_range("BoardSnapshot cell coordinates out of range");
        }
        return cells_[static_cast<std::size_t>(IndexOf(x, y))];
    }

    bool BoardSnapshot::TryGetCellModel(int x, int y, CellModel& cell) const
    {
        if (!IsValid(x, y))
        {
            cell = CellModel();
            return false;
        }
        cell = cells_[static_cast<std::size_t>(IndexOf(x, y))];
        return true;
    }

    bool BoardSnapshot::operator==(const BoardSnapshot& other) const
    {
        if (width_ != other.width_ || height_ != other.height_)
        {
            return false;
        }
        return cells_ == other.cells_;
    }
}
