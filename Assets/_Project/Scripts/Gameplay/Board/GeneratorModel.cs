using System;

namespace MergeTown.Gameplay.Board
{
    public sealed class GeneratorModel
    {
        public int MaxCharges{get;}
        public int Charges{get;private set;}
        public double NextReadyAt{get;private set;}

        public GeneratorModel(int maxChanges)
        {
            if(maxChanges<=0)throw new ArgumentOutOfRangeException(nameof(maxChanges));

            MaxCharges=maxChanges;
            Charges=MaxCharges;
            NextReadyAt=0;
        }

        public void Refresh(double now,double cooldownSec)
        {
            if(Charges>=MaxCharges)
            {
                NextReadyAt=0;
                return;
            }

            if(cooldownSec<=0)
            {
                NextReadyAt=0;
                return;
            }

            if(NextReadyAt<=0)
            {
                NextReadyAt=now+cooldownSec;
            }

            if(now<NextReadyAt)return;

            int gained=(int)((now-NextReadyAt)/cooldownSec)+1;
            int missing=MaxCharges-Charges;

            if(gained>missing)
            {
                Charges=MaxCharges;
                NextReadyAt=0;
            }
            else
            {
                Charges+=gained;
                NextReadyAt+=gained*cooldownSec;
            }
        }

        public bool CanConsume(double now,double cooldownSec)
        {
            Refresh(now,cooldownSec);
            return Charges>0;
        }

        public bool TryConsume(double now,double cooldownSec)
        {
            Refresh(now,cooldownSec);

            if(Charges<=0) return false ;
            Charges--;

            if(Charges<MaxCharges&&NextReadyAt<=0)
            {
                NextReadyAt=now+cooldownSec;
            }

            return true;
        }
    }
}