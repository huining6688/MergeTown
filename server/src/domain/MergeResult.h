#pragma once

namespace MergeTown::Domain
{
    enum class MergeErrorCode : int
    {
        None = 0,
        OutOfRange = 1,
        EmptyCell = 2,
        NotAdjacent = 3,
        NotMergeable = 4,
        ConfigMissing = 5,
        ResultConfigMissing = 6,
        Busy = 7,
        LockedCell = 8,
    };

    inline const char* MergeErrorCodeName(MergeErrorCode error)
    {
        switch (error)
        {
        case MergeErrorCode::None:
            return "None";
        case MergeErrorCode::OutOfRange:
            return "OutOfRange";
        case MergeErrorCode::EmptyCell:
            return "EmptyCell";
        case MergeErrorCode::NotAdjacent:
            return "NotAdjacent";
        case MergeErrorCode::NotMergeable:
            return "NotMergeable";
        case MergeErrorCode::ConfigMissing:
            return "ConfigMissing";
        case MergeErrorCode::ResultConfigMissing:
            return "ResultConfigMissing";
        case MergeErrorCode::Busy:
            return "Busy";
        case MergeErrorCode::LockedCell:
            return "LockedCell";
        }
        return "Unknown";
    }

    struct MergeResult
    {
        bool Success = false;
        int ResultItemId = 0;
        int ResultCount = 0;
        MergeErrorCode Error = MergeErrorCode::None;

        static MergeResult Ok(int resultItemId, int resultCount)
        {
            MergeResult result;
            result.Success = true;
            result.ResultItemId = resultItemId;
            result.ResultCount = resultCount;
            result.Error = MergeErrorCode::None;
            return result;
        }

        static MergeResult Fail(MergeErrorCode error)
        {
            MergeResult result;
            result.Success = false;
            result.Error = error;
            return result;
        }
    };
}
