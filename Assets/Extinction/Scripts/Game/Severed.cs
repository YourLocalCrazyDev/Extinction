using System.Collections.Generic;
using Extinction.Audio;
using Extinction.Characters;
using Extinction.World;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>Which part of a creature a severed piece is.</summary>
    public enum PartKind { Head = 0, Body = 1, LeftArm = 2, RightArm = 3, LeftLimbCut = 4, RightLimbCut = 5 }

    /// <summary>
    /// A severed body part lying around for the rest of the round: a physics prop anyone can grab, carry,
    /// throw, or hold to their mouth to eat (<see cref="Eat"/>). At most <see cref="Max"/> exist; the oldest
    /// shrinks away. All are cleared when a round starts or ends.
    /// <para>Arms are cut exactly where they were grabbed (<see cref="CutArm"/>): the shoulder keeps a capped
    /// stump, the rest becomes a part. A catch bursts a turtle into its whole parts (<see cref="Burst"/>).</para>
    /// Online, parts are network objects (multiplayer milestone); here they're plain local objects, and
    /// <see cref="Spawned"/> lets the network side take over making them.
    /// </summary>
    public class Severed : MonoBehaviour
    {
        public const int Max = 16;
        public static readonly List<Severed> All = new List<Severed>();
        /// <summary>The network side, when online: returns true if it spawned the part for everyone itself.</summary>
        public static System.Func<Creature, PartKind, float, Vector3, bool> Spawned;

        public PartKind kind;
        public Rigidbody Body { get; private set; }
        public bool Held { get; private set; }
        float _born;

        static Material _flesh, _bone;
        static Material Flesh => _flesh != null ? _flesh : (_flesh = Look.Glow(Look.DriedBlood * 0.25f));
        static Material BoneMat => _bone != null ? _bone : (_bone = Look.Get(Look.Surface.Bone));

        // ------------------------------------------------------------------ making parts from a creature

        /// <summary>Where along an arm a point is: 0 at the shoulder, 1 at the hand (a bit past = into the hand).</summary>
        public static float CutPoint(CreatureAvatar a, int side, Vector3 at)
        {
            Vector3 s = a.Shoulder(side).position, h = a.Hand(side).position, d = h - s;
            return d.sqrMagnitude < 1e-6f ? 0.6f : Mathf.Clamp(Vector3.Dot(at - s, d) / d.sqrMagnitude, 0.15f, 1.12f);
        }

        /// <summary>
        /// Cuts a creature's arm at <paramref name="cut"/> (0 shoulder .. 1 hand). Returns what came off (null if
        /// nothing) and leaves a capped stump on the shoulder. Hides the original arm and hand.
        /// </summary>
        public static Slicer.Piece CutArm(CreatureAvatar a, int side, float cut)
        {
            a.Fit();
            var shoulder = a.Shoulder(side);
            Vector3 s = shoulder.position, h = a.Hand(side).position, d = h - s;
            var limb = new Slicer.Piece();
            foreach (var t in new[] { a.Arm(side), a.Hand(side) })
                foreach (var r in t.GetComponentsInChildren<MeshRenderer>(true)) limb.Append(Slicer.Bake(r));
            if (limb.Empty || d.sqrMagnitude < 1e-6f) return null;
            Slicer.Piece off = null, stump = null;
            foreach (float c in new[] { cut, 0.6f }) // past the tip? cut mid-arm instead
            {
                Slicer.Cut(limb, new Plane(d.normalized, s + d * c), Flesh, BoneMat, out off, out stump);
                if (!off.Empty) break;
            }
            // The stump rides on the shoulder.
            var old = shoulder.Find("Stump");
            if (old != null) Object.Destroy(old.gameObject);
            if (stump != null && !stump.Empty)
            {
                var go = new GameObject("Stump");
                go.transform.SetParent(shoulder, false);
                var local = new Slicer.Piece();
                local.Append(stump);
                for (int i = 0; i < local.v.Count; i++) local.v[i] = shoulder.InverseTransformPoint(local.v[i]);
                go.AddComponent<MeshFilter>().sharedMesh = local.ToMesh(Vector3.zero, out var mats);
                go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            }
            a.Arm(side).gameObject.SetActive(false);
            a.Hand(side).gameObject.SetActive(false);
            return off != null && !off.Empty ? off : null;
        }

        /// <summary>Gives a creature its arms back and takes the stumps away (a new round).</summary>
        public static void Restore(CreatureAvatar a)
        {
            for (int side = 0; side < 2; side++)
            {
                a.Arm(side).gameObject.SetActive(true);
                a.Hand(side).gameObject.SetActive(true);
                var stump = a.Shoulder(side).Find("Stump");
                if (stump != null) Object.Destroy(stump.gameObject);
            }
        }

        /// <summary>
        /// A whole part of a creature (head, body with shell, an arm with its hand), copied in world space.
        /// <paramref name="evenIfBurst"/>: also when the creature itself is already hidden (another machine's burst
        /// got here first); ripped-off arms (hidden on their own) still don't count.
        /// </summary>
        public static Slicer.Piece Whole(CreatureAvatar a, PartKind kind, bool evenIfBurst = false)
        {
            var p = new Slicer.Piece();
            IEnumerable<Transform> parts = kind switch
            {
                PartKind.Head => new[] { a.head, a.neck },
                PartKind.Body => new[] { a.body },
                PartKind.LeftArm => new[] { a.leftArm, a.leftHand },
                _ => new[] { a.rightArm, a.rightHand },
            };
            foreach (var t in parts)
                if (t != null && (evenIfBurst ? t.gameObject.activeSelf : t.gameObject.activeInHierarchy))
                    foreach (var r in t.GetComponentsInChildren<MeshRenderer>(evenIfBurst)) p.Append(Slicer.Bake(r));
            return p.Empty ? null : p;
        }

        /// <summary>
        /// A catch: the creature bursts into its parts (head, body, whatever arms it still has), flying outwards
        /// with blood (or dust), and the original disappears. The parts stay for the round.
        /// </summary>
        public static void Burst(Creature victim, Vector3 hitFrom, bool makeParts = true)
        {
            var a = victim.avatar;
            if (a == null) return;
            a.Fit();
            Vector3 centre = a.body.position;
            if (makeParts)
                foreach (PartKind k in new[] { PartKind.Head, PartKind.Body, PartKind.LeftArm, PartKind.RightArm })
                {
                    var piece = Whole(a, k);
                    if (piece == null) continue;
                    Vector3 away = (piece.Bounds().center - centre).normalized + (centre - hitFrom).normalized * 0.5f + Vector3.up * 1.4f;
                    Vector3 v = away.normalized * Random.Range(3f, 5f);
                    if (Spawned == null || !Spawned(victim, k, 0f, v)) Make(k, piece, v);
                }
            Gore.Burst(centre, centre - hitFrom, 20);
            Gore.SplatBelow(centre, 0.6f);
            Sfx.Play(Sfx.Pop, centre);
            a.gameObject.SetActive(false);
        }

        /// <summary>Turns a world-space piece into a prop flying at a velocity.</summary>
        public static Severed Make(PartKind kind, Slicer.Piece piece, Vector3 velocity)
        {
            var go = new GameObject("Severed " + kind);
            var part = Dress(go, kind, piece);
            part.Body.linearVelocity = velocity;
            part.Body.angularVelocity = Random.insideUnitSphere * 10f;
            return part;
        }

        /// <summary>Puts a piece's mesh on an object (centred on it), with a fitting collider and physics.</summary>
        public static Severed Dress(GameObject go, PartKind kind, Slicer.Piece piece)
        {
            var b = piece.Bounds();
            go.transform.position = b.center;
            var mesh = piece.ToMesh(-b.center, out var mats);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            var box = Get<BoxCollider>(go);
            box.center = Vector3.zero;
            box.size = Vector3.Max(b.size * 0.9f, Vector3.one * 0.06f);
            var rb = Get<Rigidbody>(go);
            rb.mass = 0.5f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            var part = Get<Severed>(go);
            part.kind = kind;
            part.Body = rb;
            part.Drip(1.5f);
            return part;
        }

        /// <summary>The component if it's there, else a new one. (Not "??": Unity's missing components only pretend to be null.)</summary>
        public static T Get<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        void OnEnable()
        {
            _born = Time.time;
            All.Add(this);
            // Over the cap: the oldest part nobody holds shrinks away.
            if (All.Count > Max)
            {
                Severed oldest = null;
                foreach (var p in All) if (!p.Held && p != this && (oldest == null || p._born < oldest._born)) oldest = p;
                if (oldest != null) oldest.Remove();
            }
        }

        void OnDisable() => All.Remove(this);

        /// <summary>The network side sets this so removal goes through the network (null: just destroy).</summary>
        public System.Action<Severed> RemoveHook;

        public void Remove()
        {
            Gore.Burst(transform.position, Vector3.up, 3);
            if (RemoveHook != null) RemoveHook(this); else Destroy(gameObject);
        }

        public static void ClearAll()
        {
            foreach (var p in All.ToArray()) if (p != null) p.Remove();
        }

        // ------------------------------------------------------------------ held, thrown, eaten

        public System.Action<Severed> TakeOwnership; // network side: become the owner when picked up

        public void Pick()
        {
            Held = true;
            TakeOwnership?.Invoke(this);
            Body.isKinematic = true;
            Drip(0.4f);
        }

        public void Follow(Vector3 p, Quaternion r)
        {
            Body.MovePosition(p);
            Body.MoveRotation(r);
        }

        public void Drop(Vector3 velocity)
        {
            Held = false;
            Body.isKinematic = false;
            Body.linearVelocity = velocity;
            Body.angularVelocity = Random.insideUnitSphere * 6f;
        }

        /// <summary>Eaten: the eater's head chomps, a wet crunch, a puff, and the part is gone.</summary>
        public void Eat(CreatureAvatar eater, Vector3 mouth)
        {
            Held = false;
            Chomp.Play(eater, mouth);
            Remove();
        }

        public float DistanceTo(Vector3 p)
        {
            var col = GetComponent<Collider>();
            return col != null ? (col.ClosestPoint(p) - p).magnitude : (transform.position - p).magnitude;
        }

        void Drip(float seconds) { _dripUntil = Time.time + seconds; }
        float _dripUntil, _nextDrop;

        void Update()
        {
            if (Time.time < _dripUntil && Time.time >= _nextDrop && Core.Settings.Blood)
            {
                _nextDrop = Time.time + 0.12f;
                Gore.Burst(transform.position, Vector3.down, 1);
            }
        }
    }

    /// <summary>Eating: three quick head-snaps, a crunch, a puff, a few drops.</summary>
    public static class Chomp
    {
        /// <summary>Raised when the local player eats (the network side tells everyone).</summary>
        public static System.Action LocalAte;

        public static void Play(CreatureAvatar eater, Vector3 mouth, bool local = true)
        {
            Sfx.Play(Sfx.Chomp, mouth);
            Gore.Burst(mouth, Vector3.down, 6);
            if (eater != null && eater.head != null)
            {
                var anim = Severed.Get<ChompHead>(eater.head.gameObject);
                anim.Go();
            }
            if (local)
            {
                LocalAte?.Invoke();
                if (Match.Current != null) Match.Current.StartCoroutine(Match.Current.HitStop(0.04f));
            }
        }
    }

    /// <summary>Three squash-and-snap bites of the head over half a second (scale only).</summary>
    public class ChompHead : MonoBehaviour
    {
        Vector3 _rest;
        float _t = -1f;

        public void Go() { if (_t < 0f) _rest = transform.localScale; _t = 0f; }

        void LateUpdate()
        {
            if (_t < 0f) return;
            _t += Time.deltaTime;
            if (_t > 0.5f) { transform.localScale = _rest; _t = -1f; return; }
            float ph = _t / 0.5f * 3f % 1f;
            float bite = ph < 0.35f ? Mathf.Sin(ph / 0.35f * Mathf.PI) : -0.3f * Mathf.Sin((ph - 0.35f) / 0.65f * Mathf.PI);
            transform.localScale = new Vector3(_rest.x * (1f + bite * 0.12f), _rest.y * (1f - bite * 0.22f), _rest.z);
        }
    }
}
