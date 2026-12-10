#if NORMCORE
using Extinction.Game;
using Normal.Realtime;
using UnityEngine;

namespace Extinction.Net
{
    /// <summary>A severed part, as everyone sees it.</summary>
    [RealtimeModel]
    public partial class NetPartModel
    {
        [RealtimeProperty(1, true, true)] int _victim;   // client id of the creature it came from
        [RealtimeProperty(2, true, true)] int _kind;     // PartKind
        [RealtimeProperty(3, true, true)] float _cut;    // arm cuts: where along the arm
        [RealtimeProperty(4, true, true)] int _round;    // the room round it belongs to
        [RealtimeProperty(5, true, true)] Vector3 _velocity;
        [RealtimeProperty(6, true, true)] bool _ready;   // set last, once the rest is filled in
    }

    /// <summary>
    /// A severed part online (prefab Resources/ExtNetPart: RealtimeView, RealtimeTransform, Rigidbody). The model only
    /// says whose part it is, which part and where it was cut; every machine builds the mesh from its own copy of
    /// that creature, so no mesh data is sent. Whoever holds it owns its transform; whoever eats it removes it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NetPart : RealtimeComponent<NetPartModel>
    {
        bool _built, _gone;
        float _waiting = -1f;

        public void Init(int victim, PartKind kind, float cut, int round, Vector3 velocity)
        {
            model.victim = victim; model.kind = (int)kind; model.cut = cut; model.round = round; model.velocity = velocity;
            model.ready = true;
            GetComponent<RealtimeTransform>().RequestOwnership(); // the spawner flies it first
        }

        void Update()
        {
            if (_built || _gone || model == null || !model.ready) return;
            var svc = NetService.Instance;
            if (svc != null && svc.Round >= 0 && model.round != svc.Round) { Remove(); return; } // from an old round
            var victim = svc != null ? svc.CreatureFor(model.victim) : null;
            Slicer.Piece piece = null;
            var kind = (PartKind)model.kind;
            if (victim != null && victim.avatar != null)
                piece = kind == PartKind.LeftLimbCut || kind == PartKind.RightLimbCut
                    ? Severed.CutArm(victim.avatar, kind == PartKind.LeftLimbCut ? 0 : 1, model.cut) // also puts the stump on, on this machine
                    : Severed.Whole(victim.avatar, kind, true);
            if (piece == null)
            {
                if (_waiting < 0f) _waiting = Time.time;
                if (Time.time - _waiting > 4f) gameObject.SetActive(false); // that player isn't here (yet): give up
                return;
            }
            var part = Severed.Dress(gameObject, kind, piece);
            part.RemoveHook = _ => Remove();
            part.TakeOwnership = _ => GetComponent<RealtimeTransform>().RequestOwnership();
            if (GetComponent<RealtimeTransform>().isOwnedLocallySelf) part.Body.linearVelocity = model.velocity;
            _built = true;
        }

        public void Remove()
        {
            if (_gone) return;
            _gone = true;
            if (realtimeView != null && realtimeView.realtime != null && realtimeView.realtime.connected) Realtime.Destroy(gameObject);
            else Destroy(gameObject);
        }
    }
}
#endif
