using System.Collections.Generic;
using Extinction.Online;
using Extinction.Player;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.XR;

namespace Extinction.Game
{
    /// <summary>
    /// Picking people and severed parts up, throwing them, ripping limbs and eating parts, for the local
    /// player. Added to the game-mode rig by PlayerRole. Each hand holds one thing.
    /// <list type="bullet">
    /// <item><b>Grab by touch:</b> hold grip (VR) or hold a mouse button (PC: left button = left arm, right
    /// button = right arm, see DesktopRig) and touch a turtle (AI or player) or a severed part with that hand.
    /// There are no grab keys. The bird can grab turtles; turtles can grab each other; nobody can grab the bird.</item>
    /// <item><b>Carry and throw:</b> what you hold follows your hand; let go while swinging and it flies off
    /// with your hand's speed (capped at <see cref="MaxThrowSpeed"/>).</item>
    /// <item><b>Rip:</b> the bird touching a turtle's arm or flipper holds that limb; pulling the hand away
    /// past the bird's <c>ripPull</c> rips it off, cut exactly where it was grabbed (<see cref="ArmRip"/>).
    /// No rip key. Offline, the ripped limb stays in the bird's hand.</item>
    /// <item><b>Eat:</b> hold a severed part to your mouth for a moment and it's eaten (<see cref="Chomp"/>).
    /// PC: scroll the mouse wheel to pull the arm in to your mouth.</item>
    /// <item><b>No escape:</b> a held turtle can't struggle free. It stays held until the holder lets go or
    /// throws it, the bird rips or squeezes it, or the round ends.</item>
    /// <item><b>Bird squeeze:</b> a turtle the bird keeps hold of (by the body) for <see cref="BirdSqueezeSeconds"/>
    /// (the shrike: <see cref="ShrikeSqueezeSeconds"/>) is caught. The shrike's impale makes it instant.</item>
    /// </list>
    /// Online, each player only ever moves their own body: the grabber publishes "I'm holding client X
    /// with my left/right hand" on their network player, and X's own client sees that and hangs itself
    /// from the grabber's (synced) hand. Throws are counters, like catches. Severed parts are network
    /// objects; the holder takes over their transform.
    /// </summary>
    public class PlayerGrab : MonoBehaviour
    {
        /// <summary>Fastest anyone can be thrown (m/s).</summary>
        public const float MaxThrowSpeed = 9f;
        /// <summary>The bird catches a turtle it keeps hold of this long (s).</summary>
        public const float BirdSqueezeSeconds = 2.5f;
        /// <summary>The shrike's quicker squeeze (its fastSqueeze perk).</summary>
        public const float ShrikeSqueezeSeconds = 1.5f;
        /// <summary>How close (m) a hand must be to a turtle's body, arm or flipper to grab it.</summary>
        const float GrabReach = 0.3f;
        /// <summary>How close (m) a hand must be to a severed part's surface to pick it up.</summary>
        const float PartReach = 0.14f;
        /// <summary>Rough radius of a turtle's body around its centre (touching closer than this is touching it).</summary>
        const float BodyRadius = 0.28f;
        /// <summary>Hold a part this close (m) to your mouth for <see cref="EatSeconds"/> and it's eaten.</summary>
        const float MouthReach = 0.13f;
        const float EatSeconds = 0.3f;
        /// <summary>After letting go, that hand won't grab again for this long (so a throw doesn't re-grab).</summary>
        const float RegrabDelay = 0.35f;

        public PlayerRole rig;

        /// <summary>What one hand is holding.</summary>
        class Hold
        {
            public Participant target;   // a turtle...
            public SeveredPart part;     // ...or a severed part
            public XRNode hand;
            public bool limb;            // holding an arm/flipper rather than the body (bird: pull to rip)
            public int side;             // which limb: 0 left, 1 right
            public float cut;            // where along that arm it was grabbed (0 shoulder, 1 flipper)
            public Vector3 grabPoint;    // hand position when the grip closed
            public Vector3 offset;       // AI / part: from the hand to the held thing
            public float since;
            public float squeezeSeconds; // bird only: how long until the squeeze catches (0 = impaled, at once)
            public float atMouth;        // parts: how long it has been held at the mouth
            public Quaternion turn;      // parts: its rotation relative to the hand
        }

        static readonly XRNode[] Hands = { XRNode.LeftHand, XRNode.RightHand };
        readonly Hold[] _holds = new Hold[2];
        readonly float[] _regrabAt = new float[2];
        readonly Dictionary<XRNode, Queue<(Vector3 p, float t)>> _handTrail = new Dictionary<XRNode, Queue<(Vector3, float)>>();

        // ---- being held (online)
        NetPlayerRef _heldBy;
        float _ignoreGrabsUntil;

        public static PlayerGrab Local { get; private set; }
        public bool IsHeld => _heldBy.valid;
        /// <summary>True while either hand holds anything (the ability and other inputs can check this).</summary>
        public bool IsHolding => _holds[0] != null || _holds[1] != null;

        static int Index(XRNode node) => node == XRNode.LeftHand ? 0 : 1;

        void OnEnable() => Local = this;
        void OnDisable()
        {
            if (Local == this) Local = null;
            for (int i = 0; i < 2; i++) Drop(i, Vector3.zero, false);
        }

        void Update()
        {
            var manager = GameModeManager.Instance;
            var me = rig != null ? rig.participant : null;
            bool playing = manager != null && manager.State == RoundState.Playing && me != null && !me.Caught && !rig.IsGhost;
            if (!playing) { for (int i = 0; i < 2; i++) Drop(i, Vector3.zero, false); SetHeldBy(default); return; }

            TrackHands();
            foreach (var node in Hands) HandInput(node, me);
            for (int i = 0; i < 2; i++) if (_holds[i] != null) UpdateHold(i, manager, me);
            UpdateBeingHeld(me);
        }

        // ------------------------------------------------------------------ input

        /// <summary>Is this hand trying to hold? VR: grip squeezed. PC: that mouse button held (DesktopRig).</summary>
        static bool GripHeld(XRNode node)
        {
            if (DesktopRig.PcModeActive)
                return DesktopRig.Active != null && DesktopRig.Active.ArmDeployed(Index(node));
            var dev = InputDevices.GetDeviceAtXRNode(node);
            return dev.isValid && dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.grip, out float g) && g > 0.6f;
        }

        void HandInput(XRNode node, Participant me)
        {
            int i = Index(node);
            bool grip = GripHeld(node);
            if (_holds[i] != null)
            {
                if (!grip) Drop(i, ThrowVelocity(node), true);
                return;
            }
            // Touching grabs: while the grip is held, the first thing the hand touches is taken.
            if (grip && !IsHeld && Time.time >= _regrabAt[i]) TryGrab(me, node, HandPos(node));
        }

        /// <summary>How fast a let-go throws: the hand's swing (PC: plus a forward toss along the view).</summary>
        Vector3 ThrowVelocity(XRNode node)
        {
            Vector3 v = HandVelocity(node);
            if (DesktopRig.PcModeActive)
            {
                var cam = Camera.main;
                if (cam != null) v = v * 0.6f + cam.transform.forward * 5f + Vector3.up * 1.5f;
            }
            return v;
        }

        /// <summary>Where a hand is: the physical hand (VR), or the deployed or resting PC arm.</summary>
        Vector3 HandPos(XRNode node)
        {
            if (DesktopRig.PcModeActive && DesktopRig.Active != null) return DesktopRig.Active.HandPosition(Index(node));
            var arms = rig != null ? rig.arms : null;
            var hand = arms == null ? null : node == XRNode.LeftHand ? arms.leftHand : arms.rightHand;
            return hand != null ? hand.HandPosition : transform.position;
        }

        /// <summary>Which way a hand is turned (the same hand objects in VR and PC mode).</summary>
        Quaternion HandRot(XRNode node)
        {
            var desk = DesktopRig.PcModeActive ? DesktopRig.Active : null;
            var arms = rig != null ? rig.arms : null;
            var hand = desk != null ? (node == XRNode.LeftHand ? desk.leftHand : desk.rightHand)
                : arms == null ? null : node == XRNode.LeftHand ? arms.leftHand : arms.rightHand;
            return hand != null ? hand.transform.rotation : transform.rotation;
        }

        /// <summary>Where the local player's mouth is (just under and in front of the eyes).</summary>
        Vector3 MouthPos()
        {
            Transform eyes = rig != null && rig.head != null ? rig.head : Camera.main != null ? Camera.main.transform : transform;
            return eyes.position + eyes.forward * 0.08f - eyes.up * 0.07f;
        }

        /// <summary>Remembers each hand's last few positions, for throw speed.</summary>
        void TrackHands()
        {
            foreach (var node in Hands)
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

        /// <summary>Am I already holding this turtle with the other hand (or holding another player)?</summary>
        bool AlreadyHolding(Participant p, int exceptHand)
        {
            for (int i = 0; i < 2; i++)
            {
                if (i == exceptHand || _holds[i] == null || _holds[i].target == null) continue;
                if (_holds[i].target == p) return true;
                if (!p.isAI && !_holds[i].target.isAI) return true; // online: one held player at a time
            }
            return false;
        }

        /// <summary>
        /// How far a hand is from touching a turtle, and which bit is nearest: its body, or an arm (the
        /// segment from shoulder to flipper; a lost arm doesn't count).
        /// </summary>
        static float Touch(Participant p, Vector3 hand, out bool limb, out int side)
        {
            var a = p.avatar;
            limb = false; side = 0;
            Vector3 body = a.body != null ? a.body.position : p.Position + Vector3.up * 0.4f;
            float best = Mathf.Max(0f, (body - hand).magnitude - BodyRadius);
            for (int s = 0; s < 2; s++)
            {
                if (ArmRip.HasLost(p, s)) continue;
                var sh = s == 0 ? a.leftShoulder : a.rightShoulder;
                var fl = s == 0 ? a.leftFlipper : a.rightFlipper;
                if (fl == null) continue;
                Vector3 from = sh != null ? sh.position : body;
                float d = SegmentDistance(hand, from, fl.position + (fl.position - from).normalized * 0.08f); // a little past the flipper's pivot
                if (d < best) { best = d; limb = true; side = s; }
            }
            return best;
        }

        static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector3 ab = b - a;
            float t = ab.sqrMagnitude > 1e-8f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / ab.sqrMagnitude) : 0f;
            return (a + ab * t - p).magnitude;
        }

        /// <summary>
        /// PC arms: how far along a look ray the arm should stop because it reaches something grabbable
        /// (a turtle or a severed part), so a reaching hand lands on it instead of passing through. Null = nothing.
        /// </summary>
        public static float? GrabStopAlong(Ray ray, float maxDistance)
        {
            var me = Local != null && Local.rig != null ? Local.rig.participant : null;
            float? best = null;
            void Consider(Vector3 at, float radius)
            {
                float along = Vector3.Dot(at - ray.origin, ray.direction);
                if (along < 0.1f || along > maxDistance + radius) return;
                if ((ray.origin + ray.direction * along - at).magnitude > radius) return;
                float stop = Mathf.Max(0.1f, along - radius * 0.5f);
                if (best == null || stop < best) best = stop;
            }
            foreach (var p in Participant.All)
            {
                if (!Grabbable(p, me)) continue;
                var a = p.avatar;
                Consider(a.body != null ? a.body.position : p.Position + Vector3.up * 0.4f, BodyRadius + 0.1f);
                for (int s = 0; s < 2; s++)
                {
                    var fl = s == 0 ? a.leftFlipper : a.rightFlipper;
                    if (fl != null && !ArmRip.HasLost(p, s)) Consider(fl.position, 0.16f);
                }
            }
            foreach (var part in SeveredPart.All)
                if (part != null && !part.Held) Consider(part.transform.position, 0.15f);
            return best;
        }

        void TryGrab(Participant me, XRNode node, Vector3 handPos)
        {
            int i = Index(node);
            // The nearest thing the hand touches: a turtle (body or limb) or a severed part.
            Participant best = null;
            SeveredPart bestPart = null;
            float bestD = float.MaxValue;
            bool bestLimb = false;
            int bestSide = 0;
            foreach (var p in Participant.All)
            {
                if (!Grabbable(p, me) || AlreadyHolding(p, i)) continue;
                float d = Touch(p, handPos, out bool limb, out int side);
                if (d < GrabReach && d < bestD) { bestD = d; best = p; bestLimb = limb; bestSide = side; }
            }
            foreach (var part in SeveredPart.All)
            {
                if (part == null || part.Held) continue;
                float d = part.DistanceTo(handPos);
                if (d < PartReach && d < bestD) { bestD = d; best = null; bestPart = part; }
            }
            if (bestPart != null) { HoldPart(i, node, bestPart, handPos); return; }
            if (best == null) return;

            // Only the bird rips: a turtle grabbing an arm just holds the whole turtle.
            if (me.role != Role.Bird) bestLimb = false;
            // The shrike's impale (its special move, a moment ago): this grab catches at once.
            bool impaled = me.role == Role.Bird && PlayerAbility.ImpaleActive;
            if (impaled && PlayerAbility.Local != null) PlayerAbility.Local.ImpaleUntil = 0f; // one grab per stab
            float squeeze = impaled ? 0f : me.role == Role.Bird && BirdKinds.Current(me).fastSqueeze ? ShrikeSqueezeSeconds : BirdSqueezeSeconds;
            _holds[i] = new Hold
            {
                target = best,
                hand = node,
                limb = bestLimb,
                side = bestSide,
                cut = bestLimb ? SeveredPart.CutFraction(best.avatar, bestSide, handPos) : 0f, // the cut goes exactly where the hand is
                grabPoint = handPos,
                since = Time.time,
                squeezeSeconds = squeeze,
            };
            Feedback.Pickup();
            Feedback.Rumble(node, 0.5f, 0.08f);
            Sfx.Play(Sfx.Thud, handPos, 0.8f, Random.Range(0.75f, 0.9f));
            Feedback.Bark(best, handPos, false); // a startled grunt

            if (best.isAI)
            {
                // Hang the AI from the hand: stop its brain and navigation while held.
                var agent = best.GetComponent<NavMeshAgent>();
                if (agent != null) agent.enabled = false;
                var ai = best.GetComponent<TurtleAI>();
                if (ai != null) ai.enabled = false;
                var thrown = best.GetComponent<ThrownCreature>();
                if (thrown != null) thrown.Cancel(); // caught again mid-flight
                _holds[i].offset = best.transform.position - handPos;
            }
            else if (OnlinePlay.InMatch) OnlinePlay.Service.ReportGrab(best, i);
        }

        /// <summary>Picks up a severed part with a hand (it slides into the palm).</summary>
        void HoldPart(int i, XRNode node, SeveredPart part, Vector3 handPos)
        {
            part.BeginHold();
            _holds[i] = new Hold
            {
                part = part, hand = node, grabPoint = handPos, since = Time.time,
                offset = part.transform.position - handPos,
                turn = Quaternion.Inverse(HandRot(node)) * part.transform.rotation, // keeps the angle it was picked up at
            };
            Feedback.Rumble(node, 0.35f, 0.06f);
            Sfx.Play(Sfx.Thud, handPos, 0.5f, 1.3f);
        }

        void UpdateHold(int i, GameModeManager manager, Participant me)
        {
            var h = _holds[i];
            Vector3 hand = HandPos(h.hand);

            if (h.part != null || h.target == null)
            {
                if (h.part == null) { _holds[i] = null; return; } // eaten, capped or cleared meanwhile
                // The part slides into the palm, then follows it.
                h.offset = Vector3.Lerp(h.offset, Vector3.zero, 1f - Mathf.Exp(-12f * Time.deltaTime));
                h.part.FollowHand(hand + h.offset, HandRot(h.hand) * h.turn);
                // Held to the mouth for a moment: eaten.
                Vector3 mouth = MouthPos();
                if (h.part.DistanceTo(mouth) < MouthReach) h.atMouth += Time.deltaTime;
                else h.atMouth = 0f;
                if (h.atMouth >= EatSeconds)
                {
                    var part = h.part;
                    _holds[i] = null;
                    part.Eat(me.avatar, mouth);
                }
                return;
            }

            if (h.target.Caught || !h.target.isActiveAndEnabled) { Drop(i, Vector3.zero, false); return; }

            // Bird pulling a limb: far enough away from where it grabbed and the limb rips off where it was held.
            if (h.limb && me.role == Role.Bird)
            {
                float pull = (hand - h.grabPoint).magnitude;
                if (pull >= BirdKinds.Current(me).ripPull)
                {
                    var target = h.target;
                    int side = h.side;
                    float cut = h.cut;
                    Drop(i, Vector3.zero, false); // let go first (an AI gets its brain back, a player is told they're free)
                    var part = ArmRip.Rip(target, side, me, hand, cut);
                    // Offline the limb stays in the bird's hand (online it arrives as a network object a moment later).
                    if (part != null && GripHeld(h.hand)) HoldPart(i, h.hand, part, hand);
                    return;
                }
            }

            // An AI hangs from the hand (a player hangs itself from our synced hand on its own machine).
            if (h.target.isAI) h.target.transform.position = hand + h.offset;

            // The bird squeezes: hold on long enough and it's a catch.
            if (me.role == Role.Bird && Time.time - h.since >= h.squeezeSeconds)
            {
                var target = h.target;
                Drop(i, Vector3.zero, false);
                manager.Catch(target, hand, me);
            }
        }

        /// <summary>Lets go with hand <paramref name="i"/>: with a throw velocity, or just drops.</summary>
        void Drop(int i, Vector3 velocity, bool thrown)
        {
            var h = _holds[i];
            _holds[i] = null;
            if (h == null) return;
            _regrabAt[i] = Time.time + RegrabDelay;
            if (velocity.magnitude > MaxThrowSpeed) velocity = velocity.normalized * MaxThrowSpeed;

            if (h.part != null)
            {
                h.part.EndHold(thrown ? velocity : Vector3.zero);
                return;
            }
            if (h.target == null) return;
            if (thrown && velocity.magnitude > 2f) Feedback.Bark(h.target, h.target.Position, true); // a yelp as it flies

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
                Hud.Show("GRABBED!", "you can't get free", UI.UiTheme.Blood, 1.5f);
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
