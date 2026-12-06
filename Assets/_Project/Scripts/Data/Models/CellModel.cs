using System;

namespace MergeTown.Data.Models
{
    public enum CellState
    {
        Empty=0,
        Occupied=1,
        Locked=2,
        Generator=3,
    }

    public struct CellModel :IEquatable<CellModel>
    {
        public int ItemId;
        public int Level;
        public CellState State;
        public double GeneratorReadyAt;
        public static CellModel Empty=>default;
        public bool IsEmpty=>State == CellState.Empty;

        public CellModel(int itemId,int level,CellState state,double generatorReadyAt=0)
        {
            ItemId=itemId;
            Level=level;
            State=state;
            GeneratorReadyAt=generatorReadyAt;
        }

        public bool Equals(CellModel other)
        {
            return ItemId==other.ItemId&&
                Level==other.Level&&
                State==other.State&&
                GeneratorReadyAt.Equals(other.GeneratorReadyAt);
        }

        public override bool Equals(object obj)=>
            obj is CellModel other&&Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash=ItemId;
                hash=(hash*397)^Level;
                hash=(hash*397)^(int)State;
                hash=(hash*397)^GeneratorReadyAt.GetHashCode();
                return hash;
            }
        }
        
    }
}