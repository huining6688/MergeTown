using System;
using MergeTown.Config;
using PlasticGui.WorkspaceWindow;

namespace MergeTown.Gameplay.Board
{
    public static class MergeRule
    {
        public static bool CanMerge(ItemConfig a,ItemConfig b)
        {
            if(a==null||b==null)return false;
            if(a.Id!=b.Id)return false;
            if(a.Level!=b.Level)return false;
            if(a.NextId<=0)return false;
            if(a.NextCount<=0)return false;
            return true;
        }

        public static int GetResultId(ItemConfig a)
        {
            if(a==null)throw new ArgumentNullException(nameof(a));
            return a.NextId;
        }

        public static int GetResultCount(ItemConfig a)
        {
            if(a==null)throw new ArgumentNullException(nameof(a));
            return a.NextCount;
        }
    }

}