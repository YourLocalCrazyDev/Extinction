#if NORMCORE
using Normal.Realtime;
using UnityEngine;

namespace Extinction.Online
{
    /// <summary>The room's shared game state. Only the room's host (lowest client id) writes it.</summary>
    [RealtimeModel]
    public partial class NetRoomModel
    {
        [RealtimeProperty(1, true, true)] int _phase;        // RoomPhase
        [RealtimeProperty(2, true, true)] int _mode;         // GameMode
        [RealtimeProperty(3, true, true)] int _map;          // GameMap, -1 = the mode's own scene
        [RealtimeProperty(4, true, true)] double _phaseEnds; // room clock: vote end / result end
        [RealtimeProperty(5, true, true)] double _matchStart;// room clock: when the round's intro starts
        [RealtimeProperty(6, true, true)] int _birdId;       // client id of this round's bird
        [RealtimeProperty(7, true, true)] int _round;        // bumps every vote
        [RealtimeProperty(8, true, true)] bool _quick;       // a quick-play room (votes again after each round)
        [RealtimeProperty(9, true, true)] string _roster;    // client ids playing this round, "3,5,9"
    }

    /// <summary>
    /// The room's game state object (Resources/ExtNetRoom). Made by the first player in a room, kept alive
    /// across scene loads, and gone with the room when the last player leaves.
    /// </summary>
    public class NetRoom : RealtimeComponent<NetRoomModel>
    {
        public static NetRoom Current { get; private set; }

        public RoomPhase Phase => model != null ? (RoomPhase)model.phase : RoomPhase.Lobby;
        /// <summary>The shared state (read by everyone, written by the host).</summary>
        public NetRoomModel State => model;

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            if (Current == null) Current = this;
        }

        void OnDestroy() { if (Current == this) Current = null; }

        protected override void OnRealtimeModelReplaced(NetRoomModel previous, NetRoomModel current)
        {
            if (current != null && current.isFreshModel)
            {
                current.map = -1;
                current.birdId = -1;
                current.roster = "";
            }
        }
    }
}
#endif
