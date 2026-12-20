#pragma once

#include <vector>

#include "BoardSnapshot.h"
#include "CellModel.h"

namespace MergeTown::Domain
{
    class BoardModel
    {
    public:
        BoardModel(int width, int height);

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

        bool IsDirty() const
        {
            return isDirty_;
        }

        bool IsValid(int x, int y) const;
        int IndexOf(int x, int y) const;

        CellModel GetCell(int x, int y) const;
        void SetCell(int x, int y, const CellModel& cell);
        bool TryGetCell(int x, int y, CellModel& cell) const;
        bool TrySetCell(int x, int y, const CellModel& cell);

        void Clear();
        void MarkClean();

        BoardSnapshot CreateSnapshot() const;

    private:
        int width_;
        int height_;
        std::vector<CellModel> cells_;
        bool isDirty_ = false;
    };
}
