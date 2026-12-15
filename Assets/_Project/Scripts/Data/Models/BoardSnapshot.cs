using System;

namespace MergeTown.Data.Models
{
    public sealed class BoardSnapshot:IEquatable<BoardSnapshot>
    {
        private readonly CellModel[] _cells;

        public int Width;
        public int Height;

        public int CellCount=>_cells.Length;

        public bool IsDirty;

        internal BoardSnapshot(int x,int y,CellModel[] cells)
        {
            Width=x;
            Height=y;
            _cells=cells;
        }

        public bool IsValid(int x,int y)
        {
            return x>=0 && x<Width && y>=0 && y<Height;
        }

        public int IndexOf(int x,int y)=>y*Width+x;
        
        public CellModel GetCellModel(int x,int y)
        {
            if(!IsValid(x,y)) throw new ArgumentOutOfRangeException(nameof(x),$"坐标越界：（{x},{y}）");

            return _cells[IndexOf(x,y)];
        }

        public bool TryGetCellModel(int x,int y,out CellModel cell)
        {
             if(!IsValid(x,y))
            {
                cell=default;
                return false;
            }
            cell=_cells[IndexOf(x,y)];
            return true;
        }

        public bool Equals(BoardSnapshot other)
        {
            if(ReferenceEquals(other,null))return false;

            if(Width!=other.Width||Height!=other.Height) return false;

            for(int i=0;i<_cells.Length;i++)
            {
                if(!_cells[i].Equals(other._cells[i]))return false;
            }     
            
            return true;
       }

        public override bool Equals(object obj)=>obj is BoardSnapshot other&&Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = Width;
                hash = (hash * 397) ^ Height;
                for (int i = 0; i < _cells.Length; i++)
                {
                    hash = (hash * 397) ^ _cells[i].GetHashCode();
                }
                return hash;
            }
        }

    }
}