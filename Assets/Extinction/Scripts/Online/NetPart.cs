#if NORMCORE
using Extinction.Game;
using Normal.Realtime;
using UnityEngine;

namespace Extinction.Online
{
    /// <summary>A severed body part, as everyone sees it (synced by Normcore).</summary>
    [RealtimeModel]
    public partial class NetPartModel
    {
        [RealtimeProperty(1, true, true)] int _victim;      // client id of the turtle it came from
        [RealtimeProperty(2, true, true)] int _kind;        // PartKind
        [RealtimeProperty(3, true, true)] float _cut;       // limb cuts: where along the arm (0 shoulder, 1 flipper)
        [RealtimeProperty(4, true, true)] int _round;       // the room round it belongs to
        [RealtimeProperty(5, true, true)] Vector3 _velocity;// how it flew off (applied once by whoever owns it)
        [RealtimeProperty(6, true, true)] bool _ready;      // set last, once the fields above are filled in
    }

    /// <summary>
    /// A severed part online (Resources/ExtNetPart, built by Extinction/Build Network Prefabs: a RealtimeView,
    /// a RealtimeTransform and a Rigidbody). The model only says whose part it is and where it was cut; each
    /// machine builds the mesh itself from its own copy of that turtle (<see cref="SeveredPart.BakePart"/>),
    /// so no mesh data is sent. Whoever holds it owns its transform (SeveredPart.BeginHold asks for it), so
    /// the holder's hand and physics are what everyone sees. Removed at the end of the round, when eaten,
    /// or when its owner has too many (SeveredPart.MaxParts).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NetPart : RealtimeComponent<NetPartModel>, SeveredPart.INetLink
    {
        SeveredPart _part;
        bool _built, _removed;
        float _waitingSince = -1f;

        /// <summary>The spawner fills the model in (right after Realtime.Instantiate).</summary>
        public void Init(int victim, int kind, float cut, int round, Vector3 velocity)
        {
            if (model == null) return;
            model.victim = victim;
            model.kind = kind;
            model.cut = cut;
            model.round = round;
            model.velocity = velocity;
            model.ready = true;
            TakeOwnership(); // the spawner runs its first flight
        }

        void Update()
        {
            if (_built || _removed || model == null || !model.ready) return;
            var service = NetService.Instance;
            // A part from an earlier round (e.g. seen on joining): whoever finds it first removes it.
            if (service != null && service.CurrentRound >= 0 && model.round != service.CurrentRound) { Remove(); return; }

            var victim = OnlinePlay.Service != null ? OnlinePlay.Service.ParticipantFor(model.victim) : null;
            var baked = victim != null ? SeveredPart.BakePart(victim.avatar, (PartKind)model.kind, model.cut) : null;
            if (baked == null)
            {
                // That player hasn't shown up on this machine yet; give up after a few seconds.
                if (_waitingSince < 0f) _waitingSince = Time.time;
                if (Time.time - _waitingSince > 4f) gameObject.SetActive(false);
                return;
            }

            // Build the prop around this object's synced position (the mesh is centred on it).
            _part = SeveredPart.Dress(gameObject, (PartKind)model.kind, baked);
            _part.net = this;
            _built = true;
            var rb = GetComponent<Rigidbody>();
            var rt = GetComponent<RealtimeTransform>();
            bool mine = rt != null && rt.isOwnedLocallySelf;
            if (mine && rb != null) { rb.linearVelocity = model.velocity; rb.angularVelocity = Random.insideUnitSphere * 10f; }

            // A cut limb: everyone shows the matching stump on the victim.
            var kind = (PartKind)model.kind;
            if (kind == PartKind.LeftLimbCut || kind == PartKind.RightLimbCut)
                SeveredPart.MakeStump(victim.avatar, kind == PartKind.LeftLimbCut ? 0 : 1, model.cut);
        }

        // ---- SeveredPart.INetLink

        public void TakeOwnership()
        {
            var rt = GetComponent<RealtimeTransform>();
            if (rt != null) rt.RequestOwnership();
        }

        public bool OwnedLocally
        {
            get
            {
                var rt = GetComponent<RealtimeTransform>();
                return rt != null && rt.isOwnedLocallySelf;
            }
        }

        public void Remove()
        {
            if (_removed) return;
            _removed = true;
            if (realtimeView != null && realtimeView.realtime != null && realtimeView.realtime.connected) Realtime.Destroy(gameObject);
            else Destroy(gameObject);
        }
    }
}
#endif
