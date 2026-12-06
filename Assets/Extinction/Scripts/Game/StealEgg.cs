using Extinction.Lobby;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// An egg in Egg Steal. Sits in its nest; a turtle grabs it (flipper touch in VR, click in PC),
    /// carries it home; if the carrier is caught it drops and goes back to its nest after a while.
    /// </summary>
    public class StealEgg : MonoBehaviour, IPokeable
    {
        public enum EggState { InNest, Carried, Dropped, Delivered }

        public Transform nest;
        public float returnAfter = 10f;

        public EggState State { get; private set; } = EggState.InNest;
        public Participant Carrier { get; private set; }
        public int Index { get; set; }

        float _droppedAt;
        Vector3 _nestPos;
        Transform _follow;
        Vector3 _followOffset;

        void Awake() => _nestPos = transform.position;

        void OnTriggerEnter(Collider other)
        {
            var tip = other.GetComponent<Fingertip>();
            if (tip != null) Poke(tip);
        }

        public void Poke(Fingertip tip)
        {
            var manager = GameModeManager.Instance;
            var local = manager != null ? manager.LocalPlayer : null;
            if (local == null) return;
            if (TryPickUp(local, tip != null ? tip.transform : null) && tip != null) tip.Haptic();
        }

        public bool TryPickUp(Participant who, Transform hand = null)
        {
            var manager = GameModeManager.Instance;
            if (manager == null || manager.State != RoundState.Playing) return false;
            if (who.role != Role.Turtle || who.Caught || who.Carrying != null) return false;
            if (State != EggState.InNest && State != EggState.Dropped) return false;
            State = EggState.Carried;
            Carrier = who;
            who.Carrying = this;
            _follow = hand != null ? hand : (who.avatar != null && who.avatar.body != null ? who.avatar.body : who.transform);
            _followOffset = hand != null ? new Vector3(0f, 0f, 0.15f) : new Vector3(0f, 0.25f, 0.35f);
            Sfx.Play(Sfx.Pickup, transform.position);
            manager.OnEggPicked(this, who);
            return true;
        }

        public void Drop()
        {
            if (State != EggState.Carried) return;
            if (Carrier != null) Carrier.Carrying = null;
            var manager = GameModeManager.Instance;
            if (manager != null && Carrier != null) manager.OnEggDropped(this, Carrier);
            Carrier = null;
            _follow = null;
            State = EggState.Dropped;
            _droppedAt = Time.time;
            transform.position = new Vector3(transform.position.x, Mathf.Max(transform.position.y - 0.5f, GroundY(transform.position)), transform.position.z);
        }

        public void Deliver(Vector3 at)
        {
            if (Carrier != null) Carrier.Carrying = null;
            Carrier = null;
            _follow = null;
            State = EggState.Delivered;
            transform.position = at;
            Sfx.Play(Sfx.Jingle, at, 0.7f);
        }

        static float GroundY(Vector3 p) =>
            Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 10f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y + 0.2f : p.y;

        void Update()
        {
            switch (State)
            {
                case EggState.Carried:
                    if (_follow != null)
                        transform.position = _follow.TransformPoint(_followOffset);
                    break;
                case EggState.Dropped:
                    if (Time.time - _droppedAt > returnAfter)
                    {
                        State = EggState.InNest;
                        transform.position = _nestPos;
                        Dismember.Puff(_nestPos, 6);
                    }
                    break;
                case EggState.InNest:
                    transform.position = _nestPos + Vector3.up * (Mathf.Sin(Time.time * 2f + Index) * 0.04f);
                    break;
            }
        }
    }
}
