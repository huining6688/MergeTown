using System;
using System.Collections.Generic;
using MergeTown.Config;
using MergeTown.Data.Events;
using MergeTown.Data.Models;

namespace MergeTown.Gameplay.Board
{
    public sealed class BoardService:IBoardService
    {
        private readonly BoardModel _model;
        private readonly Func<int,ItemConfig> _getConfig;

        public event Action<BoardChangedEvent> Changed;

        public int Width=>_model.Width;

        public int Height=>_model.Height;

        public BoardService(BoardModel model,Func<int,ItemConfig> configLookup)
        {
            _model=model??throw new ArgumentNullException(nameof(model));
            _getConfig=configLookup??throw new ArgumentException(nameof(configLookup));
        }

        public CellModel GetCell(int x,int y)=>_model.GetCell(x,y);
        public BoardSnapshot GetSnapshot()=>_model.CreateSnapshot();

        private MergeErrorCode CheckMerge(int fromX,int fromY,int toX,int toY,out CellModel from,out CellModel to,
            out ItemConfig fromConfig,out ItemConfig resultConfig)
        {
            from=default;
            to=default;
            fromConfig=null;
            resultConfig=null;
            if(!_model.IsValid(fromX,fromY)||!_model.IsValid(toX,toY))
            {
                return MergeErrorCode.OutOfRange;
            }

            from=_model.GetCell(fromX,fromY);
            to=_model.GetCell(toX,toY);

            if(from.State!=CellState.Occupied||to.State!=CellState.Occupied)
            {
                return MergeErrorCode.EmptyCell;
            }

            int distance=Math.Abs(fromX-toX)+Math.Abs(fromY-toY);

            if(distance!=1)
            {
                return MergeErrorCode.NotAdjacent;
            }

            fromConfig=_getConfig(from.ItemId);
            ItemConfig toConfig=_getConfig(to.ItemId);

            if(fromConfig==null||toConfig==null)
            {
                return MergeErrorCode.ConfigMissing;
            }

            if(!MergeRule.CanMerge(fromConfig,toConfig))
            {
                return MergeErrorCode.NotMergeable;
            }

            resultConfig=_getConfig(fromConfig.NextId);
            if(resultConfig==null)
            {
                return MergeErrorCode.ResultConfigMissing;
            }
            return MergeErrorCode.None;
        }
        public bool CanMerge(int fromX,int fromY,int toX,int toY)
        {
            return CheckMerge(fromX,fromY,toX,toY,out _,out _,out _,out _)==MergeErrorCode.None;
        }

        public bool TryMerge(int fromX,int fromY,int toX,int toY,out MergeResult result)
        {
            MergeErrorCode error=CheckMerge(fromX,fromY,toX,toY,out _,out _,out ItemConfig fromConfig,out ItemConfig resultConfig);

            if(error!=MergeErrorCode.None)
            {
                result=MergeResult.Fail(error);
                return false;
            }
            CellModel empty=CellModel.Empty;
            var merged=new CellModel(resultConfig.Id,resultConfig.Level,CellState.Occupied);

            _model.SetCell(fromX,fromY,empty);
            _model.SetCell(toX,toY,merged);

            var changes=new []
            {
                new CellChange(fromX,fromY,empty),
                new CellChange(toX,toY,merged),
            };
            
            Changed?.Invoke( new BoardChangedEvent(changes));
            
            result=MergeResult.Ok(resultConfig.Id,fromConfig.NextCount);
            return true;
        }

        public bool TrySpawnFromGenerator(int x,int y)
        {
            return false;
        }

        public bool ConsumeItems(IReadOnlyList<ItemStack> items)
        {
            return false;
        }
    }
}