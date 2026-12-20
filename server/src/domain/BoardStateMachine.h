#pragma once

#include <functional>
#include <utility>

namespace MergeTown::Domain
{
    enum class BoardStateId : int
    {
        Idle = 0,
        Dragging = 1,
        Resolving = 2,
        Refilling = 3,
    };

    inline const char* BoardStateIdName(BoardStateId state)
    {
        switch (state)
        {
        case BoardStateId::Idle:
            return "Idle";
        case BoardStateId::Dragging:
            return "Dragging";
        case BoardStateId::Resolving:
            return "Resolving";
        case BoardStateId::Refilling:
            return "Refilling";
        }
        return "Unknown";
    }

    class BoardStateMachine
    {
    public:
        using StateChangedCallback = std::function<void(BoardStateId, BoardStateId)>;

        BoardStateMachine() = default;

        BoardStateId State() const
        {
            return state_;
        }

        bool CanMerge() const
        {
            return state_ == BoardStateId::Idle || state_ == BoardStateId::Dragging;
        }

        bool CanSpawn() const
        {
            return state_ == BoardStateId::Idle;
        }

        void SetStateChangedCallback(StateChangedCallback callback)
        {
            callback_ = std::move(callback);
        }

        void OnPointerDown(int x, int y);
        void OnPointerUp(int x, int y);

        void EnterResolving();
        void CompleteResolve();
        void CompleteRefill();
        void EnterIdle();

    private:
        void Change(BoardStateId next);

        BoardStateId state_ = BoardStateId::Idle;
        StateChangedCallback callback_;
    };
}
