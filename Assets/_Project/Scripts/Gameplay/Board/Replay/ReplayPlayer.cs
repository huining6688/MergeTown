using System;
using Codice.Client.Common.GameUI;
using Codice.CM.Common.Purge;
using MergeTown.Config;
using MergeTown.Data.Models;
using UnityEditor;

namespace MergeTown.Gameplay.Board.Replay
{
    //回放结果
    public sealed class ReplayResult
    {
        public bool IsSuccess { get; }
        public int AppliedCount { get; }
        public int FailureIndex { get; }
        public string Error { get; }
        public BoardSnapshot FinalSnapShot { get; }

        ReplayResult(bool isSuccess, int appliedCount, int failureIndex, string error, BoardSnapshot finalSnapShot)
        {
            IsSuccess = isSuccess;
            AppliedCount = appliedCount;
            FailureIndex = failureIndex;
            Error = error;
            FinalSnapShot = finalSnapShot;
        }

        internal static ReplayResult Ok(int appliedCount, BoardSnapshot finalSnapshot)
        {
            return new ReplayResult(true, appliedCount, -1, null, finalSnapshot);
        }

        internal static ReplayResult Fail(int index, string error, BoardSnapshot finalSnapShot)
        {
            return new ReplayResult(false, index, index, error, finalSnapShot);
        }
    }

    //回放驱动器
    public sealed class ReplayPlayer
    {
        private sealed class ReplayClock : IClock
        {
            public double Now { get; set; }
        }

        public ReplayResult Play(
            BoardReplay replay,
            Func<int, ItemConfig> itemConfigLookUp,
            Func<int, GeneratorConfig> generatorConfigLookUp = null,
            RefillConfig refillConfig = null)
        {
            if (replay == null) throw new ArgumentNullException(nameof(replay));
            if (itemConfigLookUp == null) throw new ArgumentNullException(nameof(itemConfigLookUp));

            var model = new BoardModel(replay.Width, replay.Height);
            BoardSnapshot initialBoard = replay.InitialBoard;
            for (int y = 0; y < model.Height; y++)
            {
                for (int x = 0; x < model.Width; x++)
                {
                    CellModel cell = initialBoard.GetCellModel(x, y);
                    model.SetCell(x, y, cell);
                }
            }

            var clock = new ReplayClock();
            var random = new BufferedRandom(replay.Seed);
            var stateMachine = new BoardStateMachine();
            var service = new BoardService(model, itemConfigLookUp, generatorConfigLookUp, clock, random, stateMachine, refillConfig);

            for (int i = 0; i < replay.Count; i++)
            {
                BoardCommandEntry entry = replay.Entries[i];
                BoardCommand command = entry.Command;

                switch (command.Kind)
                {
                    case BoardCommandKind.Merge:
                        {
                            if (!service.TryMerge(command.FromX, command.FromY, command.ToX, command.ToY, out MergeResult mergeResult))
                            {
                                return ReplayResult.Fail(i, Prefix(i, entry) + $"Merge failed: {mergeResult.Error}", service.GetSnapshot());
                            }
                            break;
                        }

                    case BoardCommandKind.Spawn:
                        {
                            clock.Now = entry.ClockTime;
                            if (!service.TrySpawnFromGenerator(command.FromX, command.FromY))
                            {
                                return ReplayResult.Fail(i, Prefix(i, entry) + "Spawn failed", service.GetSnapshot());
                            }
                            break;
                        }

                    case BoardCommandKind.Refill:
                        {
                            if (stateMachine.State == BoardStateId.Resolving)
                            {
                                stateMachine.CompleteResolve();
                            }

                            if (stateMachine.State != BoardStateId.Refilling)
                            {
                                return ReplayResult.Fail(i, Prefix(i, entry) + $"Refill requires Refilling, current={stateMachine.State}", service.GetSnapshot());
                            }

                            if (!service.TryRefill(out _))
                            {
                                return ReplayResult.Fail(i,
                                Prefix(i, entry) + "Refill failed",
                                service.GetSnapshot());
                            }
                            break;
                        }

                    default:
                        {
                            return ReplayResult.Fail(i,
                            Prefix(i, entry) + $"Unknown command: {command.Kind}",
                            service.GetSnapshot());
                        }
                }
            }
            return ReplayResult.Ok(replay.Count, service.GetSnapshot());

        }
        private static string Prefix(int index, BoardCommandEntry entry)
        {
            return $"entry{index} (fram {entry.Frame})";
        }
    }
}