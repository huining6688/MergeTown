using MergeTown.Gameplay.Board;
using NUnit.Framework;

namespace MergeTown.Tests.Board
{
    public sealed class BoardStateMachineTests
    {
        [Test]
        public void New_Machine_Starts_Idle_And_Allows_Both()
        {
            var machine = new BoardStateMachine();

            Assert.AreEqual(BoardStateId.Idle, machine.State);
            Assert.IsTrue(machine.CanMerge);
            Assert.IsTrue(machine.CanSpawn);
        }

        [Test]
        public void PointerDown_Enters_Dragging_And_Blocks_Spawn()
        {
            var machine = new BoardStateMachine();

            machine.OnPointerDown(0, 0);

            Assert.AreEqual(BoardStateId.Dragging, machine.State);
            Assert.IsTrue(machine.CanMerge);
            Assert.IsFalse(machine.CanSpawn);
        }

        [Test]
        public void PointerUp_Returns_To_Idle()
        {
            var machine = new BoardStateMachine();
            machine.OnPointerDown(0, 0);

            machine.OnPointerUp(0, 0);

            Assert.AreEqual(BoardStateId.Idle, machine.State);
        }

        [Test]
        public void Resolving_Blocks_Merge_And_Spawn()
        {
            var machine = new BoardStateMachine();

            machine.EnterResolving();

            Assert.AreEqual(BoardStateId.Resolving, machine.State);
            Assert.IsFalse(machine.CanMerge);
            Assert.IsFalse(machine.CanSpawn);
        }

        [Test]
        public void CompleteResolve_Then_CompleteRefill_Returns_To_Idle()
        {
            var machine = new BoardStateMachine();
            machine.EnterResolving();

            machine.CompleteResolve();
            Assert.AreEqual(BoardStateId.Refilling, machine.State);
            Assert.IsFalse(machine.CanMerge);

            machine.CompleteRefill();
            Assert.AreEqual(BoardStateId.Idle, machine.State);
            Assert.IsTrue(machine.CanMerge);
        }

        [Test]
        public void StateChanged_Reports_Transitions()
        {
            var machine = new BoardStateMachine();
            var transitions = new System.Collections.Generic.List<string>();
            machine.StateChanged += (from, to) => transitions.Add($"{from}->{to}");

            machine.OnPointerDown(0, 0);
            machine.OnPointerUp(0, 0);

            CollectionAssert.AreEqual(
                new[] { "Idle->Dragging", "Dragging->Idle" },
                transitions);
        }

        [Test]
        public void Pointer_Events_Are_Ignored_In_Resolving()
        {
            var machine = new BoardStateMachine();
            machine.EnterResolving();

            machine.OnPointerDown(0, 0);
            machine.OnPointerUp(0, 0);

            Assert.AreEqual(BoardStateId.Resolving, machine.State);
        }
    }
}
