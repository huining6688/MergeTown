using System;
using System.Collections.Generic;
using MergeTown.Config;
using MergeTown.Data.Models;
using MergeTown.Gameplay.Board;
using MergeTown.Gameplay.Board.Replay;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class ReplayTests
    {
        private sealed class FakeClock : IClock
        {
            public double Now { get; set; }
        }

        private static ItemConfig Item(int id, int level, int nextId)
        {
            return new ItemConfig
            {
                Id = id,
                Level = level,
                NextId = nextId,
                NextCount = nextId > 0 ? 1 : 0,
            };
        }

        private static Dictionary<int, ItemConfig> Items()
        {
            return new Dictionary<int, ItemConfig>
            {
                { 1, Item(1, 1, 2) },
                { 2, Item(2, 2, 0) },
            };
        }

        private static Dictionary<int, GeneratorConfig> Generators()
        {
            return new Dictionary<int, GeneratorConfig>
            {
                {
                    100,
                    new GeneratorConfig
                    {
                        Id = 100,
                        DropItemIds = new[] { 1 },
                        DropWeights = new[] { 1 },
                        CooldownSec = 5,
                        MaxCharges = 2,
                    }
                },
            };
        }

        private static RefillConfig Refill(params int[] itemIds)
        {
            var weights = new int[itemIds.Length];
            for (int i = 0; i < weights.Length; i++)
            {
                weights[i] = 1;
            }

            return new RefillConfig { ItemIds = itemIds, Weights = weights };
        }

        private static Func<int, ItemConfig> ItemLookup(Dictionary<int, ItemConfig> items)
        {
            return id => items.TryGetValue(id, out var item) ? item : null;
        }

        private static Func<int, GeneratorConfig> GeneratorLookup(
            Dictionary<int, GeneratorConfig> generators)
        {
            return id => generators.TryGetValue(id, out var generator) ? generator : null;
        }

        private static void Place(BoardModel model, int x, int y, int itemId, int level)
        {
            model.SetCell(x, y, new CellModel(itemId, level, CellState.Occupied));
        }

        private static BoardService NewService(
            BoardModel model,
            Dictionary<int, ItemConfig> items,
            Dictionary<int, GeneratorConfig> generators = null,
            IClock clock = null,
            int seed = 42,
            RefillConfig refill = null,
            BoardStateMachine stateMachine = null)
        {
            Func<int, GeneratorConfig> generatorLookup = null;
            if (generators != null)
            {
                generatorLookup = GeneratorLookup(generators);
            }

            return new BoardService(
                model,
                ItemLookup(items),
                generatorLookup,
                clock,
                new BufferedRandom(seed),
                stateMachine,
                refill);
        }

        private static ReplayResult Play(
            BoardReplay replay,
            Dictionary<int, ItemConfig> items,
            Dictionary<int, GeneratorConfig> generators = null,
            RefillConfig refill = null)
        {
            return new ReplayPlayer().Play(
                replay,
                ItemLookup(items),
                generators == null ? null : GeneratorLookup(generators),
                refill);
        }

        // 1. 50 条命令（25 次合并 + 25 次补充）回放后快照一致
        [Test]
        public void Replay_Fifty_Commands_Reproduce_Final_Snapshot()
        {
            var model = new BoardModel(7, 9);
            for (int y = 0; y < model.Height; y++)
            {
                for (int x = 0; x < model.Width; x++)
                {
                    Place(model, x, y, 1, 1);
                }
            }

            var items = Items();
            var refill = Refill(1);
            var stateMachine = new BoardStateMachine();
            var service = NewService(model, items, null, null, 12345, refill, stateMachine);
            BoardSnapshot initial = service.GetSnapshot();
            var recorder = new ReplayRecorder(12345, initial);

            // 25 对互不重叠的相邻格，合并后源格被补充为 itemId=1，
            // 目标格变成 itemId=2，后续不会影响其他对。
            var pairs = new List<(int FromX, int FromY, int ToX, int ToY)>();
            for (int y = 0; y < 8; y++)
            {
                for (int x = 0; x < 6; x += 2)
                {
                    pairs.Add((x, y, x + 1, y));
                }
            }
            pairs.Add((0, 8, 1, 8));
            Assert.AreEqual(25, pairs.Count);

            int frame = 0;
            foreach (var pair in pairs)
            {
                bool merged = service.TryMerge(
                    pair.FromX, pair.FromY, pair.ToX, pair.ToY, out MergeResult mergeResult);
                Assert.IsTrue(merged, mergeResult.Error.ToString());
                recorder.RecordMerge(pair.FromX, pair.FromY, pair.ToX, pair.ToY, frame++);

                stateMachine.CompleteResolve();
                bool refilled = service.TryRefill(out int filled);
                Assert.IsTrue(refilled);
                Assert.AreEqual(1, filled);
                recorder.RecordRefill(frame++);
            }

            Assert.AreEqual(50, recorder.Count);
            BoardSnapshot liveFinal = service.GetSnapshot();

            ReplayResult result = Play(recorder.Build(), items, null, refill);

            Assert.IsTrue(result.IsSuccess, result.Error);
            Assert.AreEqual(50, result.AppliedCount);
            Assert.IsTrue(liveFinal.Equals(result.FinalSnapShot));
            Assert.IsFalse(initial.Equals(liveFinal));
        }

        // 2. 生成器命令使用录制时的时钟值，冷却与 GeneratorReadyAt 一致
        [Test]
        public void Replay_Spawn_Reproduces_Generator_Cooldown()
        {
            var model = new BoardModel(7, 9);
            model.SetCell(3, 3, new CellModel(100, 0, CellState.Generator));

            var items = Items();
            var generators = Generators();
            var clock = new FakeClock();
            var service = NewService(model, items, generators, clock, 7, null);
            var recorder = new ReplayRecorder(7, service.GetSnapshot());

            clock.Now = 0;
            Assert.IsTrue(service.TrySpawnFromGenerator(3, 3));
            recorder.RecordSpawn(3, 3, 0, clock.Now);

            clock.Now = 1;
            Assert.IsTrue(service.TrySpawnFromGenerator(3, 3));
            recorder.RecordSpawn(3, 3, 1, clock.Now);

            clock.Now = 5;
            Assert.IsTrue(service.TrySpawnFromGenerator(3, 3));
            recorder.RecordSpawn(3, 3, 2, clock.Now);

            clock.Now = 6;
            Assert.IsFalse(service.TrySpawnFromGenerator(3, 3), "冷却中不应再生成");
            Assert.AreEqual(3, recorder.Count, "失败的生成不应被记录");

            BoardSnapshot liveFinal = service.GetSnapshot();
            ReplayResult result = Play(
                recorder.Build(), items, generators, null);

            Assert.IsTrue(result.IsSuccess, result.Error);
            Assert.AreEqual(3, result.AppliedCount);
            Assert.IsTrue(liveFinal.Equals(result.FinalSnapShot));
            Assert.AreEqual(10.0, result.FinalSnapShot.GetCellModel(3, 3).GeneratorReadyAt, 1e-9);
        }

        // 3. 遇到第一条非法命令立刻停，报告下标和错误
        [Test]
        public void Replay_Reports_First_Illegal_Command()
        {
            var model = new BoardModel(7, 9);
            Place(model, 0, 0, 1, 1);
            Place(model, 1, 0, 1, 1);
            var items = Items();

            var recorder = new ReplayRecorder(42, model.CreateSnapshot());
            recorder.RecordMerge(0, 0, 1, 0, 0);
            recorder.RecordMerge(0, 0, 1, 0, 1); // 第一次合并后处于 Resolving，第二条不可能成功

            ReplayResult result = Play(recorder.Build(), items);

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(1, result.AppliedCount);
            Assert.AreEqual(1, result.FailureIndex);
            StringAssert.Contains("Busy", result.Error);
            Assert.IsTrue(result.FinalSnapShot.GetCellModel(0, 0).IsEmpty);
            Assert.AreEqual(2, result.FinalSnapShot.GetCellModel(1, 0).ItemId);
        }

        // 4. 起始棋盘（锁定格、物品、生成器）被还原；空回放不改棋盘
        [Test]
        public void Empty_Replay_Restores_Initial_Board()
        {
            var model = new BoardModel(7, 9);
            model.SetCell(0, 0, new CellModel(0, 0, CellState.Locked));
            Place(model, 1, 0, 2, 2);
            model.SetCell(3, 3, new CellModel(100, 0, CellState.Generator));
            BoardSnapshot initial = model.CreateSnapshot();

            var recorder = new ReplayRecorder(5, initial);
            ReplayResult result = Play(recorder.Build(), Items());

            Assert.IsTrue(result.IsSuccess, result.Error);
            Assert.AreEqual(0, result.AppliedCount);
            Assert.IsTrue(initial.Equals(result.FinalSnapShot));
            Assert.AreEqual(CellState.Locked, result.FinalSnapShot.GetCellModel(0, 0).State);
            Assert.AreEqual(CellState.Generator, result.FinalSnapShot.GetCellModel(3, 3).State);
        }

        // 5. 同一个回放播两次完全一致；与录制时的最终快照一致
        [Test]
        public void Same_Replay_Played_Twice_Produces_Identical_Snapshot()
        {
            var model = new BoardModel(7, 9);
            Place(model, 0, 0, 1, 1);
            Place(model, 1, 0, 1, 1);

            var items = Items();
            var refill = Refill(1, 2);
            var stateMachine = new BoardStateMachine();
            var service = NewService(model, items, null, null, 77, refill, stateMachine);
            var recorder = new ReplayRecorder(77, service.GetSnapshot());

            Assert.IsTrue(service.TryMerge(0, 0, 1, 0, out _));
            recorder.RecordMerge(0, 0, 1, 0, 0);

            stateMachine.CompleteResolve();
            Assert.IsTrue(service.TryRefill(out int filled));
            recorder.RecordRefill(1);
            Assert.AreEqual(62, filled);

            BoardSnapshot liveFinal = service.GetSnapshot();
            BoardReplay replay = recorder.Build();

            ReplayResult first = Play(replay, items, null, refill);
            ReplayResult second = Play(replay, items, null, refill);

            Assert.IsTrue(first.IsSuccess, first.Error);
            Assert.IsTrue(second.IsSuccess, second.Error);
            Assert.IsTrue(liveFinal.Equals(first.FinalSnapShot));
            Assert.IsTrue(first.FinalSnapShot.Equals(second.FinalSnapShot));
        }

        // 6. Build 之后的 Record 不影响已生成的回放
        [Test]
        public void Recorder_Build_Is_Isolated_From_Later_Records()
        {
            var model = new BoardModel(7, 9);
            var recorder = new ReplayRecorder(1, model.CreateSnapshot());
            recorder.RecordMerge(0, 0, 1, 0, 0).RecordRefill(1);

            BoardReplay first = recorder.Build();
            recorder.RecordSpawn(3, 3, 2, 0.0);
            BoardReplay second = recorder.Build();

            Assert.AreEqual(2, first.Count);
            Assert.AreEqual(2, first.Entries.Length);
            Assert.AreEqual(3, second.Count);
            Assert.AreEqual(BoardCommandKind.Spawn, second.Entries[2].Command.Kind);
        }

        // 7. 只合并、不补充也回放出相同快照
        [Test]
        public void Merge_Without_Refill_Replays_To_Same_Snapshot()
        {
            var model = new BoardModel(7, 9);
            Place(model, 0, 0, 1, 1);
            Place(model, 1, 0, 1, 1);
            var items = Items();
            var service = NewService(model, items, null, null, 42, null);
            var recorder = new ReplayRecorder(42, service.GetSnapshot());

            Assert.IsTrue(service.TryMerge(0, 0, 1, 0, out _));
            recorder.RecordMerge(0, 0, 1, 0, 0);

            BoardSnapshot liveFinal = service.GetSnapshot();
            ReplayResult result = Play(recorder.Build(), items);

            Assert.IsTrue(result.IsSuccess, result.Error);
            Assert.AreEqual(1, result.AppliedCount);
            Assert.IsTrue(liveFinal.Equals(result.FinalSnapShot));
            Assert.IsTrue(result.FinalSnapShot.GetCellModel(0, 0).IsEmpty);
            Assert.AreEqual(2, result.FinalSnapShot.GetCellModel(1, 0).ItemId);
        }

        // 8. 回放时缺补充配置：明确失败，不静默跳过补充
        [Test]
        public void Replay_Without_Refill_Config_Fails_At_Refill_Entry()
        {
            var model = new BoardModel(7, 9);
            Place(model, 0, 0, 1, 1);
            Place(model, 1, 0, 1, 1);
            var items = Items();
            var stateMachine = new BoardStateMachine();
            var service = NewService(model, items, null, null, 42, Refill(1), stateMachine);
            var recorder = new ReplayRecorder(42, service.GetSnapshot());

            Assert.IsTrue(service.TryMerge(0, 0, 1, 0, out _));
            recorder.RecordMerge(0, 0, 1, 0, 0);

            stateMachine.CompleteResolve();
            Assert.IsTrue(service.TryRefill(out _));
            recorder.RecordRefill(1);

            // 故意不传第 4 个参数（refillConfig 默认 null），模拟回放时缺少补充配置
            ReplayResult result = Play(recorder.Build(), items);

            Assert.IsFalse(result.IsSuccess);
            Assert.AreEqual(1, result.AppliedCount);
            Assert.AreEqual(1, result.FailureIndex);
            StringAssert.Contains("Refill", result.Error);
        }

        // 9. 回放数据完整：seed、起始快照、命令参数、帧号、时钟值
        [Test]
        public void Replay_Captures_Seed_Initial_Board_And_Entries()
        {
            var model = new BoardModel(7, 9);
            Place(model, 0, 0, 1, 1);
            BoardSnapshot initial = model.CreateSnapshot();
            var recorder = new ReplayRecorder(2024, initial);

            recorder.RecordMerge(0, 0, 1, 0, 7)
                    .RecordSpawn(3, 3, 8, 12.5)
                    .RecordRefill(9);
            BoardReplay replay = recorder.Build();

            Assert.AreEqual(2024, replay.Seed);
            Assert.AreEqual(7, replay.Width);
            Assert.AreEqual(9, replay.Height);
            Assert.IsTrue(replay.InitialBoard.Equals(initial));
            Assert.AreEqual(3, replay.Count);

            BoardCommandEntry merge = replay.Entries[0];
            Assert.AreEqual(BoardCommandKind.Merge, merge.Command.Kind);
            Assert.AreEqual(0, merge.Command.FromX);
            Assert.AreEqual(0, merge.Command.FromY);
            Assert.AreEqual(1, merge.Command.ToX);
            Assert.AreEqual(0, merge.Command.ToY);
            Assert.AreEqual(7, merge.Frame);
            Assert.AreEqual(0.0, merge.ClockTime);

            BoardCommandEntry spawn = replay.Entries[1];
            Assert.AreEqual(BoardCommandKind.Spawn, spawn.Command.Kind);
            Assert.AreEqual(3, spawn.Command.FromX);
            Assert.AreEqual(3, spawn.Command.FromY);
            Assert.AreEqual(8, spawn.Frame);
            Assert.AreEqual(12.5, spawn.ClockTime);

            BoardCommandEntry refill = replay.Entries[2];
            Assert.AreEqual(BoardCommandKind.Refill, refill.Command.Kind);
            Assert.AreEqual(9, refill.Frame);
        }
    }
}
