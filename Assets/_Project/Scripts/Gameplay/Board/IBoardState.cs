using UnityEngine.Assertions.Must;

namespace MergeTown.Gameplay.Board
{
    public enum BoardStateId
    {
        Idle=0,
        Dragging=1,
        Resolving=2,
        Refilling=3,
    }

    public interface IBoardState
    {
        BoardStateId Id{get;}
        bool CanMerge{get;}
        bool CanSpawn{get;}
        
        void OnEnter();
        void OnExit();
        void OnPointerUp(int x,int y);
        void OnPointerDown(int x,int y);
    }
}