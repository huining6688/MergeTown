using System;
using MergeTown.Core.Save;

namespace MergeTown.Data.Save
{
    [Serializable]
    public sealed class PlayerSave :ISaveData
    {
        public int Version{get;set;}=1;

        public string PlayerName{get;set;}="Player";
        public int Gold{get;set;}

        public int Stamina{get;set;}
        public double LastExitUtc{get;set;}

    }
}