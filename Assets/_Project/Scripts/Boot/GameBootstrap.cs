using System.Collections;
using System.IO;
using MergeTown.Core.DI;
using MergeTown.Core.Event;
using MergeTown.Core.Event.Events;
using MergeTown.Core.Pool;
using MergeTown.Core.Save;
using MergeTown.Core.Timer;
using UnityEngine;

namespace MergeTown.Boot
{
    [DefaultExecutionOrder(-1000)]
    public sealed class GameBootstrap:MonoBehaviour
    {
        private static GameBootstrap _instance;

        private bool _initialized;

        public GameContext Context{get;private set;}
        public IEventBus Events{get; private set;}
        public ITimerService Timer{get;private set;}
        public PoolManager Pool{get;private set;}
        public ISaveService Save{get;private set;}

        private void Awake()
        {
            if(_instance!=null&&_instance!=this)
            {
                Destroy(gameObject);
                return;
            }

            _instance=this;
            _initialized=true;
            DontDestroyOnLoad(gameObject);

            Context=new GameContext();
            Events=new EventBus();
            Timer=new TimerService();
            Pool=new PoolManager();
            Save=new JsonSaveService(Path.Combine(Application.persistentDataPath,"save.json"),
                currentVersion:1);

            Context.Register<GameContext>(Context);
            Context.Register<IEventBus>(Events);
            Context.Register<ITimerService>(Timer);
            Context.Register<PoolManager>(Pool);
            Context.Register<ISaveService>(Save);

            GameLoop loop=GetComponent<GameLoop>();
            if(loop==null) loop=gameObject.AddComponent<GameLoop>();
            loop.Initialize(Timer);
        }

        private IEnumerator Start()
        {
            if(!_initialized) yield break;

            Debug.Log($"Boot Services={Context.Count},timer.active={Timer.ActiveCount}");
            yield return null;

            Events.Publish(new AppStartedEvent(Timer.Now));
        }

        private void OnDestroy()
        {
            if(_instance!=this) return;

            _instance=null;
            _initialized=false;

            Pool?.Dispose();
            Events?.Clear();
            Context?.Clear();

            Pool=null;
            Events=null;
            Timer=null;
            Save=null;
            Context=null;
        }
    }
}
