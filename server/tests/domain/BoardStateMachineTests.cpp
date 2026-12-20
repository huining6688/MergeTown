#include <gtest/gtest.h>

#include <string>
#include <utility>
#include <vector>

#include "BoardStateMachine.h"

namespace
{
    using namespace MergeTown::Domain;

    TEST(BoardStateMachineTests, NewMachineStartsIdleAndAllowsBoth)
    {
        BoardStateMachine machine;

        EXPECT_TRUE(machine.State() == BoardStateId::Idle);
        EXPECT_TRUE(machine.CanMerge());
        EXPECT_TRUE(machine.CanSpawn());
    }

    TEST(BoardStateMachineTests, PointerDownEntersDraggingAndBlocksSpawnOnly)
    {
        BoardStateMachine machine;
        machine.OnPointerDown(0, 0);

        EXPECT_TRUE(machine.State() == BoardStateId::Dragging);
        EXPECT_TRUE(machine.CanMerge());
        EXPECT_FALSE(machine.CanSpawn());
    }

    TEST(BoardStateMachineTests, PointerUpReturnsToIdleOnlyFromDragging)
    {
        BoardStateMachine machine;
        machine.OnPointerUp(0, 0);
        EXPECT_TRUE(machine.State() == BoardStateId::Idle);

        machine.OnPointerDown(0, 0);
        machine.OnPointerDown(0, 0);
        EXPECT_TRUE(machine.State() == BoardStateId::Dragging);

        machine.OnPointerUp(0, 0);
        EXPECT_TRUE(machine.State() == BoardStateId::Idle);
    }

    TEST(BoardStateMachineTests, ResolvingBlocksMergeAndSpawn)
    {
        BoardStateMachine machine;
        machine.EnterResolving();

        EXPECT_TRUE(machine.State() == BoardStateId::Resolving);
        EXPECT_FALSE(machine.CanMerge());
        EXPECT_FALSE(machine.CanSpawn());
    }

    TEST(BoardStateMachineTests, RefillingBlocksMergeAndSpawn)
    {
        BoardStateMachine machine;
        machine.EnterResolving();
        machine.CompleteResolve();

        EXPECT_TRUE(machine.State() == BoardStateId::Refilling);
        EXPECT_FALSE(machine.CanMerge());
        EXPECT_FALSE(machine.CanSpawn());
    }

    TEST(BoardStateMachineTests, CompleteResolveThenCompleteRefillReturnsToIdle)
    {
        BoardStateMachine machine;
        machine.EnterResolving();

        machine.CompleteResolve();
        EXPECT_TRUE(machine.State() == BoardStateId::Refilling);
        EXPECT_FALSE(machine.CanMerge());

        machine.CompleteRefill();
        EXPECT_TRUE(machine.State() == BoardStateId::Idle);
        EXPECT_TRUE(machine.CanMerge());
        EXPECT_TRUE(machine.CanSpawn());
    }

    TEST(BoardStateMachineTests, StateChangedReportsTransitions)
    {
        BoardStateMachine machine;
        std::vector<std::pair<BoardStateId, BoardStateId>> transitions;
        machine.SetStateChangedCallback(
            [&transitions](BoardStateId from, BoardStateId to)
            {
                transitions.emplace_back(from, to);
            });

        machine.OnPointerDown(0, 0);
        machine.OnPointerUp(0, 0);

        ASSERT_EQ(2u, transitions.size());
        EXPECT_TRUE(transitions[0].first == BoardStateId::Idle);
        EXPECT_TRUE(transitions[0].second == BoardStateId::Dragging);
        EXPECT_TRUE(transitions[1].first == BoardStateId::Dragging);
        EXPECT_TRUE(transitions[1].second == BoardStateId::Idle);
    }

    TEST(BoardStateMachineTests, CallbackRunsAfterStateHasChanged)
    {
        BoardStateMachine machine;
        BoardStateId observed = BoardStateId::Resolving;
        machine.SetStateChangedCallback(
            [&machine, &observed](BoardStateId, BoardStateId to)
            {
                observed = machine.State();
                EXPECT_TRUE(observed == to);
            });

        machine.EnterResolving();
        EXPECT_TRUE(observed == BoardStateId::Resolving);
    }

    TEST(BoardStateMachineTests, PointerEventsAreIgnoredInResolvingAndRefilling)
    {
        BoardStateMachine resolving;
        resolving.EnterResolving();
        resolving.OnPointerDown(0, 0);
        resolving.OnPointerUp(0, 0);
        EXPECT_TRUE(resolving.State() == BoardStateId::Resolving);

        BoardStateMachine refilling;
        refilling.EnterResolving();
        refilling.CompleteResolve();
        refilling.OnPointerDown(0, 0);
        refilling.OnPointerUp(0, 0);
        EXPECT_TRUE(refilling.State() == BoardStateId::Refilling);
    }

    TEST(BoardStateMachineTests, TransitionsAreUnconditionalAndSameStateStillNotifies)
    {
        BoardStateMachine machine;
        int callbackCount = 0;
        std::vector<std::pair<BoardStateId, BoardStateId>> transitions;
        machine.SetStateChangedCallback(
            [&callbackCount, &transitions](BoardStateId from, BoardStateId to)
            {
                ++callbackCount;
                transitions.emplace_back(from, to);
            });

        machine.EnterIdle();
        ASSERT_EQ(1, callbackCount);
        EXPECT_TRUE(transitions[0].first == BoardStateId::Idle);
        EXPECT_TRUE(transitions[0].second == BoardStateId::Idle);

        machine.CompleteResolve();
        EXPECT_TRUE(machine.State() == BoardStateId::Refilling);
        machine.CompleteRefill();
        EXPECT_TRUE(machine.State() == BoardStateId::Idle);
        machine.EnterIdle();
        EXPECT_EQ(4, callbackCount);
        EXPECT_TRUE(transitions.back().first == BoardStateId::Idle);
        EXPECT_TRUE(transitions.back().second == BoardStateId::Idle);
    }

    TEST(BoardStateMachineTests, StateValuesMatchCSharp)
    {
        EXPECT_EQ(0, static_cast<int>(BoardStateId::Idle));
        EXPECT_EQ(1, static_cast<int>(BoardStateId::Dragging));
        EXPECT_EQ(2, static_cast<int>(BoardStateId::Resolving));
        EXPECT_EQ(3, static_cast<int>(BoardStateId::Refilling));
    }
}
