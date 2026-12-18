using System;
using System.Collections.Generic;
using MergeTown.Data.Models;

namespace MergeTown.Gameplay.Board.Replay
{
    public sealed class ReplayRecorder
    {
        private readonly int _seed;
        private readonly BoardSnapshot _initialBoard;
        private readonly List<BoardCommandEntry> _entries=new List<BoardCommandEntry>();

        public ReplayRecorder(int seed,BoardSnapshot initialBoard)
        {
            _seed=seed;
            _initialBoard=initialBoard??throw new ArgumentNullException(nameof(initialBoard));
        }

        public int Count=>_entries.Count;

        public ReplayRecorder Record(BoardCommand command,int frame,double clockTime=0)
        {
            _entries.Add(new BoardCommandEntry(command,frame,clockTime));
            return this;
        }

        public ReplayRecorder RecordMerge(int fromX,int fromY,int toX,int toY,int frame)
        {
            return Record(BoardCommand.Merge(fromX,fromY,toX,toY),frame);
        }

        public ReplayRecorder RecordSpawn(int x,int y,int frame,double clockTime=0)
        {
            return Record(BoardCommand.Spawn(x,y),frame,clockTime);
        }

        public ReplayRecorder RecordRefill(int frame)
        {
            return Record(BoardCommand.Refill(),frame);
        }

        public BoardReplay Build()
        {
            return new BoardReplay(_seed,_initialBoard,_entries);
        }
    }
}
