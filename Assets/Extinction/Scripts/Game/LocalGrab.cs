using System.Collections.Generic;
using Extinction.Audio;
using Extinction.Movement;
using Extinction.Player;
using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Game
{
    /// <summary>
    /// What the local player's hands do in a match. Grab by touch: hold grip (VR) or keep that arm out (PC: its
    /// mouse button), and the first turtle or severed part the hand touches is grabbed. Each hand holds one thing.
    /// <list type="bullet">
    /// <item><b>Carry and throw:</b> it follows your hand; let go while swinging to throw it (speed capped).
    /// Held turtles can't struggle free.</item>
    /// <item><b>Rip (the bird):</b> touching a turtle's arm holds that arm; pull your hand away past
    /// <see cref="RipPull"/> and it tears off exactly where you grabbed it.</item>
    /// <item><b>Squeeze (the bird):</b> holding a turtle by the body for <see cref="Squeeze"/> seconds catches it.</item>
    /// <item><b>Eat:</b> hold a severed part to your mouth for a moment. PC: scroll the arm all the way in.</item>
    /// </list>
    /// No grab keys and no rip keys: it's all hands, in VR and on PC.
    /// </summary>
    public class LocalGrab : MonoBehaviour
    {
        public PlayerRig rig;
        public const float Reach = 0.22f, PartReach = 0.16f, RipPull = 0.38f, Squeeze = 2.5f, MaxThrow = 9f;

        class Hold
        {
            public Creature who;      // a turtle...
            public Severed part;      // ...or a part
            public bool arm;          // holding an arm (the bird can rip it)
            public int armSide;
            public float cut;         // where along the arm it was grabbed
            public Vector3 grabbedAt, offset;
            public Quaternion turn;
            public float since, atMouth;
        }

        readonly Hold[] _holds = new Hold[2];
        readonly float[] _again = new float[2];
        readonly Queue<(Vector3, float)>[] _trail = { new Queue<(Vector3, float)>(), new Queue<(Vector3, float)>() };

        Creature Me => Match.Current != null ? Match.Current.Local : null;

        void Update()
        {
            var match = Match.Current;
            var me = Me;
            if (match == null || !match.Playing || me == null || me.Caught || rig == null)
            {
                for (int i = 0; i < 2; i++) Release(i, false);
                return;
            }
            HangIfHeld(me);
            for (int side = 0; side < 2; side++)
            {
                var hand = rig.Hand(side);
                Track(side, hand.transform.position);
                bool grip = Grip(side);
                if (_holds[side] != null)
                {
                    if (!grip) Release(side, true);
                    else Carry(side, hand, match, me);
                }
                else if (grip && Time.time >= _again[side] && !me.LostArm(side) && !me.Held) TryGrab(side, hand, me);
                hand.CanPlant = _holds[side] == null && !me.LostArm(side); // a full hand doesn't push off things
            }
        }

        /// <summary>
        /// Held (by the bird bot's talons, or by another player's hand online): you dangle from that hand, no
        /// struggling free, until they let go, throw you, rip you or squeeze you.
        /// </summary>
        void HangIfHeld(Creature me)
        {
            rig.SetControl(!me.Held);
            if (!me.Held || me.HeldBy == null) return;
            rig.Body.position = me.HeldBy.position - Vector3.up * 0.7f * rig.Size;
            rig.Body.linearVelocity = Vector3.zero;
        }

        bool Grip(int side)
        {
            if (!rig.IsVr) return rig.Pc != null && rig.Pc.ArmOut(side);
            var dev = InputDevices.GetDeviceAtXRNode(side == 0 ? XRNode.LeftHand : XRNode.RightHand);
            return dev.isValid && dev.TryGetFeatureValue(CommonUsages.grip, out float g) && g > 0.55f;
        }

        void Track(int side, Vector3 p)
        {
            var q = _trail[side];
            q.Enqueue((p, Time.time));
            while (q.Count > 6) q.Dequeue();
        }

        Vector3 Swing(int side)
        {
            (Vector3 p, float t) first = default, last = default;
            bool any = false;
            foreach (var e in _trail[side]) { if (!any) { first = e; any = true; } last = e; }
            float dt = last.t - first.t;
            return dt > 1e-4f ? (last.p - first.p) / dt : Vector3.zero;
        }

        // ------------------------------------------------------------------ grabbing

        void TryGrab(int side, ArmHand hand, Creature me)
        {
            Vector3 p = hand.transform.position;
            // A severed part in reach?
            foreach (var part in Severed.All)
                if (part != null && !part.Held && part.DistanceTo(p) < PartReach)
                {
                    part.Pick();
                    _holds[side] = new Hold { part = part, grabbedAt = p, offset = part.transform.position - p, turn = Quaternion.Inverse(hand.transform.rotation) * part.transform.rotation, since = Time.time };
                    Sfx.Play(Sfx.Thud, p, 0.5f, 1.3f);
                    return;
                }
            // A turtle in reach? Nearest of: its body, or one of its arms (a segment from shoulder to hand).
            Creature best = null;
            float bestD = Reach;
            bool arm = false;
            int armSide = 0;
            foreach (var c in Creature.All)
            {
                if (c == me || c.role != Role.Turtle || c.Caught || c.avatar == null || AlreadyHeld(c)) continue;
                var a = c.avatar;
                float d = Mathf.Max(0f, (a.body.position - p).magnitude - 0.28f);
                if (d < bestD) { bestD = d; best = c; arm = false; }
                for (int s = 0; s < 2; s++)
                {
                    if (c.LostArm(s)) continue;
                    float da = Segment(p, a.Shoulder(s).position, a.Hand(s).position);
                    if (da < bestD) { bestD = da; best = c; arm = true; armSide = s; }
                }
            }
            if (best == null) return;
            var h = new Hold { who = best, arm = arm && me.role == Role.Bird, armSide = armSide, grabbedAt = p, since = Time.time };
            if (h.arm) h.cut = Severed.CutPoint(best.avatar, armSide, p); // the cut goes exactly where the hand is
            h.offset = best.transform.position - p;
            _holds[side] = h;
            best.Held = true;
            if (!best.isBot && !best.isLocal) Match.Online?.ReportGrab(best, side);
            Sfx.Play(Sfx.Thud, p, 0.8f, 0.85f);
            Sfx.Play(Sfx.Grunt, best.Position + Vector3.up * 0.8f, 0.7f, 1.2f);
            Rumble(side, 0.5f);
        }

        bool AlreadyHeld(Creature c)
        {
            foreach (var h in _holds) if (h != null && h.who == c) return true;
            return c.Held;
        }

        static float Segment(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (a + ab * t - p).magnitude;
        }

        // ------------------------------------------------------------------ holding

        void Carry(int side, ArmHand hand, Match match, Creature me)
        {
            var h = _holds[side];
            Vector3 p = hand.transform.position;
            if (h.part != null)
            {
                h.offset = Vector3.Lerp(h.offset, Vector3.zero, 1f - Mathf.Exp(-12f * Time.deltaTime)); // slides into the palm
                h.part.Follow(p + h.offset, hand.transform.rotation * h.turn);
                Vector3 mouth = rig.Head.position + rig.Head.forward * 0.08f * rig.Size - rig.Head.up * 0.1f * rig.Size;
                h.atMouth = h.part.DistanceTo(mouth) < 0.12f ? h.atMouth + Time.deltaTime : 0f;
                if (h.atMouth > 0.3f)
                {
                    var part = h.part;
                    _holds[side] = null;
                    part.Eat(rig.Avatar, mouth);
                    Rumble(side, 0.6f);
                }
                return;
            }
            if (h.who == null || h.who.Caught) { _holds[side] = null; return; }

            // The bird pulling an arm: far enough and it rips off where it was grabbed.
            if (h.arm && (p - h.grabbedAt).magnitude > RipPull)
            {
                var victim = h.who;
                victim.Held = false;
                if (!victim.isBot && !victim.isLocal) Match.Online?.ReportRelease(victim, Vector3.zero);
                _holds[side] = null;
                _again[side] = Time.time + 0.4f;
                match.Rip(victim, h.armSide, h.cut, me, p - h.grabbedAt);
                Rumble(side, 1f);
                return;
            }
            // Bots hang from the hand (other players hang themselves from our synced hand on their own machine).
            if (h.who.isBot) h.who.transform.position = p + h.offset;
            // The bird's squeeze.
            if (me.role == Role.Bird && !h.arm && Time.time - h.since > Squeeze)
            {
                var victim = h.who;
                victim.Held = false;
                if (!victim.isBot && !victim.isLocal) Match.Online?.ReportRelease(victim, Vector3.zero);
                _holds[side] = null;
                match.Catch(victim, me);
                Rumble(side, 1f);
            }
        }

        void Release(int side, bool thrown)
        {
            var h = _holds[side];
            _holds[side] = null;
            if (h == null) return;
            _again[side] = Time.time + 0.35f;
            Vector3 v = thrown ? Vector3.ClampMagnitude(Swing(side) + (rig.IsVr ? Vector3.zero : rig.Head.forward * 4f + Vector3.up * 1.5f), MaxThrow) : Vector3.zero;
            if (h.part != null) { h.part.Drop(v); return; }
            if (h.who == null) return;
            h.who.Held = false;
            if (h.who.isBot && v.magnitude > 1.5f) Thrown.Launch(h.who, v);
            if (!h.who.isBot && !h.who.isLocal) Match.Online?.ReportRelease(h.who, v);
            if (v.magnitude > 2f) Sfx.Play(Sfx.Grunt, h.who.Position + Vector3.up * 0.6f, 0.8f, 1.4f);
        }

        void Rumble(int side, float strength)
        {
            var dev = InputDevices.GetDeviceAtXRNode(side == 0 ? XRNode.LeftHand : XRNode.RightHand);
            if (dev.isValid) dev.SendHapticImpulse(0u, strength, 0.12f);
        }
    }

    /// <summary>A thrown bot: flies on a temporary rigidbody, then lands back on its feet and its navmesh.</summary>
    public class Thrown : MonoBehaviour
    {
        Rigidbody _rb;
        float _t;

        public static void Launch(Creature c, Vector3 velocity)
        {
            var t = Severed.Get<Thrown>(c.gameObject);
            t._rb = Severed.Get<Rigidbody>(c.gameObject);
            t._rb.isKinematic = false;
            t._rb.freezeRotation = true;
            t._rb.linearVelocity = velocity;
            var col = Severed.Get<SphereCollider>(c.gameObject);
            col.radius = 0.3f;
            col.center = Vector3.up * 0.35f;
            c.Held = true; // the bot's brain waits while it flies
            t._t = 0f;
        }

        void FixedUpdate()
        {
            if (_rb == null) return;
            _t += Time.fixedDeltaTime;
            if (_t < 0.4f || (_rb.linearVelocity.magnitude > 0.5f && _t < 4f)) return;
            Destroy(_rb);
            Destroy(GetComponent<SphereCollider>());
            var c = GetComponent<Creature>();
            if (c != null) c.Held = false;
            Destroy(this);
        }
    }
}
