using System.Collections.Generic;
using Extinction.Characters;
using Extinction.Online;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>Which piece of a turtle a severed part is.</summary>
    public enum PartKind
    {
        Head = 0, Shell = 1, Body = 2, LeftArm = 3, RightArm = 4, Cosmetic = 5,
        /// <summary>A left flipper cut off where it was grabbed (with the arm beyond the cut).</summary>
        LeftLimbCut = 6,
        /// <summary>A right flipper cut off where it was grabbed.</summary>
        RightLimbCut = 7,
    }

    /// <summary>
    /// A severed body part lying around for the rest of the round: a physics prop anyone can pick up
    /// (grip in VR, hold a mouse button in PC mode), carry, throw, or hold to their mouth to eat
    /// (<see cref="Chomp"/>). At most <see cref="MaxParts"/> exist at once; the oldest shrinks away.
    /// All are cleared when a round starts or ends.
    /// <para>Online, the part is a network object (NetPart, Resources/ExtNetPart): whoever cut it spawns
    /// it, every machine builds the same mesh from its own copy of the victim, and whoever holds it owns
    /// its transform. Offline (and for AI turtles), it's a plain local object.</para>
    /// </summary>
    public class SeveredPart : MonoBehaviour
    {
        /// <summary>Most severed parts lying around at once (per machine, for the ones it owns).</summary>
        public const int MaxParts = 16;

        public static readonly List<SeveredPart> All = new List<SeveredPart>();

        /// <summary>The network side of a part (NetPart), when it is online.</summary>
        public interface INetLink
        {
            /// <summary>Become the owner (so my physics and hand moves are what everyone sees).</summary>
            void TakeOwnership();
            /// <summary>Do I own it (only the owner simulates, removes or caps it)?</summary>
            bool OwnedLocally { get; }
            /// <summary>Remove it for everyone.</summary>
            void Remove();
        }

        public PartKind kind;
        public INetLink net;
        public Rigidbody Body { get; private set; }
        public Collider Shape { get; private set; }
        public bool Held { get; private set; }
        float _bornAt;

        // ------------------------------------------------------------------ materials

        static Material _flesh, _bone;

        /// <summary>The raw, dark red of a cut face (a copy of the turtle's own material, so it shades the same).</summary>
        public static Material Flesh(Material like)
        {
            if (_flesh != null) return _flesh;
            _flesh = Tinted(like, new Color(0.36f, 0.05f, 0.05f), "Flesh");
            return _flesh;
        }

        /// <summary>The bone-white core in the middle of a cut.</summary>
        public static Material Bone(Material like)
        {
            if (_bone != null) return _bone;
            _bone = Tinted(like, new Color(0.80f, 0.76f, 0.64f), "Bone");
            return _bone;
        }

        static Material Tinted(Material like, Color c, string name)
        {
            var m = like != null ? new Material(like) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.name = name;
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", Texture2D.whiteTexture);
            if (m.HasProperty("_UseVertexColor")) m.SetFloat("_UseVertexColor", 0f);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_EmissionColor")) m.SetColor("_EmissionColor", Color.black);
            m.color = c;
            return m;
        }

        // ------------------------------------------------------------------ building pieces from a turtle

        /// <summary>Which renderers (by object name) make up each whole part (characters have no legs).</summary>
        static readonly (PartKind kind, string[] names)[] WholeParts =
        {
            (PartKind.Head, new[] { "Head" }),
            (PartKind.Shell, new[] { "Shell", "ShellUnderside" }),
            (PartKind.Body, new[] { "Torso", "BellyPlate", "Tail" }),
            (PartKind.LeftArm, new[] { "LeftArm", "LeftFlipper", "Stump_L" }),
            (PartKind.RightArm, new[] { "RightArm", "RightFlipper", "Stump_R" }),
        };

        /// <summary>The whole-part kinds a catch bursts a turtle into (Pop), in order.</summary>
        public static IEnumerable<PartKind> PopKinds
        {
            get
            {
                foreach (var (k, _) in WholeParts) yield return k;
                yield return PartKind.Cosmetic;
            }
        }

        /// <summary>
        /// The mesh of one part of a turtle, baked in world space. For the limb-cut kinds, <paramref name="cut"/>
        /// says where along the arm (0 shoulder, 1 flipper; a bit over 1 cuts into the flipper).
        /// Null when there's nothing to show (e.g. that flipper is already gone).
        /// </summary>
        public static MeshSlicer.Baked BakePart(TurtleAvatar a, PartKind kind, float cut)
        {
            if (a == null) return null;
            if (kind == PartKind.LeftLimbCut || kind == PartKind.RightLimbCut)
            {
                CutLimb(a, kind == PartKind.LeftLimbCut ? 0 : 1, cut, out var severed, out _, out _);
                return severed;
            }
            var all = a.GetComponentsInChildren<MeshRenderer>(true);
            var baked = new MeshSlicer.Baked();
            foreach (var r in all)
            {
                if (!Shown(r, a.transform)) continue;
                bool mine;
                if (kind == PartKind.Cosmetic)
                    mine = UnderPrefix(r.transform, a.transform, "Cosmetic_") && !Under(r.transform, a.transform, new[] { "Head" });
                else
                {
                    string[] names = null;
                    foreach (var (k, n) in WholeParts) if (k == kind) names = n;
                    mine = names != null && Under(r.transform, a.transform, names) && !UnderPrefix(r.transform, a.transform, "Cosmetic_")
                           || kind == PartKind.Head && UnderPrefix(r.transform, a.transform, "Cosmetic_") && Under(r.transform, a.transform, new[] { "Head" });
                }
                if (mine) baked.Append(MeshSlicer.Bake(r));
            }
            return baked.Empty ? null : baked;
        }

        /// <summary>
        /// Cuts a turtle's arm where it was grabbed. <paramref name="severed"/> is everything beyond the cut
        /// (the rest of the arm and the flipper); <paramref name="stump"/> is what stays on the shoulder.
        /// Both have capped, bloody cut faces. World space.
        /// </summary>
        public static void CutLimb(TurtleAvatar a, int side, float cut, out MeshSlicer.Baked severed, out MeshSlicer.Baked stump, out Vector3 cutPoint)
        {
            severed = null; stump = null; cutPoint = Vector3.zero;
            var shoulder = side == 0 ? a.leftShoulder : a.rightShoulder;
            var flipper = side == 0 ? a.leftFlipper : a.rightFlipper;
            var arm = side == 0 ? a.leftArm : a.rightArm;
            if (shoulder == null || flipper == null) return;
            a.UpdateLimbs();
            Vector3 dir = flipper.position - shoulder.position;
            if (dir.sqrMagnitude < 1e-6f) dir = a.transform.right * (side == 0 ? -1f : 1f) * 0.3f;

            var limb = new MeshSlicer.Baked();
            Material like = null;
            foreach (var t in new[] { arm, flipper })
            {
                if (t == null) continue;
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true))
                {
                    limb.Append(MeshSlicer.Bake(r));
                    if (like == null) like = r.sharedMaterial;
                }
            }
            if (limb.Empty) return;

            // Try the asked-for cut; if the plane misses the limb (cut past the flipper's tip), cut mid-arm.
            foreach (float c in new[] { cut, 0.6f })
            {
                cutPoint = shoulder.position + dir * c;
                var plane = new Plane(dir.normalized, cutPoint);
                MeshSlicer.Slice(limb, plane, Flesh(like), Bone(like), out severed, out stump);
                if (!severed.Empty) break;
            }
            if (severed.Empty) severed = null;
        }

        /// <summary>Where along an arm a point is (0 shoulder, 1 flipper), clamped to a sensible cut.</summary>
        public static float CutFraction(TurtleAvatar a, int side, Vector3 at)
        {
            var shoulder = side == 0 ? a.leftShoulder : a.rightShoulder;
            var flipper = side == 0 ? a.leftFlipper : a.rightFlipper;
            if (shoulder == null || flipper == null) return 0.6f;
            Vector3 d = flipper.position - shoulder.position;
            float len2 = d.sqrMagnitude;
            if (len2 < 1e-6f) return 0.6f;
            return Mathf.Clamp(Vector3.Dot(at - shoulder.position, d) / len2, 0.15f, 1.15f);
        }

        /// <summary>
        /// Puts a capped stump on a turtle's shoulder (replacing any old one), cut at <paramref name="cut"/>.
        /// The stump is a child of the shoulder so it moves with the body; RestoreArms removes it.
        /// </summary>
        public static void MakeStump(TurtleAvatar a, int side, float cut)
        {
            if (a == null) return;
            var shoulder = side == 0 ? a.leftShoulder : a.rightShoulder;
            if (shoulder == null) return;
            // Baking reads the meshes whether or not the arm is hidden, so this works after HideArm too.
            CutLimb(a, side, cut, out _, out var stump, out _);
            if (stump == null || stump.Empty) return;

            string name = side == 0 ? "Stump_L" : "Stump_R";
            var old = shoulder.Find(name);
            if (old != null) Destroy(old.gameObject);
            var go = new GameObject(name);
            go.transform.SetParent(shoulder, false);
            stump.Transform(shoulder.worldToLocalMatrix);
            go.AddComponent<MeshFilter>().sharedMesh = stump.ToMesh(out var mats, name);
            // Visible to everyone, the local player included: it sits at the shoulder, where you see your own arms.
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        }

        /// <summary>Removes a turtle's stumps (a new round gives the flippers back).</summary>
        public static void RemoveStumps(TurtleAvatar a)
        {
            if (a == null) return;
            foreach (var shoulder in new[] { a.leftShoulder, a.rightShoulder })
            {
                if (shoulder == null) continue;
                foreach (var n in new[] { "Stump_L", "Stump_R" })
                {
                    var s = shoulder.Find(n);
                    if (s != null) Destroy(s.gameObject);
                }
            }
        }

        static bool Shown(Component r, Transform root)
        {
            for (var p = r.transform; p != null && p != root; p = p.parent)
                if (!p.gameObject.activeSelf) return false;
            return ((Renderer)r).enabled;
        }

        static bool Under(Transform t, Transform stop, string[] names)
        {
            for (var p = t; p != null && p != stop; p = p.parent)
                foreach (var n in names)
                    if (p.name == n) return true;
            return false;
        }

        static bool UnderPrefix(Transform t, Transform stop, string prefix)
        {
            for (var p = t; p != null && p != stop; p = p.parent)
                if (p.name.StartsWith(prefix)) return true;
            return false;
        }

        // ------------------------------------------------------------------ making the prop

        /// <summary>
        /// Makes a local (not networked) part from a world-space mesh, flying off with that velocity.
        /// </summary>
        public static SeveredPart Spawn(PartKind kind, MeshSlicer.Baked world, Vector3 velocity)
        {
            if (world == null || world.Empty) return null;
            var go = new GameObject("Severed_" + kind);
            go.transform.position = world.Bounds().center;
            var rb = go.AddComponent<Rigidbody>();
            var part = Dress(go, kind, world);
            rb.linearVelocity = velocity;
            rb.angularVelocity = Random.insideUnitSphere * 10f;
            return part;
        }

        /// <summary>
        /// Turns an object (a new one, or a network object) into a severed part: adds the mesh (centred on the
        /// object), a box collider that fits it, physics, a little dripping, and registers it under the cap.
        /// </summary>
        public static SeveredPart Dress(GameObject go, PartKind kind, MeshSlicer.Baked world)
        {
            var b = world.Bounds();
            world.Transform(Matrix4x4.Translate(-b.center)); // centre the mesh on the object
            var vis = new GameObject("Mesh");
            vis.transform.SetParent(go.transform, false);
            vis.AddComponent<MeshFilter>().sharedMesh = world.ToMesh(out var mats, "Severed_" + kind);
            vis.AddComponent<MeshRenderer>().sharedMaterials = mats;

            var box = go.GetComponent<BoxCollider>();
            if (box == null) box = go.AddComponent<BoxCollider>();
            box.center = Vector3.zero;
            box.size = Vector3.Max(b.size * 0.9f, Vector3.one * 0.06f);

            var rb = go.GetComponent<Rigidbody>();
            if (rb == null) rb = go.AddComponent<Rigidbody>();
            rb.mass = 0.4f;
            rb.linearDamping = 0.15f;
            rb.angularDamping = 0.4f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;

            var part = go.GetComponent<SeveredPart>();
            if (part == null) part = go.AddComponent<SeveredPart>();
            part.kind = kind;
            part.Body = rb;
            part.Shape = box;
            if (Gore.Enabled) go.AddComponent<BloodTrail>().duration = 1.5f;
            return part;
        }

        void OnEnable()
        {
            _bornAt = Time.time;
            All.Add(this);
            EnforceCap();
        }

        void OnDisable() => All.Remove(this);

        /// <summary>Over the cap: the oldest part (that this machine owns and nobody holds) shrinks away.</summary>
        static void EnforceCap()
        {
            int mine = 0;
            foreach (var p in All) if (p.OwnedHere) mine++;
            while (mine > MaxParts)
            {
                SeveredPart oldest = null;
                foreach (var p in All)
                    if (p.OwnedHere && !p.Held && !p._removing && (oldest == null || p._bornAt < oldest._bornAt)) oldest = p;
                if (oldest == null) return;
                oldest.Remove(true);
                mine--;
            }
        }

        /// <summary>Is this machine in charge of this part (local parts always; network parts when owned)?</summary>
        public bool OwnedHere => net == null || net.OwnedLocally;

        bool _removing;

        /// <summary>Takes the part away (for everyone, online), with a puff of dust when <paramref name="puff"/>.</summary>
        public void Remove(bool puff)
        {
            if (_removing) return;
            _removing = true;
            if (puff) Dismember.Puff(transform.position, 4);
            if (net != null) net.Remove();
            else Destroy(gameObject);
        }

        /// <summary>Removes every part this machine is in charge of (a round started or ended).</summary>
        public static void ClearAll()
        {
            foreach (var p in All.ToArray())
                if (p != null && p.OwnedHere) p.Remove(false);
        }

        // ------------------------------------------------------------------ holding (PlayerGrab)

        /// <summary>Picked up: it stops being physics and follows the hand (online: I become its owner).</summary>
        public void BeginHold()
        {
            Held = true;
            if (net != null) net.TakeOwnership();
            if (Body != null) Body.isKinematic = true;
            var trail = GetComponent<BloodTrail>();
            if (trail == null && Gore.Enabled) gameObject.AddComponent<BloodTrail>().duration = 0.4f; // a fresh drip when grabbed
        }

        /// <summary>Moves with the hand while held.</summary>
        public void FollowHand(Vector3 position, Quaternion rotation)
        {
            if (Body != null && Body.isKinematic) Body.MovePosition(position);
            else transform.position = position;
            transform.rotation = rotation;
        }

        /// <summary>Let go: physics again, with the hand's swing as its speed.</summary>
        public void EndHold(Vector3 velocity)
        {
            Held = false;
            if (Body == null) return;
            Body.isKinematic = false;
            Body.linearVelocity = Vector3.ClampMagnitude(velocity, PlayerGrab.MaxThrowSpeed * 1.3f);
            Body.angularVelocity = Random.insideUnitSphere * 6f;
        }

        /// <summary>Eaten: a chomp at the mouth, then gone for everyone.</summary>
        public void Eat(TurtleAvatar eater, Vector3 mouth)
        {
            Chomp.Play(eater, mouth, true);
            Held = false;
            Remove(false);
        }

        /// <summary>Distance from a point to the part's surface (0 inside it).</summary>
        public float DistanceTo(Vector3 p)
        {
            if (Shape == null) return (transform.position - p).magnitude;
            return (Shape.ClosestPoint(p) - p).magnitude;
        }

        // ------------------------------------------------------------------ spawning (local or online)

        /// <summary>
        /// Spawns a part of a turtle for everyone: a network object when this is a real player in an online
        /// match (every machine builds it), otherwise a local one. Returns the local part (null online).
        /// </summary>
        public static SeveredPart SpawnFrom(Participant victim, PartKind kind, float cut, Vector3 velocity)
        {
            if (victim == null || victim.avatar == null) return null;
            if (OnlinePlay.InMatch && !victim.isAI)
            {
                var baked = BakePart(victim.avatar, kind, cut);
                if (baked == null) return null;
                OnlinePlay.Service.SpawnPart(victim, (int)kind, cut, baked.Bounds().center, velocity);
                return null;
            }
            return Spawn(kind, BakePart(victim.avatar, kind, cut), velocity);
        }
    }
}
