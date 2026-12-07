using System.Collections.Generic;
using Extinction.Online;
using Extinction.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Extinction.Game
{
    /// <summary>
    /// Picking people up and throwing them, for the local player. Added to the game-mode rig by PlayerRole.
    /// <list type="bullet">
    /// <item><b>Grab:</b> squeeze grip with a hand on (or next to) another turtle: AI or another player.
    /// The bird can grab turtles; turtles can grab each other. Nobody can grab the bird.
    /// PC mode: hold G with a turtle in front of you.</item>
    /// <item><b>Carry and throw:</b> they hang from your hand; let go of grip while swinging and they fly
    /// off with your hand's speed (capped at <see cref="MaxThrowSpeed"/>). PC: release G to throw forward.</item>
    /// <item><b>No escape:</b> a held turtle (AI or player) can't wiggle or struggle free. It stays held
    /// until the holder lets go or throws it, the bird rips or squeezes it, or the round ends.</item>
    /// <item><b>Bird squeeze:</b> a turtle the bird keeps hold of for <see cref="BirdSqueezeSeconds"/>
    /// (the shrike: <see cref="ShrikeSqueezeSeconds"/>) is caught. The shrike's impale makes it instant.</item>
    /// <item><b>Rip:</b> the bird grabbing a flipper and yanking it away rips it off (<see cref="ArmRip"/>).</item>
    /// </list>
    /// Online, each player only ever moves their own body: the grabber publishes "I'm holding client X
    /// with my left/right hand" on their network player, and X's own client sees that and hangs itself
    /// from the grabber's (synced) hand. Throws are counters, like catches.
    /// </summary>
    public class PlayerGrab : MonoBehaviour
    {
        /// <summary>Fastest anyone can be thrown (m/s).</summary>
        public const float MaxThrowSpeed = 9f;
        /// <summary>The bird catches a turtle it keeps hold of this long (s).</summary>
        public const float BirdSqueezeSeconds = 2.5f;
        /// <summary>The shrike's quicker squeeze (its fastSqueeze perk).</summary>
        public const float ShrikeSqueezeSeconds = 1.5f;
        /// <summary>How close (m) a VR hand must be to a body or flipper to grab it.</summary>
        const float GrabReach = 0.35f;

        public PlayerRole rig;

        /// <summary>Who I'm holding, and with what.</summary>
        class Hold
        {
            public Participant target;
            public XRNode hand;
            public bool flipper;         // holding a flipper rather than the body (bird: pull to rip)
            public int side;             // which flipper: 0 left, 1 right
            public Vector3 grabPoint;    // hand position when the grip closed
            public Vector3 offset;       // AI only: from the hand to the AI's root
            public float since;
            public float squeezeSeconds; // bird only: how long until the squeeze catches (0 = impaled, at once)
        }

        Hold _hold;
        readonly Dictionary<XRNode, bool> _gripWas = new Dictionary<XRNode, bool>();
        readonly Dictionary<XRNode, Queue<(Vector3 p, float t)>> _handTrail = new Dictionary<XRNode, Queue<(Vector3, float)>>();
        bool _pcGripWas;

        // ---- being held (online)
        NetPlayerRef _heldBy;
        float _ignoreGrabsUntil;

        public static PlayerGrab Local { get; private set; }
        public bool IsHeld => _heldBy.valid;
        /// <summary>True while holding anyone (the ability and other inputs can check this).</summary>
        public bool IsHolding => _hold != null;

        void OnEnable() => Local = this;
        void OnDisable() { if (Local == this) Local = null; Drop(Vector3.zero, false); }

        void Update()
        {
            var manager = GameModeManager.Instance;
            var me = rig != null ? rig.participant : null;
            bool playing = manager != null && manager.State == RoundState.Playing && me != null && !me.Caught && !rig.IsGhost;
            if (!playing) { if (_hold != null) Drop(Vector3.zero, false); SetHeldBy(default); return; }

            TrackHands();
            if (DesktopRig.PcModeActive) PcInput(me);
            else foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand }) VrInput(node, me);

            if (_hold != null) UpdateHold(manager, me);
            UpdateBeingHeld(me);
        }

        // ------------------------------------------------------------------ input

        void VrInput(XRNode node, Participant me)
        {
            var dev = InputDevices.GetDeviceAtXRNode(node);
            bool grip = dev.isValid && dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float g) && g > 0.6f;
            _gripWas.TryGetValue(node, out bool was);
            _gripWas[node] = grip;
            if (grip && !was && _hold == null && !IsHeld) TryGrab(me, node, HandPos(node), null);
            if (!grip && was && _hold != null && _hold.hand == node) Drop(HandVelocity(node), true);
        }

        void PcInput(Participant me)
        {
            bool grip = Keyboard.current != null && Keyboard.current.gKey.isPressed;
            if (grip && !_pcGripWas && _hold == null && !IsHeld)
            {
                var cam = Camera.main;
                if (cam != null) TryGrab(me, XRNode.RightHand, cam.transform.position + cam.transform.forward * 0.9f, new Ray(cam.transform.position, cam.transform.forward));
            }
            if (!grip && _pcGripWas && _hold != null)
            {
                var cam = Camera.main;
                Vector3 throwDir = cam != null ? cam.transform.forward : transform.forward;
                Drop(throwDir * 7f + Vector3.up * 2.5f, true);
            }
            _pcGripWas = grip;
        }

        /// <summary>Where a hand is: the physical hand in VR, a point in front of the camera in PC mode.</summary>
        Vector3 HandPos(XRNode node)
        {
            if (DesktopRig.PcModeActive)
            {
                var cam = Camera.main;
                return cam != null ? cam.transform.position + cam.transform.forward * 0.9f + Vector3.down * 0.15f : transform.position;
            }
            var arms = rig != null ? rig.arms : null;
            var hand = arms == null ? null : node == XRNode.LeftHand ? arms.leftHand : arms.rightHand;
            return hand != null ? hand.HandPosition : transform.position;
        }

        /// <summary>Remembers each hand's last few positions, for throw speed and rip pulls.</summary>
        void TrackHands()
        {
            foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                if (!_handTrail.TryGetValue(node, out var q)) _handTrail[node] = q = new Queue<(Vector3, float)>();
                q.Enqueue((HandPos(node), Time.time));
                while (q.Count > 6) q.Dequeue();
            }
        }

        Vector3 HandVelocity(XRNode node)
        {
            if (!_handTrail.TryGetValue(node, out var q) || q.Count < 2) return Vector3.zero;
            (Vector3 p, float t) first = default, last = default;
            bool any = false;
            foreach (var e in q) { if (!any) { first = e; any = true; } last = e; }
            float dt = last.t - first.t;
            return dt > 1e-4f ? (last.p - first.p) / dt : Vector3.zero;
        }

        // ------------------------------------------------------------------ grabbing

        /// <summary>Who can I grab? Turtles only (the bird can't be grabbed), not myself, not caught ones.</summary>
        static bool Grabbable(Participant p, Participant me) =>
            p != null && p != me && p.role == Role.Turtle && !p.Caught && p.isActiveAndEnabled && p.avatar != null;

        void TryGrab(Participant me, XRNode node, Vector3 handPos, Ray? pcRay)
        {
            Participant best = null;
            float bestD = float.MaxValue;
            bool bestFlipper = false;
            int bestSide = 0;
            foreach (var p in Participant.All)
            {
                if (!Grabbable(p, me)) continue;
                var a = p.avatar;
                // Grab points: the body, and each flipper.
                var points = new (Vector3 at, bool flipper, int side)[]
                {
                    (a.body != null ? a.body.position : p.Position + Vector3.up * 0.4f, false, 0),
                    (a.leftFlipper != null ? a.leftFlipper.position : p.Position, true, 0),
                    (a.rightFlipper != null ? a.rightFlipper.position : p.Position, true, 1),
                };
                foreach (var (at, flipper, side) in points)
                {
                    if (flipper && ArmRip.HasLost(p, side)) continue;
                    float d = pcRay.HasValue
                        ? DistanceToRay(at, pcRay.Value, 2.6f)
                        : (at - handPos).magnitude;
                    float reach = pcRay.HasValue ? 0.6f : GrabReach;
                    if (d < reach && d < bestD) { bestD = d; best = p; bestFlipper = flipper; bestSide = side; }
                }
            }
            if (best == null) return;

            // Turtles can't rip: a turtle grabbing a flipper just holds the whole turtle.
            if (me.role != Role.Bird) bestFlipper = false;
            // The shrike's impale (its special move, a moment ago): this grab catches at once.
            bool impaled = me.role == Role.Bird && PlayerAbility.ImpaleActive;
            if (impaled && PlayerAbility.Local != null) PlayerAbility.Local.ImpaleUntil = 0f; // one grab per stab
            float squeeze = impaled ? 0f : me.role == Role.Bird && BirdKinds.Current(me).fastSqueeze ? ShrikeSqueezeSeconds : BirdSqueezeSeconds;
            _hold = new Hold
            {
                target = best,
                hand = node,
                flipper = bestFlipper,
                side = bestSide,
                grabPoint = handPos,
                since = Time.time,
                squeezeSeconds = squeeze,
            };
            Feedback.Pickup();
            Sfx.Play(Sfx.Thud, handPos, 0.8f, 0.8f);

            if (best.isAI)
            {
                // Hang the AI from the hand: stop its brain and navigation while held.
                var agent = best.GetComponent<NavMeshAgent>();
                if (agent != null) agent.enabled = false;
                var ai = best.GetComponent<TurtleAI>();
                if (ai != null) ai.enabled = false;
                var thrown = best.GetComponent<ThrownCreature>();
                if (thrown != null) thrown.Cancel(); // caught again mid-flight
                _hold.offset = best.transform.position - handPos;
            }
            else if (OnlinePlay.InMatch) OnlinePlay.Service.ReportGrab(best, node == XRNode.LeftHand ? 0 : 1);
        }

        static float DistanceToRay(Vector3 p, Ray ray, float maxAlong)
        {
            float along = Vector3.Dot(p - ray.origin, ray.direction);
            if (along < 0f || along > maxAlong) return float.MaxValue;
            return (ray.origin + ray.direction * along - p).magnitude;
        }

        void UpdateHold(GameModeManager manager, Participant me)
        {
            var h = _hold;
            if (h.target == null || h.target.Caught || !h.target.isActiveAndEnabled) { Drop(Vector3.zero, false); return; }
            Vector3 hand = HandPos(h.hand);

            // Bird yanking a flipper: pull far enough away from where you grabbed and it rips off.
            if (h.flipper && me.role == Role.Bird)
            {
                float pull = (hand - h.grabPoint).magnitude;
                float need = BirdKinds.Current(me).ripPull;
                if (DesktopRig.PcModeActive && Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) pull = need; // PC: F rips
                if (pull >= need)
                {
                    var target = h.target;
                    int side = h.side;
                    Drop(Vector3.zero, false); // let go first (an AI gets its legs back, a player is told they're free)
                    ArmRip.Rip(target, side, me, hand);
                    return;
                }
            }

            // An AI hangs from the hand (a player hangs itself from our synced hand on its own machine).
            if (h.target.isAI) h.target.transform.position = hand + h.offset;

            // The bird squeezes: hold on long enough and it's a catch.
            if (me.role == Role.Bird && Time.time - h.since >= h.squeezeSeconds)
            {
                var target = h.target;
                Drop(Vector3.zero, false);
                manager.Catch(target, hand, me);
            }
        }

        /// <summary>Lets go: with a throw velocity, or just drops (velocity zero / not thrown).</summary>
        void Drop(Vector3 velocity, bool thrown)
        {
            var h = _hold;
            _hold = null;
            if (h == null || h.target == null) return;
            if (velocity.magnitude > MaxThrowSpeed) velocity = velocity.normalized * MaxThrowSpeed;
            if (thrown && velocity.magnitude > 2f) Sfx.Play(Sfx.Screech, h.target.Position, 0.25f, 2f); // a little "whee"

            if (h.target.isAI)
            {
                var fly = h.target.GetComponent<ThrownCreature>();
                if (fly == null) fly = h.target.gameObject.AddComponent<ThrownCreature>();
                fly.Launch(velocity);
            }
            else if (OnlinePlay.InMatch) OnlinePlay.Service.ReportThrow(h.target, velocity);
        }

        // ------------------------------------------------------------------ being held (online)

        void UpdateBeingHeld(Participant me)
        {
            if (!OnlinePlay.InMatch) { SetHeldBy(default); return; }

            // Thrown: the holder let go of us with some speed (they name us as the throw's target).
            if (OnlinePlay.Service.TryTakeThrow(out Vector3 throwVel))
            {
                SetHeldBy(default);
                if (throwVel.magnitude > MaxThrowSpeed) throwVel = throwVel.normalized * MaxThrowSpeed;
                rig.Boost(throwVel, 0.2f);
                _ignoreGrabsUntil = Time.time + 0.3f;
                return;
            }

            var by = OnlinePlay.Service.HeldBy(out Transform hand);

            if (Time.time < _ignoreGrabsUntil) by = default;
            SetHeldBy(by);
            if (!_heldBy.valid || hand == null) return;

            // Hang from their hand: our body (just under the head) goes where their hand is. There's no
            // struggling free: we stay put until they let go, throw us, or the round ends.
            Vector3 body = rig.head != null ? rig.head.position + Vector3.down * 0.4f : transform.position;
            rig.MoveBy(hand.position - body);
        }

        void SetHeldBy(NetPlayerRef by)
        {
            if (by.valid == _heldBy.valid && by.clientId == _heldBy.clientId) return;
            bool wasHeld = _heldBy.valid;
            _heldBy = by;
            if (rig != null) rig.SetHeld(by.valid);
            if (by.valid && !wasHeld)
            {
                Feedback.Caught();
                Hud.Show("GRABBED!", "you can't get free", UI.UiTheme.Coral, 1.5f);
            }
        }
    }

    /// <summary>A network player, by client id (what IOnlineService.HeldBy returns). Default = nobody.</summary>
    public struct NetPlayerRef
    {
        public bool valid;
        public int clientId;
        public NetPlayerRef(int clientId) { valid = true; this.clientId = clientId; }
    }

    /// <summary>
    /// An AI turtle that was thrown: a temporary rigidbody flies it; once it has landed and settled it
    /// snaps back onto the navmesh and its brain switches back on.
    /// </summary>
    public class ThrownCreature : MonoBehaviour
    {
        Rigidbody _rb;
        SphereCollider _col;
        float _launchedAt;

        public void Launch(Vector3 velocity)
        {
            _col = gameObject.AddComponent<SphereCollider>();
            _col.radius = 0.3f;
            _col.center = new Vector3(0f, 0.35f, 0f);
            _rb = gameObject.AddComponent<Rigidbody>();
            _rb.mass = 20f;
            _rb.freezeRotation = true;
            _rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _rb.linearVelocity = velocity;
            _launchedAt = Time.time;
        }

        /// <summary>Grabbed again mid-flight: drop the physics without landing (the grabber holds it now).</summary>
        public void Cancel()
        {
            if (_rb != null) Destroy(_rb);
            if (_col != null) Destroy(_col);
            _rb = null;
            Destroy(this);
        }

        void FixedUpdate()
        {
            if (_rb == null) return;
            bool settled = Time.time - _launchedAt > 0.4f && _rb.linearVelocity.magnitude < 0.6f;
            if (!settled && Time.time - _launchedAt < 4f) return;
            Land();
        }

        void Land()
        {
            Destroy(_rb);
            Destroy(_col);
            var agent = GetComponent<NavMeshAgent>();
            var p = GetComponent<Participant>();
            if (agent != null && p != null && !p.Caught && NavMesh.SamplePosition(transform.position, out var hit, 6f, NavMesh.AllAreas))
            {
                agent.enabled = true;
                agent.Warp(hit.position);
                var ai = GetComponent<TurtleAI>();
                if (ai != null) ai.enabled = true;
            }
            Dismember.Puff(transform.position, 4);
            Destroy(this);
        }
    }
}
