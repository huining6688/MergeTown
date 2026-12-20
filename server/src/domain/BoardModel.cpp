#include "BoardModel.h"

#include <algorithm>
#include <stdexcept>

namespace MergeTown::Domain
{
    BoardModel::BoardModel(int width, int height)
        : width_(width),
          height_(height)
    {
        if (width <= 0)
        {
            throw std::invalid_argument("BoardModel width must be positive");
        }
        if (height <= 0)
        {
            throw std::invalid_argument("BoardModel height must be positive");
        }
        cells_.resize(static_cast<std::size_t>(width) * static_cast<std::size_t>(height));
    }

    bool BoardModel::IsValid(int x, int y) const
    {
        return x >= 0 && x < width_ && y >= 0 && y < height_;
    }

    int BoardModel::IndexOf(int x, int y) const
    {
        return y * width_ + x;
    }

    CellModel BoardModel::GetCell(int x, int y) const
    {
        if (!IsValid(x, y))
        {
            throw std::out_of_range("BoardModel cell coordinates out of range");
        }
        return cells_[static_cast<std::size_t>(IndexOf(x, y))];
    }

    void BoardModel::SetCell(int x, int y, const CellModel& cell)
    {
        if (!IsValid(x, y))
        {
            throw std::out_of_range("BoardModel cell coordinates out of range");
        }
        cells_[static_cast<std::size_t>(IndexOf(x, y))] = cell;
        isDirty_ = true;
    }

    bool BoardModel::TryGetCell(int x, int y, CellModel& cell) const
    {
        if (!IsValid(x, y))
        {
            cell = CellModel();
            return false;
        }
        cell = cells_[static_cast<std::size_t>(IndexOf(x, y))];
        return true;
    }

    bool BoardModel::TrySetCell(int x, int y, const CellModel& cell)
    {
        if (!IsValid(x, y))
        {
            return false;
        }
        cells_[static_cast<std::size_t>(IndexOf(x, y))] = cell;
        isDirty_ = true;
        return true;
    }

    void BoardModel::Clear()
    {
        std::fill(cells_.begin(), cells_.end(), CellModel());
        isDirty_ = true;
    }

    void BoardModel::MarkClean()
    {
        isDirty_ = false;
    }

    BoardSnapshot BoardModel::CreateSnapshot() const
    {
        return BoardSnapshot(width_, height_, cells_);
    }
}
