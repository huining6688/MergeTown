using System;
using System.Collections.Generic;
using MergeTown.Data.Models;

namespace MergeTown.Data.Events
{
    public readonly struct CellChange
    {
        public readonly int X;
        public readonly int Y;
        public readonly CellModel Cell;

        public CellChange(int x,int y,CellModel cell)
        {
            X=x;
            Y=y;
            Cell=cell;
        }
    }

    public readonly struct BoardChangedEvent
    {
        public readonly IReadOnlyList<CellChange> ChangedCells;

        public BoardChangedEvent(IReadOnlyList<CellChange> changedCells)
        {
            ChangedCells=changedCells??Array.Empty<CellChange>();
        }
    }
}