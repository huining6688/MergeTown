using System;
using System.Collections.Generic;
using MergeTown.Data.Models;


namespace MergeTown.Gameplay.Board.Replay
{
    public sealed class BoardReplay
    {
       private readonly BoardCommandEntry[] _entries;
       public  int Seed{get;}
       public BoardSnapshot InitialBoard{get;}
       public int Width=>InitialBoard.Width;
       public int Height=>InitialBoard.Height;
       public BoardCommandEntry[] Entries=>_entries;
       public int Count=>_entries.Length;

       public BoardReplay(int seed,BoardSnapshot initialBoard,IReadOnlyList<BoardCommandEntry> entries)
        {
            Seed=seed;
            InitialBoard=initialBoard??throw new ArgumentNullException(nameof(initialBoard));
            if(entries==null)throw new ArgumentNullException(nameof(entries));
            _entries=new BoardCommandEntry[entries.Count];
            for(int i=0;i<entries.Count;i++)
            {
                _entries[i]=entries[i];
            }
        }
    }
}

