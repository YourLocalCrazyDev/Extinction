using System.Collections.Generic;
using Extinction.World;
using UnityEngine;

namespace Extinction.Characters
{
    /// <summary>
    /// The turtle, built in code from Bred's turnaround:
    /// <list type="bullet">
    /// <item>A big round head with NO snout (the face is flat), small black dot eyes on the sides, a heavy
    /// brow and a hard straight mouth: gritty, not cute.</item>
    /// <item>A short thick body under a domed shell made of separate raised plates (segments) with dark
    /// grooves between them, a pale belly plate and a stub of a tail.</item>
    /// <item>Arms held out to the sides, ending in paddle flippers with a couple of claws.</item>
    /// <item>NO LEGS: the body and shell sit on the ground.</item>
    /// </list>
    /// About 0.95 m tall. The arms and neck are unit tubes stretched by <see cref="CreatureAvatar"/>.
    /// </summary>
    public static class TurtleModel
    {
        /// <summary>Shell colours a player can pick (muted, earthy).</summary>
        public static readonly Color[] ShellColors =
        {
            Look.Hex(0x5A4630), Look.Hex(0x3F4A2C), Look.Hex(0x5C3A2A), Look.Hex(0x45403A), Look.Hex(0x6A5A38),
        };

        public static CreatureAvatar Build(Transform parent, int shellColor = 0, int seed = 1)
        {
            var root = new GameObject("Turtle").transform;
            root.SetParent(parent, false);
            var a = root.gameObject.AddComponent<CreatureAvatar>();
            a.bodyOffset = new Vector3(0f, -0.47f, -0.12f);
            var skin = Look.Get(Look.Surface.Skin);
            var shellMat = Look.Get(Look.Surface.Shell);
            var hidden = new List<Renderer>();
            Color shell = ShellColors[Mathf.Abs(shellColor) % ShellColors.Length];

            // ---- body (pivot: the middle of the torso)
            a.body = Part("Body", root);
            var torso = new MeshBuilder().Seed(seed);
            torso.Paint(Look.Olive).At(Vector3.zero, Quaternion.identity, new Vector3(0.36f, 0.4f, 0.3f)).Ball(1f, 12, 0.06f, seed);
            torso.Paint(Look.Hex(0x8C8466)).At(new Vector3(0f, -0.02f, 0.17f), Quaternion.Euler(8f, 0f, 0f), new Vector3(0.26f, 0.3f, 0.06f)).Ball(1f, 10, 0.05f, seed + 1); // belly plate
            torso.Paint(Look.Olive).At(Vector3.zero).Tube(new[] { new Vector3(0f, -0.25f, -0.2f), new Vector3(0f, -0.3f, -0.32f) }, new[] { 0.06f, 0.01f }, 6);   // tail stub
            hidden.Add(torso.Spawn("Torso", a.body, skin).GetComponent<Renderer>());
            hidden.Add(BuildShell(a.body, shell, seed).GetComponent<Renderer>());

            // ---- head (pivot: where the eyes are, i.e. the camera)
            a.head = Part("Head", root);
            var hm = new MeshBuilder().Seed(seed + 2);
            // A big round skull, flattened at the front (no snout) and a touch wider than tall.
            hm.Paint(Look.Olive).At(new Vector3(0f, 0.01f, -0.02f), Quaternion.identity, new Vector3(0.19f, 0.17f, 0.17f)).Ball(1f, 12, 0.05f, seed);
            hm.Paint(Look.Hex(0x575A38)).At(new Vector3(0f, 0.085f, 0.09f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(0.2f, 0.05f, 0.08f)).Ball(1f, 8, 0.15f, seed + 3); // heavy brow
            hm.Paint(Look.Pitch).At(new Vector3(0f, -0.07f, 0.142f), Quaternion.identity, new Vector3(0.17f, 0.012f, 0.01f)).Box(Vector3.one);    // hard mouth line
            hm.Paint(Look.Hex(0x3E3F28)).At(new Vector3(0.05f, 0.03f, 0.15f), Quaternion.Euler(0f, 0f, 35f), new Vector3(0.05f, 0.008f, 0.01f)).Box(Vector3.one); // a scar
            hidden.Add(hm.Spawn("Skull", a.head, skin).GetComponent<Renderer>());
            var eyes = new MeshBuilder().Seed(seed + 4).Paint(Look.Pitch);
            foreach (float s in new[] { -1f, 1f })
                eyes.At(new Vector3(s * 0.168f, 0.03f, 0.055f), Quaternion.identity, new Vector3(0.6f, 1f, 1f)).Ball(0.026f, 8);
            hidden.Add(eyes.Spawn("Eyes", a.head, Look.Get(Look.Surface.Metal), false, false).GetComponent<Renderer>());

            // ---- neck: a unit tube from the top of the body to the head
            a.neckBase = Part("NeckBase", a.body, new Vector3(0f, 0.3f, 0.04f));
            a.neck = UnitTube("Neck", root, 0.075f, 0.065f, Look.Olive, skin, seed + 5, hidden);

            // ---- arms: shoulders out at the sides, unit-tube arms, paddle flippers
            a.leftShoulder = Part("LeftShoulder", a.body, new Vector3(-0.3f, 0.14f, 0.02f));
            a.rightShoulder = Part("RightShoulder", a.body, new Vector3(0.3f, 0.14f, 0.02f));
            a.leftArm = UnitTube("LeftArm", root, 0.055f, 0.042f, Look.Olive, skin, seed + 6, null);
            a.rightArm = UnitTube("RightArm", root, 0.055f, 0.042f, Look.Olive, skin, seed + 7, null);
            a.leftHand = Flipper(root, "LeftFlipper", -1f, skin, seed + 8);
            a.rightHand = Flipper(root, "RightFlipper", 1f, skin, seed + 9);
            a.bodyRenderers = hidden.ToArray();
            RestPose(a);
            return a;
        }

        /// <summary>
        /// The shell: a low dome of plates. Each plate is its own slightly raised, slightly tilted piece, so the
        /// gaps between them read as dark grooves (segmented, like the drawing): three big plates down the
        /// spine, a ring of side plates, and a rim of small edge plates.
        /// </summary>
        static GameObject BuildShell(Transform body, Color tint, int seed)
        {
            var mb = new MeshBuilder().Seed(seed + 20);
            mb.Grit = 0.12f;
            // The dark under-dome everything sits on (shows in the grooves).
            mb.Paint(tint * 0.45f).At(new Vector3(0f, 0.05f, -0.07f), Quaternion.Euler(-14f, 0f, 0f), new Vector3(0.42f, 0.36f, 0.32f)).Ball(1f, 12, 0.03f, seed);
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();
            void Plate(float yaw, float pitch, float size)
            {
                // A plate: a flattened lump pushed out from the shell's centre along (yaw, pitch).
                var dir = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.back;
                var at = new Vector3(0f, 0.05f, -0.07f) + Vector3.Scale(dir, new Vector3(0.42f, 0.36f, 0.32f)) * 0.97f;
                var rot = Quaternion.LookRotation(dir) * Quaternion.Euler(90f, R() * 30f, 0f);
                mb.Paint(tint * (0.85f + R() * 0.3f)).At(at, rot, new Vector3(size, 0.035f, size * 0.85f)).Ball(1f, 6, 0.12f, (int)(yaw * 7 + pitch));
            }
            foreach (float p in new[] { 75f, 45f, 15f }) Plate(0f, p, 0.15f);                       // the spine
            for (int i = 0; i < 8; i++) { float y = -105f + i * 30f; if (Mathf.Abs(y) > 10f) Plate(y, 35f, 0.13f); } // side ring
            for (int i = 0; i < 12; i++) Plate(-120f + i * 20f, 5f, 0.09f);                           // edge rim
            return mb.Spawn("Shell", body, Look.Get(Look.Surface.Shell));
        }

        /// <summary>A paddle flipper with two stubby claws, pointing along its +Z (away from the shoulder).</summary>
        static Transform Flipper(Transform root, string name, float side, Material skin, int seed)
        {
            var t = Part(name, root);
            var mb = new MeshBuilder().Seed(seed);
            mb.Paint(Look.Olive).At(new Vector3(0f, 0f, 0.07f), Quaternion.identity, new Vector3(0.09f, 0.03f, 0.13f)).Ball(1f, 9, 0.08f, seed);
            mb.Paint(Look.Bone * 0.8f);
            foreach (float x in new[] { -0.03f, 0.02f })
            {
                mb.At(new Vector3(x, 0f, 0.18f), Quaternion.Euler(-90f, 0f, 0f), Vector3.one).Spike(new Vector3(0f, 0.04f, 0f), 0.012f);
            }
            mb.Spawn("Flipper", t, skin);
            return t;
        }

        /// <summary>A stretchy limb: a tube from (0,0,0) to (0,1,0) that the avatar scales to length.</summary>
        internal static Transform UnitTube(string name, Transform root, float r0, float r1, Color c, Material mat, int seed, List<Renderer> hidden)
        {
            var t = Part(name, root);
            var mb = new MeshBuilder().Seed(seed).Paint(c);
            mb.Tube(new[] { Vector3.zero, new Vector3(0f, 0.5f, 0f), new Vector3(0f, 1f, 0f) }, new[] { r0, (r0 + r1) * 0.5f, r1 }, 7);
            var r = mb.Spawn(name + "Mesh", t, mat).GetComponent<Renderer>();
            hidden?.Add(r);
            return t;
        }

        internal static Transform Part(string name, Transform parent, Vector3? local = null)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            if (local.HasValue) t.localPosition = local.Value;
            return t;
        }

        /// <summary>Puts the parts in a standing pose (head up, arms out) for display and screenshots.</summary>
        public static void RestPose(CreatureAvatar a, float headHeight = 0.82f)
        {
            a.body.localPosition = new Vector3(0f, headHeight + a.bodyOffset.y, a.bodyOffset.z);
            a.body.localRotation = Quaternion.identity;
            a.head.localPosition = new Vector3(0f, headHeight, 0f);
            a.head.localRotation = Quaternion.identity;
            a.leftHand.position = a.leftShoulder.position + a.transform.rotation * new Vector3(-0.32f, -0.08f, 0.1f);
            a.rightHand.position = a.rightShoulder.position + a.transform.rotation * new Vector3(0.32f, -0.08f, 0.1f);
            a.leftHand.rotation = a.transform.rotation * Quaternion.LookRotation(new Vector3(-1f, -0.2f, 0.3f));
            a.rightHand.rotation = a.transform.rotation * Quaternion.LookRotation(new Vector3(1f, -0.2f, 0.3f));
            a.Fit();
        }
    }
}
