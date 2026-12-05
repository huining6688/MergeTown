using System;
using MergeTown.Core.Timer;
using UnityEngine;

namespace MergeTown.Boot
{
    [DefaultExecutionOrder(-100)]
    public sealed class GameLoop:MonoBehaviour
    {
        private ITimerService _timer;

        public void Initialize(ITimerService timer)
        {
            _timer=timer??throw new ArgumentNullException(nameof(timer));
        }
        private void Update()
        {
            if(_timer==null)return;

            _timer.Tick(Time.unscaledDeltaTime,Time.deltaTime);
        }
    }
}