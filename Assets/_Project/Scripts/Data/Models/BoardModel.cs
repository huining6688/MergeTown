using System;
using System.Linq;
using System.Runtime.CompilerServices;
using Codice.CM.Common;

namespace MergeTown.Data.Models
{
    public sealed class BoardModel
    {
        private readonly CellModel[] _cells;

        public int Width{get;}
        public int Height{get;}
        public int CellCount=>_cells.Count();

        public bool IsDirty{get;private set;}

        public BoardModel(int width,int height)
        {
            if(width<=0)throw new ArgumentOutOfRangeException(nameof(width));
            if(height<=0)throw new ArgumentOutOfRangeException(nameof(height));
            Width=width;
            Height=height;

            _cells=new CellModel[Width*Height];
        }

        public bool IsValid(int w,int h)
        {
            return w>=0 && w<Width && h>=0 && h<Height;
        }

        public int IndexOf(int x,int y)=>y*Width+x;

        public CellModel GetCell(int x,int y)
        {
            if(!IsValid(x,y))
            {
                throw new ArgumentOutOfRangeException($"坐标越界：（{x},{y}）");
            }   

            return _cells[IndexOf(x,y)];
        }

        public void SetCell(int x,int y, CellModel cell)
        {
            if(!IsValid(x,y))
            {
                throw new ArgumentOutOfRangeException($"坐标越界：（{x},{y}）");
            }   

            _cells[IndexOf(x,y)]=cell;
            IsDirty=true;
        }

        public bool TryGetCell(int x,int y,out CellModel cell)
        {
            if(!IsValid(x,y))
            {
                cell=default;
                return false;
            }   

            cell=_cells[IndexOf(x,y)];
            return true;
        }

        public bool TrySetCell(int x,int y,CellModel cell)
        {
            if(!IsValid(x,y)) return false;

            _cells[IndexOf(x,y)]=cell;
            IsDirty=true;
            return true;
        }

        public void Clear()
        {
            Array.Clear(_cells,0,_cells.Length);
            IsDirty=true;
        }

        public void MarkClean()
        {
            IsDirty=false;
        }

        public BoardSnapshot CreateSnapshot()
        {
            return new BoardSnapshot(Width,Height,(CellModel[])_cells.Clone());
        }
    }
}