#include "BoardStateMachine.h"

namespace MergeTown::Domain
{
    void BoardStateMachine::Change(BoardStateId next)
    {
        const BoardStateId previous = state_;
        state_ = next;
        if (callback_)
        {
            callback_(previous, state_);
        }
    }

    void BoardStateMachine::OnPointerDown(int x, int y)
    {
        (void)x;
        (void)y;
        if (state_ == BoardStateId::Idle)
        {
            Change(BoardStateId::Dragging);
        }
    }

    void BoardStateMachine::OnPointerUp(int x, int y)
    {
        (void)x;
        (void)y;
        if (state_ == BoardStateId::Dragging)
        {
            EnterIdle();
        }
    }

    void BoardStateMachine::EnterResolving()
    {
        Change(BoardStateId::Resolving);
    }

    void BoardStateMachine::CompleteResolve()
    {
        Change(BoardStateId::Refilling);
    }

    void BoardStateMachine::CompleteRefill()
    {
        Change(BoardStateId::Idle);
    }

    void BoardStateMachine::EnterIdle()
    {
        Change(BoardStateId::Idle);
    }
}
