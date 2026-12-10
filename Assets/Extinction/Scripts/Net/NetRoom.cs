#if NORMCORE
using Normal.Realtime;
using UnityEngine;

namespace Extinction.Net
{
    /// <summary>The room's shared game state. Only the host (lowest client id) writes it.</summary>
    [RealtimeModel]
    public partial class NetRoomModel
    {
        [RealtimeProperty(1, true, true)] int _phase;      // 0 lobby, 1 match
        [RealtimeProperty(2, true, true)] int _mode;       // GameMode
        [RealtimeProperty(3, true, true)] int _birdId;     // client id of this round's bird
        [RealtimeProperty(4, true, true)] int _round;      // bumps every match start
    }

    /// <summary>The room's state object (prefab Resources/ExtNetRoom). Made by the first player in a room.</summary>
    public class NetRoom : RealtimeComponent<NetRoomModel>
    {
        public static NetRoom Current { get; private set; }
        public NetRoomModel State => model;

        void Awake() { DontDestroyOnLoad(gameObject); Current = this; }
        void OnDestroy() { if (Current == this) Current = null; }

        protected override void OnRealtimeModelReplaced(NetRoomModel previous, NetRoomModel current)
        {
            if (current != null && current.isFreshModel) current.birdId = -1;
        }
    }
}
#endif
