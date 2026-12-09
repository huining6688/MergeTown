using System;
using System.Data;

namespace MergeTown.Config
{
    public sealed class GeneratorConfig
    {
        public int Id{get;set;}
        public int[] DropItemIds{get;set;}=Array.Empty<int>();
        public int[] DropWeights{get;set;}=Array.Empty<int>();
        public double CooldownSec{get;set;}
        public int  MaxCharges{get;set;}
    }
}