using System;
using System.Collections.Generic;
using JetBrains.Annotations;
using MergeTown.Config;
using MergeTown.Data.Events;
using MergeTown.Data.Models;
using UnityEditorInternal;

namespace MergeTown.Gameplay.Board
{
    public sealed class BoardService : IBoardService
    {
        private static readonly int[] NeighborDx = { 1, 0, -1, 0 };
        private static readonly int[] NeighborDy = { 0, 1, 0, -1 };

        private readonly BoardModel _model;
        private readonly Func<int, ItemConfig> _getConfig;
        private readonly Func<int, GeneratorConfig> _getGeneratorConfig;
        private readonly IClock _clock;
        private readonly BufferedRandom _random;
        private readonly BoardStateMachine _stateMachine;
        private readonly Dictionary<int, GeneratorModel> _generators =
            new Dictionary<int, GeneratorModel>();
        private readonly RefillConfig _refillConfig;

        public event   Action<BoardChangedEvent> Changed;

        public BoardService(BoardModel model,
                            Func<int, ItemConfig> configLookup,
                            Func<int, GeneratorConfig> generatorConfigLookup = null,
                            IClock clock = null,
                            BufferedRandom random = null,
                            BoardStateMachine stateMachine=null,
                            RefillConfig refillConfig=null
                            )
        {
            _model = model ?? throw new ArgumentNullException(nameof(model));
            _getConfig = configLookup ?? throw new ArgumentNullException(nameof(configLookup));
            _getGeneratorConfig = generatorConfigLookup;
            _clock = clock ?? new SystemClock();
            _random = random ?? new BufferedRandom(Environment.TickCount);
            _stateMachine=stateMachine??new BoardStateMachine();
            _refillConfig=refillConfig;
        }

        public int Width => _model.Width;
        public int Height => _model.Height;

        public CellModel GetCell(int x, int y) => _model.GetCell(x, y);
        public BoardSnapshot GetSnapshot() => _model.CreateSnapshot();

        public bool CanMerge(int fromX, int fromY, int toX, int toY)
        {
            if(!_stateMachine.CanMerge) return false;
            return CheckMerge(fromX, fromY, toX, toY,
                out _, out _, out _, out _) == MergeErrorCode.None;
        }

        public bool TryMerge(int fromX, int fromY, int toX, int toY, out MergeResult result)
        {
            if(!_stateMachine.CanMerge)
            {
                result=MergeResult.Fail(MergeErrorCode.Busy);
                return false;
            }

            MergeErrorCode error = CheckMerge(fromX, fromY, toX, toY,
                out _, out _, out ItemConfig fromConfig, out ItemConfig resultConfig);

            if (error != MergeErrorCode.None)
            {
                result = MergeResult.Fail(error);
                return false;
            }

            CellModel empty = CellModel.Empty;
            var merged = new CellModel(resultConfig.Id, resultConfig.Level, CellState.Occupied);

            _model.SetCell(fromX, fromY, empty);
            _model.SetCell(toX, toY, merged);

            _stateMachine.EnterResolving();  

            var changes = new[]
            {
                new CellChange(fromX, fromY, empty),
                new CellChange(toX, toY, merged),
            };
            Changed?.Invoke(new BoardChangedEvent(changes));

            result = MergeResult.Ok(resultConfig.Id, fromConfig.NextCount);
            return true;
        }

        public bool TrySpawnFromGenerator(int x, int y)
        {
            if(!_stateMachine.CanSpawn)return false;
            if (_getGeneratorConfig == null) return false;
            if (!_model.TryGetCell(x, y, out CellModel generatorCell)) return false;
            if (generatorCell.State != CellState.Generator) return false;

            GeneratorConfig config = _getGeneratorConfig(generatorCell.ItemId);
            if (config == null || config.MaxCharges <= 0 || config.CooldownSec <= 0) return false;

            if (!TryFindEmptyNeighbor(x, y, out int targetX, out int targetY)) return false;

            int key = y * _model.Width + x;
            if (!_generators.TryGetValue(key, out GeneratorModel generator))
            {
                generator = new GeneratorModel(config.MaxCharges);
                _generators.Add(key, generator);
            }

            double now = _clock.Now;
            if (!generator.CanConsume(now, config.CooldownSec)) return false;

            int itemId = _random.PickWeighted(config.DropItemIds, config.DropWeights);
            if (itemId <= 0) return false;

            ItemConfig itemConfig = _getConfig(itemId);
            if (itemConfig == null) return false;

            if (!generator.TryConsume(now, config.CooldownSec)) return false;

            generatorCell.GeneratorReadyAt = generator.NextReadyAt;
            var spawned = new CellModel(itemId, itemConfig.Level, CellState.Occupied);

            _model.SetCell(x, y, generatorCell);
            _model.SetCell(targetX, targetY, spawned);

            var changes = new[]
            {
                new CellChange(x, y, generatorCell),
                new CellChange(targetX, targetY, spawned),
            };
            Changed?.Invoke(new BoardChangedEvent(changes));
            return true;
        }

        public bool ConsumeItems(IReadOnlyList<ItemStack> items)
        {
            // W5 实现：订单扣除棋盘物品。
            return false;
        }

        private bool TryFindEmptyNeighbor(int x, int y, out int targetX, out int targetY)
        {
            for (int i = 0; i < NeighborDx.Length; i++)
            {
                int nx = x + NeighborDx[i];
                int ny = y + NeighborDy[i];

                if (!_model.IsValid(nx, ny)) continue;
                if (!_model.GetCell(nx, ny).IsEmpty) continue;

                targetX = nx;
                targetY = ny;
                return true;
            }

            targetX = -1;
            targetY = -1;
            return false;
        }

        private MergeErrorCode CheckMerge(int fromX, int fromY, int toX, int toY,
                                          out CellModel from, out CellModel to,
                                          out ItemConfig fromConfig,
                                          out ItemConfig resultConfig)
        {
            from = default;
            to = default;
            fromConfig = null;
            resultConfig = null;

            if (!_model.IsValid(fromX, fromY) || !_model.IsValid(toX, toY))
            {
                return MergeErrorCode.OutOfRange;
            }

            from = _model.GetCell(fromX, fromY);
            to = _model.GetCell(toX, toY);

            if(from.State==CellState.Locked||to.State==CellState.Locked)
            {
                return MergeErrorCode.LockedCell;
            }

            if (from.State != CellState.Occupied || to.State != CellState.Occupied)
            {
                return MergeErrorCode.EmptyCell;
            }

            int distance = Math.Abs(fromX - toX) + Math.Abs(fromY - toY);
            if (distance != 1)
            {
                return MergeErrorCode.NotAdjacent;
            }

            fromConfig = _getConfig(from.ItemId);
            ItemConfig toConfig = _getConfig(to.ItemId);

            if (fromConfig == null || toConfig == null)
            {
                return MergeErrorCode.ConfigMissing;
            }

            if (!MergeRule.CanMerge(fromConfig, toConfig))
            {
                return MergeErrorCode.NotMergeable;
            }

            resultConfig = _getConfig(fromConfig.NextId);
            if (resultConfig == null)
            {
                return MergeErrorCode.ResultConfigMissing;
            }

            return MergeErrorCode.None;
        }

        public bool TryRefill(out int filledCount)
        {
            filledCount=0;
            if(_stateMachine.State!=BoardStateId.Refilling)return false;
            if(_refillConfig==null)return false;

            int[] itemIds=_refillConfig.ItemIds;
            int[] weight=_refillConfig.Weights;
            if(itemIds==null||weight==null)return false;
            if(itemIds.Length==0&&itemIds.Length!=weight.Length)return false;

            int totalWeight=0;
            for(int i=0;i<weight.Length;++i)
            {
                if(weight[i]>0) totalWeight+=weight[i];
            }
            if(totalWeight<=0)return false;

            for(int i=0;i<itemIds.Length;++i)
            {
                if(weight[i]>0&&_getConfig(itemIds[i])==null)return false;
            }

            var changes= new List<CellChange>();
            for(int y=0;y<Height;y++)
            {
                for(int x=0;x<Width;x++)
                {
                    if(_model.GetCell(x,y).State!=CellState.Empty)continue;
                    int itemId=_random.PickWeighted(itemIds,weight);
                    if(itemId<=0)return false;
                    ItemConfig itemConfig=_getConfig(itemId);
                    if(itemConfig==null)return false;

                    var cell=new CellModel(itemId,itemConfig.Level,CellState.Occupied);
                    changes.Add(new CellChange(x,y,cell));
                }
            }

            for(int i=0;i<changes.Count;i++)
            {
                CellChange change=changes[i];
                _model.SetCell(change.X,change.Y,change.Cell);
            }

            if(changes.Count>0)
            {
                Changed?.Invoke(new BoardChangedEvent(changes));
            }

            _stateMachine.CompleteRefill();
            filledCount=changes.Count;
            return true;
        }

    }
}
