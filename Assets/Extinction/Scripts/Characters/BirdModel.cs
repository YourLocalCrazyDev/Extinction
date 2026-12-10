using System.Collections.Generic;
using Extinction.World;
using UnityEngine;

namespace Extinction.Characters
{
    /// <summary>
    /// The bird, built in code from Bred's gameplay sketch. Menacing:
    /// <list type="bullet">
    /// <item>A big, heavy head on a thick hunched neck, with a long nasty beak: a hooked upper bill with a row of
    /// serrated teeth along its edge, and a lower jaw with teeth pointing up. Small, deep-set pale eyes under a
    /// bony brow.</item>
    /// <item>Tall (about 2.3 m) and hunched forward: the body leans, the shoulders hunch up round the neck.</item>
    /// <item>Long thin arms ending in talon hands: three long curved talons each.</item>
    /// <item>NO LEGS: the body ends in a ragged hem of long feathers that hangs a little off the ground.</item>
    /// </list>
    /// Near-black ragged feathers with a cold sheen. Arms and neck are unit tubes stretched by <see cref="CreatureAvatar"/>.
    /// </summary>
    public static class BirdModel
    {
        public static CreatureAvatar Build(Transform parent, int seed = 7)
        {
            var root = new GameObject("Bird").transform;
            root.SetParent(parent, false);
            var a = root.gameObject.AddComponent<CreatureAvatar>();
            a.isBird = true;
            a.bodyOffset = new Vector3(0f, -0.75f, -0.42f); // hunched: the body hangs well behind and below the head
            var feather = Look.Get(Look.Surface.Feather);
            var hidden = new List<Renderer>();
            var rng = new System.Random(seed);
            float R() => (float)rng.NextDouble();

            // ---- body: a long hunched lump, widest at the shoulders, tapering into the feather hem
            a.body = TurtleModel.Part("Body", root);
            var bm = new MeshBuilder().Seed(seed);
            bm.Grit = 0.1f;
            bm.Paint(Look.Feather);
            var spine = new List<Vector3> { new Vector3(0f, 0.55f, 0.18f), new Vector3(0f, 0.3f, 0f), new Vector3(0f, -0.15f, -0.08f), new Vector3(0f, -0.48f, -0.02f), new Vector3(0f, -0.72f, 0.04f) };
            bm.Tube(spine, new List<float> { 0.2f, 0.34f, 0.36f, 0.31f, 0.27f }, 10);
            // Hunched shoulders: two humps either side of the neck.
            foreach (float s in new[] { -1f, 1f })
                bm.At(new Vector3(s * 0.24f, 0.45f, 0.12f), Quaternion.Euler(0f, 0f, s * 25f), new Vector3(0.2f, 0.16f, 0.2f)).Ball(1f, 8, 0.2f, seed + (int)s);
            // The ragged hem: long feathers hanging down all round the bottom, uneven lengths, a few torn short.
            bm.Transform = Matrix4x4.identity;
            for (int i = 0; i < 26; i++)
            {
                float ang = i / 26f * Mathf.PI * 2f + R() * 0.15f;
                var at = new Vector3(Mathf.Cos(ang) * 0.26f, -0.68f, Mathf.Sin(ang) * 0.26f + 0.04f);
                float len = 0.16f + R() * 0.2f; // tips hang 5-25 cm off the ground
                if (R() < 0.2f) len *= 0.45f; // torn
                var tip = new Vector3(Mathf.Cos(ang) * 0.1f, -len, Mathf.Sin(ang) * 0.1f);
                bm.Paint(Look.Feather * (0.8f + R() * 0.4f));
                bm.At(at, Quaternion.identity, Vector3.one).Spike(tip, 0.06f, 4);
            }
            // Ragged feather tufts down the back and on the shoulders.
            for (int i = 0; i < 18; i++)
            {
                var at = new Vector3((R() - 0.5f) * 0.5f, 0.5f - R() * 1.0f, -0.2f - R() * 0.12f);
                bm.Paint(Look.Feather * (0.9f + R() * 0.3f));
                bm.At(at, Quaternion.identity, Vector3.one).Spike(new Vector3((R() - 0.5f) * 0.1f, -0.15f - R() * 0.2f, -0.08f), 0.035f, 4);
            }
            hidden.Add(bm.Spawn("Body", a.body, feather).GetComponent<Renderer>());

            // ---- head (pivot: the eyes). Big and heavy, with a long nasty toothed beak.
            a.head = TurtleModel.Part("Head", root);
            var hm = new MeshBuilder().Seed(seed + 1);
            hm.Grit = 0.1f;
            hm.Paint(Look.Feather).At(new Vector3(0f, 0.02f, -0.08f), Quaternion.identity, new Vector3(0.21f, 0.2f, 0.27f)).Ball(1f, 12, 0.12f, seed);   // the skull
            hm.Paint(Look.Hex(0x2A2628)).At(new Vector3(0f, 0.1f, 0.06f), Quaternion.Euler(-20f, 0f, 0f), new Vector3(0.22f, 0.06f, 0.12f)).Ball(1f, 8, 0.2f, seed + 2); // bony brow
            for (int i = 0; i < 7; i++) // a ragged crest
                hm.Paint(Look.Feather).At(new Vector3((R() - 0.5f) * 0.12f, 0.15f, -0.1f - i * 0.04f), Quaternion.identity, Vector3.one)
                  .Spike(new Vector3(0f, 0.1f + R() * 0.12f, -0.12f), 0.03f, 4);
            hidden.Add(hm.Spawn("Skull", a.head, feather).GetComponent<Renderer>());

            var beak = new MeshBuilder().Seed(seed + 3);
            beak.Grit = 0.08f;
            beak.Paint(Look.Beak);
            // Upper bill: long, then hooking down at the tip.
            var upper = new List<Vector3> { new Vector3(0f, 0f, 0.12f), new Vector3(0f, -0.01f, 0.3f), new Vector3(0f, -0.04f, 0.48f), new Vector3(0f, -0.1f, 0.6f), new Vector3(0f, -0.17f, 0.62f) };
            beak.Tube(upper, new List<float> { 0.08f, 0.06f, 0.042f, 0.025f, 0.004f }, 7);
            // Lower jaw: shorter, slightly open.
            var lower = new List<Vector3> { new Vector3(0f, -0.07f, 0.1f), new Vector3(0f, -0.1f, 0.28f), new Vector3(0f, -0.12f, 0.45f) };
            beak.Paint(Look.Beak * 0.85f).Tube(lower, new List<float> { 0.06f, 0.04f, 0.008f }, 6);
            // Serrated teeth: down from the upper bill, up from the lower jaw, both sides.
            beak.Paint(Look.Bone);
            for (int i = 0; i < 9; i++)
            {
                float z = 0.17f + i * 0.035f;
                float yUp = Mathf.Lerp(-0.04f, -0.07f, i / 8f), yLo = Mathf.Lerp(-0.08f, -0.11f, i / 8f);
                foreach (float s in new[] { -1f, 1f })
                {
                    float w = Mathf.Lerp(0.045f, 0.022f, i / 8f) * s;
                    beak.At(new Vector3(w, yUp, z), Quaternion.identity, Vector3.one).Spike(new Vector3(0f, -0.035f - (i % 2) * 0.012f, 0.008f), 0.008f, 4);
                    if (i < 7) beak.At(new Vector3(w * 0.8f, yLo, z), Quaternion.identity, Vector3.one).Spike(new Vector3(0f, 0.028f, 0.006f), 0.007f, 4);
                }
            }
            hidden.Add(beak.Spawn("Beak", a.head, Look.Get(Look.Surface.Bone)).GetComponent<Renderer>());
            // Small, deep-set, pale eyes that glow a little in the dark.
            var eyes = new MeshBuilder().Seed(seed + 4).Paint(Color.white);
            foreach (float s in new[] { -1f, 1f }) eyes.At(new Vector3(s * 0.12f, 0.05f, 0.1f)).Ball(0.022f, 6);
            hidden.Add(eyes.Spawn("Eyes", a.head, Look.Glow(new Color(0.85f, 0.82f, 0.6f)), false, false).GetComponent<Renderer>());

            // ---- neck: thick, from the hunched shoulders forward to the head
            a.neckBase = TurtleModel.Part("NeckBase", a.body, new Vector3(0f, 0.55f, 0.22f));
            a.neck = TurtleModel.UnitTube("Neck", root, 0.14f, 0.11f, Look.Feather, feather, seed + 5, hidden);

            // ---- long thin arms with talon hands
            a.leftShoulder = TurtleModel.Part("LeftShoulder", a.body, new Vector3(-0.32f, 0.42f, 0.1f));
            a.rightShoulder = TurtleModel.Part("RightShoulder", a.body, new Vector3(0.32f, 0.42f, 0.1f));
            a.leftArm = TurtleModel.UnitTube("LeftArm", root, 0.05f, 0.03f, Look.Feather, feather, seed + 6, null);
            a.rightArm = TurtleModel.UnitTube("RightArm", root, 0.05f, 0.03f, Look.Feather, feather, seed + 7, null);
            a.leftHand = TalonHand(root, "LeftTalons", seed + 8);
            a.rightHand = TalonHand(root, "RightTalons", seed + 9);
            a.bodyRenderers = hidden.ToArray();
            TurtleModel.RestPose(a, 1.85f);
            // Arms hang low and forward when posed for show (menacing reach).
            a.leftHand.position = a.leftShoulder.position + new Vector3(-0.25f, -0.7f, 0.35f);
            a.rightHand.position = a.rightShoulder.position + new Vector3(0.25f, -0.7f, 0.35f);
            a.Fit();
            return a;
        }

        /// <summary>A bony palm with three long talons curving forward and down (along +Z).</summary>
        static Transform TalonHand(Transform root, string name, int seed)
        {
            var t = TurtleModel.Part(name, root);
            var mb = new MeshBuilder().Seed(seed);
            mb.Paint(Look.Hex(0x2E2A2A)).At(new Vector3(0f, 0f, 0.03f), Quaternion.identity, new Vector3(0.06f, 0.04f, 0.07f)).Ball(1f, 7, 0.1f, seed);
            mb.Transform = Matrix4x4.identity;
            mb.Paint(Look.Bone * 0.75f);
            for (int i = 0; i < 3; i++)
            {
                float x = (i - 1) * 0.035f;
                var path = new List<Vector3> { new Vector3(x, 0f, 0.07f), new Vector3(x * 1.3f, -0.01f, 0.16f), new Vector3(x * 1.5f, -0.06f, 0.23f), new Vector3(x * 1.5f, -0.12f, 0.25f) };
                mb.Tube(path, new List<float> { 0.016f, 0.012f, 0.007f, 0.001f }, 5);
            }
            mb.Spawn("Talons", t, Look.Get(Look.Surface.Bone));
            return t;
        }
    }
}
