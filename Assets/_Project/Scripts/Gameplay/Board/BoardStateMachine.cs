using System;
using Codice.Client.BaseCommands.Import;
using UnityEngine;

namespace MergeTown.Gameplay.Board
{
    public sealed class BoardStateMachine
    {
        private IBoardState _current;

        public BoardStateId State=>_current.Id;
        public bool CanMerge=>_current.CanMerge;
        public bool CanSpawn=>_current.CanSpawn;

        public event Action<BoardStateId,BoardStateId> StateChanged;
        public BoardStateMachine()
        {
            _current=new IdleState(this);
            _current.OnEnter();
        }

        private void Change(IBoardState next)
        {
            BoardStateId pre=_current.Id;
            _current.OnExit();
            _current=next;
            _current.OnEnter();
            StateChanged?.Invoke(pre,_current.Id);
        }

        private abstract class StateBase:IBoardState
        {
            protected readonly BoardStateMachine Machine;

            protected StateBase(BoardStateMachine machine)
            {
                Machine=machine;
            }    

            public abstract BoardStateId Id{get;}
            public abstract bool CanMerge{get;}
            public abstract bool CanSpawn{get;}

            public virtual void OnEnter(){}
            public virtual void OnExit(){}
            public virtual void OnPointerDown(int x,int y){}
            public virtual void OnPointerUp(int x,int y){}
        }

        private sealed class IdleState : StateBase
        {
            public IdleState(BoardStateMachine machine):base(machine){}

            public override BoardStateId Id => BoardStateId.Idle;

            public override bool CanMerge => true;
            public override bool CanSpawn => true;

            public override void OnPointerDown(int x, int y)=>Machine.Change(new DraggingState(Machine));
           
        }

        private sealed class DraggingState : StateBase
        {
            public DraggingState(BoardStateMachine machine):base(machine){}

            public override BoardStateId Id => BoardStateId.Dragging;

            public override bool CanMerge => true;
            public override bool CanSpawn => false;

            public override void OnPointerUp(int x, int y)=>Machine.EnterIdle();
           
        }

        private sealed class ResolvingState : StateBase
        {
            public ResolvingState(BoardStateMachine machine):base(machine){}

            public override BoardStateId Id => BoardStateId.Resolving;

            public override bool CanMerge => false;
            public override bool CanSpawn => false;
        }

        private sealed class RefillingState : StateBase
        {
            public RefillingState(BoardStateMachine machine):base(machine){}

            public override BoardStateId Id => BoardStateId.Refilling;

            public override bool CanMerge => false;
            public override bool CanSpawn => false;
        }
        
        public void OnPointerDown(int x,int y)=>_current.OnPointerDown(x,y);
        public void OnPointerUp(int x,int y)=>_current.OnPointerUp(x,y);

        public void EnterResolving()=>Change(new ResolvingState(this));
        public void CompleteResolve()=>Change(new RefillingState(this));
        public void CompleteRefill()=>Change(new IdleState(this));
        public void EnterIdle()=>Change(new IdleState(this));



    }
}