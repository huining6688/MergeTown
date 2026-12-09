using System;
using System.Collections.Generic;

namespace MergeTown.Gameplay.Board
{
    public sealed class BufferedRandom
    {
        private readonly Random _random;
        public int Seed{get;}

        public BufferedRandom(int seed)
        {
            Seed=seed;
            _random=new Random(seed);
        }

        public int NextInt(int minInclusive,int maxExclusive)
        {
            return _random.Next(minInclusive,maxExclusive);
        }

        public double NextDouble()=>_random.NextDouble();

        public int PickWeighted(IReadOnlyList<int> itemIds,IReadOnlyList<int> weights)
        {
            if(itemIds==null||weights==null)return -1;
            if(itemIds.Count!=weights.Count||itemIds.Count==0)return -1;

            int total=0;
            for(int i=0;i<weights.Count;i++)
            {
                if(weights[i]>0)total+=weights[i];
            }

            if(total<=0)return -1;

            int roll=_random.Next(total);
            int accumulated=0;
            for(int i=0;i<itemIds.Count;i++)
            {
                int weight=weights[i];
                if(weight<=0)continue;

                accumulated+=weight;
                if(roll<accumulated)return itemIds[i];
            }
            return -1;
        }
    }
}