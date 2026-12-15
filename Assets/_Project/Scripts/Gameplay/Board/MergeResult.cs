namespace MergeTown.Gameplay.Board
{
    public enum MergeErrorCode
    {
        None=0,
        OutOfRange=1,
        EmptyCell=2,
        NotAdjacent=3,
        NotMergeable=4,
        ConfigMissing=5,
        ResultConfigMissing=6,
        Busy=7,
        LockedCell=8,
    }

    public readonly struct MergeResult
    {
        public readonly bool Success;
        public readonly int ResultItemId;
        public readonly int ResultCount;
        public readonly MergeErrorCode Error;

        private MergeResult(bool success,int resultItemId,int resultCount,MergeErrorCode error )
        {
            Success=success;
            ResultItemId=resultItemId;
            ResultCount=resultCount;
            Error=error;
        }
    

        public static MergeResult Ok(int resultItemId,int resultCount)
        {
            return new MergeResult(true,resultItemId,resultCount,MergeErrorCode.None);
        }   

        public static MergeResult Fail(MergeErrorCode error)
        {
            return new MergeResult(false ,0,0,error);
        }

    }
}