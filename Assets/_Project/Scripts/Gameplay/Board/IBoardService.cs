using System;
using System.Collections.Generic;
using MergeTown.Data.Events;
using MergeTown.Data.Models;

namespace MergeTown.Gameplay.Board
{
    public interface IBoardService
    {
        int Width{get;}
        int Height{get;}

        CellModel GetCell(int x,int y);
        BoardSnapshot GetSnapshot();

        bool CanMerge(int fromX,int fromY,int toX,int toY);

        bool TryMerge(int fromX,int fromY,int toX ,int toY,out MergeResult result);

        bool TrySpawnFromGenerator(int x,int y);

        bool TryRefill(out int filledCount);
        bool ConsumeItems(IReadOnlyList<ItemStack> items);

        event Action<BoardChangedEvent> Changed;
    }
}