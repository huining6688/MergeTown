using System;

namespace MergeTown.Config
{
    public sealed class RefillConfig
    {
        public int[] ItemIds{get;set;}=Array.Empty<int>();
        public int[] Weights{get;set;}=Array.Empty<int>();
    }
}