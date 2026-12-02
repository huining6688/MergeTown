using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using MergeTown.Core.Timer;
using NUnit.Framework;

namespace MergeTown.Tests.Core
{
    public sealed class TimerHeapTests
    {
        private static TimerEntry Entry(int id, double due, double interval = 0)
        {
            return new TimerEntry
            {
                Id = id,
                DueTime = due,
                Interval = interval,
                Callback = null,
            };
        }

        // 1. 乱序 Push 100 条，Pop 必须按 (DueTime, Id) 严格升序
        [Test]
        public void Push_Then_Pop_Is_Sorted_By_DueTime()
        {
            var heap = new TimerHeap();
            var rng = new Random(1234);
            var expected = new List<TimerEntry>();

            for (int i = 1; i <= 100; i++)
            {
                var e = Entry(i, rng.Next(0, 1000));
                heap.Push(e);
                expected.Add(e);
            }

            expected.Sort((a, b) => a.DueTime != b.DueTime
                ? a.DueTime.CompareTo(b.DueTime)
                : a.Id.CompareTo(b.Id));

            for (int i = 0; i < expected.Count; i++)
            {
                var actual = heap.Pop();
                Assert.AreEqual(expected[i].Id, actual.Id, $"第 {i} 个弹出的顺序不对");
                Assert.IsTrue(heap.ValidateInvariant());
            }

            Assert.AreEqual(0, heap.Count);
        }

        // 2. 删除中间元素后，剩余元素仍升序；索引表不能错位
        [Test]
        public void Remove_Middle_Keeps_Remaining_Sorted()
        {
            var heap = new TimerHeap();
            for (int i = 1; i <= 20; i++) heap.Push(Entry(i, i * 10));

            Assert.IsTrue(heap.Remove(10));
            Assert.IsFalse(heap.Contains(10));
            Assert.AreEqual(19, heap.Count);
            Assert.IsTrue(heap.ValidateInvariant());

            double last = double.MinValue;
            while (!heap.IsEmpty)
            {
                var e = heap.Pop();
                Assert.IsTrue(e.DueTime >= last, "删除中间元素后顺序被破坏");
                last = e.DueTime;
            }
        }

        // 3. 删根 / 删最后一个节点，两个边界都不能崩
        [Test]
        public void Remove_Root_And_Last_Do_Not_Throw()
        {
            var heap = new TimerHeap();
            heap.Push(Entry(1, 10));
            heap.Push(Entry(2, 20));
            heap.Push(Entry(3, 30));

            Assert.IsTrue(heap.Remove(1));   // 根
            Assert.IsTrue(heap.Remove(3));   // 最后一个
            Assert.IsTrue(heap.ValidateInvariant());

            Assert.AreEqual(2, heap.Pop().Id);
            Assert.AreEqual(0, heap.Count);
        }

        // 4. 不存在的 id 返回 false，不改变堆
        [Test]
        public void Remove_Unknown_Id_Returns_False()
        {
            var heap = new TimerHeap();
            heap.Push(Entry(1, 10));

            Assert.IsFalse(heap.Remove(999));
            Assert.AreEqual(1, heap.Count);
            Assert.IsTrue(heap.ValidateInvariant());
        }

        // 5. 空堆 Peek/Pop 抛明确异常，而不是 IndexOutOfRange
        [Test]
        public void Empty_Heap_Throws_On_Peek_And_Pop()
        {
            var heap = new TimerHeap();

            Assert.Throws<InvalidOperationException>(() => heap.Peek());
            Assert.Throws<InvalidOperationException>(() => heap.Pop());
        }

        // 6. 重复 id 直接抛：说明上层 id 生成器坏了
        [Test]
        public void Duplicate_Id_Throws()
        {
            var heap = new TimerHeap();
            heap.Push(Entry(1, 10));

            Assert.Throws<InvalidOperationException>(() => heap.Push(Entry(1, 20)));
            Assert.AreEqual(1, heap.Count);
        }

        // 7. 同一 DueTime：按 Id 升序，结果必须确定
        [Test]
        public void Same_DueTime_Pops_By_Id_Ascending()
        {
            var heap = new TimerHeap();
            heap.Push(Entry(3, 5));
            heap.Push(Entry(1, 5));
            heap.Push(Entry(2, 5));

            CollectionAssert.AreEqual(
                new[] { 1, 2, 3 },
                new[] { heap.Pop().Id, heap.Pop().Id, heap.Pop().Id });
        }

        // 8. 随机 1000 次 Push/Remove，与参考模型对拍；每一步都查不变量
        [Test]
        public void Random_Operations_Match_Reference_Model()
        {
            var heap = new TimerHeap();
            var model = new Dictionary<int, TimerEntry>();
            var rng = new Random(20261130);
            int nextId = 1;

            for (int step = 0; step < 1000; step++)
            {
                bool doPush = model.Count == 0 || rng.NextDouble() < 0.65;

                if (doPush)
                {
                    var e = Entry(nextId++, rng.Next(0, 500), rng.Next(0, 3));
                    heap.Push(e);
                    model[e.Id] = e;
                }
                else
                {
                    var ids = new List<int>(model.Keys);
                    int id = ids[rng.Next(ids.Count)];
                    model.Remove(id);
                    Assert.IsTrue(heap.Remove(id), $"第 {step} 步：Remove({id}) 应该成功");
                }

                Assert.AreEqual(model.Count, heap.Count, $"第 {step} 步：Count 不一致");
                Assert.IsTrue(heap.ValidateInvariant(), $"第 {step} 步：不变量被破坏");
            }

            var expectedOrder = model.Values
                .OrderBy(e => e.DueTime)
                .ThenBy(e => e.Id)
                .Select(e => e.Id)
                .ToList();

            for (int i = 0; i < expectedOrder.Count; i++)
            {
                Assert.AreEqual(expectedOrder[i], heap.Pop().Id);
                Assert.IsTrue(heap.ValidateInvariant());
            }
        }

        // 9. 性能 sanity：不是正式 benchmark，只防 O(n²)
        [Test]
        public void Push_And_Pop_1000_Is_Fast_Enough()
        {
            var heap = new TimerHeap();
            var rng = new Random(7);

            var sw = Stopwatch.StartNew();
            for (int i = 1; i <= 1000; i++) heap.Push(Entry(i, rng.NextDouble() * 1000));
            while (!heap.IsEmpty) heap.Pop();
            sw.Stop();

           // UnityEngine.Debug.Log( $"[TimerHeap] 1000 Push + 1000 Pop = {sw.Elapsed.TotalMilliseconds:F2} ms");

            TestContext.WriteLine(
                $"[TimerHeap] 1000 Push + 1000 Pop = {sw.Elapsed.TotalMilliseconds:F2} ms");

            Assert.Less(sw.Elapsed.TotalMilliseconds, 50,
                "1000 条 Push+Pop 超过 50ms，检查是不是退化成了 O(n²)");
        }
    }
}
