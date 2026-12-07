using System;
using MergeTown.Config;
using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class MergeRuleTests
    {
        private static ItemConfig Item(int id, int level, int nextId, int nextCount = 1)
        {
            return new ItemConfig
            {
                Id = id,
                Level = level,
                NextId = nextId,
                NextCount = nextCount,
            };
        }

        // 1. 同级、同物品、有下一级 → 可合
        [Test]
        public void Same_Item_Same_Level_Can_Merge()
        {
            var a = Item(1, 1, 2);
            var b = Item(1, 1, 2);

            Assert.IsTrue(MergeRule.CanMerge(a, b));
        }

        // 2. 不同等级 → 不可合
        [Test]
        public void Different_Level_Cannot_Merge()
        {
            var a = Item(1, 1, 2);
            var b = Item(1, 2, 3);

            Assert.IsFalse(MergeRule.CanMerge(a, b));
        }

        // 3. 不同物品 → 不可合
        [Test]
        public void Different_Item_Cannot_Merge()
        {
            var a = Item(1, 1, 2);
            var b = Item(2, 1, 3);

            Assert.IsFalse(MergeRule.CanMerge(a, b));
        }

        // 4. 满级（NextId = 0）→ 不可合
        [Test]
        public void Max_Level_Cannot_Merge()
        {
            var a = Item(5, 5, 0, 0);
            var b = Item(5, 5, 0, 0);

            Assert.IsFalse(MergeRule.CanMerge(a, b));
        }

        // 5. NextId == 0（1 级但配置没下一级）→ 不可合
        [Test]
        public void Zero_NextId_Cannot_Merge()
        {
            var a = Item(1, 1, 0);

            Assert.IsFalse(MergeRule.CanMerge(a, a));
        }

        // 6. NextId 为负数 → 不可合（防御配置错误）
        [Test]
        public void Negative_NextId_Cannot_Merge()
        {
            var a = Item(1, 1, -1);

            Assert.IsFalse(MergeRule.CanMerge(a, a));
        }

        // 7. NextCount == 0 → 不可合（合出 0 个是配置错误）
        [Test]
        public void Zero_NextCount_Cannot_Merge()
        {
            var a = Item(1, 1, 2, 0);

            Assert.IsFalse(MergeRule.CanMerge(a, a));
        }

        // 8. NextCount 为负数 → 不可合
        [Test]
        public void Negative_NextCount_Cannot_Merge()
        {
            var a = Item(1, 1, 2, -1);

            Assert.IsFalse(MergeRule.CanMerge(a, a));
        }

        // 9. 左边为 null → false，不抛异常
        [Test]
        public void Null_Left_Returns_False()
        {
            var b = Item(1, 1, 2);

            Assert.IsFalse(MergeRule.CanMerge(null, b));
        }

        // 10. 右边为 null → false，不抛异常
        [Test]
        public void Null_Right_Returns_False()
        {
            var a = Item(1, 1, 2);

            Assert.IsFalse(MergeRule.CanMerge(a, null));
        }

        // 11. 合出 id = NextId
        [Test]
        public void Result_Id_Is_Next_Id()
        {
            var a = Item(1, 1, 7);

            Assert.AreEqual(7, MergeRule.GetResultId(a));
        }

        // 12. 合出数量 = NextCount
        [Test]
        public void Result_Count_Is_Next_Count()
        {
            var a = Item(1, 1, 2, 3);

            Assert.AreEqual(3, MergeRule.GetResultCount(a));
        }

        // 13. 连击：A+A→B，B+B→C，C 满级
        [Test]
        public void Chain_A_To_B_To_C()
        {
            var a = Item(1, 1, 2);
            var b = Item(2, 2, 3);
            var c = Item(3, 3, 0, 0);

            Assert.IsTrue(MergeRule.CanMerge(a, a));
            Assert.AreEqual(2, MergeRule.GetResultId(a));

            Assert.IsTrue(MergeRule.CanMerge(b, b));
            Assert.AreEqual(3, MergeRule.GetResultId(b));

            Assert.IsFalse(MergeRule.CanMerge(c, c));
        }

        // 14. 同一个实例也能合（a == b）
        [Test]
        public void Same_Reference_Can_Merge()
        {
            var a = Item(1, 1, 2);

            Assert.IsTrue(MergeRule.CanMerge(a, a));
        }

        // 15. 1 个产出是合法的
        [Test]
        public void NextCount_One_Is_Valid()
        {
            var a = Item(1, 1, 2, 1);

            Assert.IsTrue(MergeRule.CanMerge(a, a));
            Assert.AreEqual(1, MergeRule.GetResultCount(a));
        }

        // 16. GetResultId(null) 是契约违反 → 抛异常
        [Test]
        public void GetResultId_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => MergeRule.GetResultId(null));
        }

        // 17. GetResultCount(null) 是契约违反 → 抛异常
        [Test]
        public void GetResultCount_Null_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => MergeRule.GetResultCount(null));
        }
    }
}
