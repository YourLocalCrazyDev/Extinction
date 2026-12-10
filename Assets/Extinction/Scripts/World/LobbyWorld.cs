using System.Collections.Generic;
using UnityEngine;

namespace Extinction.World
{
    /// <summary>
    /// The lobby, as Bred drew it (seen from the side, left to right):
    /// <list type="bullet">
    /// <item>A bowl-shaped nest: a flat floor that curves up into tall walls. Compact and cosy, about 16 m across.</item>
    /// <item>High on the LEFT wall, the launch hole: players appear in it and fly out in an arc down to the floor.</item>
    /// <item>Bottom left: the computer on a small desk, with a huge antenna rising from it.</item>
    /// <item>Next to it, a turtle mannequin on a stand (it wears what you've equipped).</item>
    /// <item>Centre-right: the three mode holes side by side, each a long drop shaft with a sign on a post.</item>
    /// <item>Right corner, where the wall curves up: a pile of giant eggs.</item>
    /// </list>
    /// Dark and gritty: lit only by torches, the computer's screen and the antenna's signal light.
    /// Built in code each time the lobby opens. Axis: +X is "right" in the drawing, the player starts facing +X.
    /// </summary>
    public class LobbyWorld : MonoBehaviour
    {
        /// <summary>Where (and which way) players appear: inside the launch hole.</summary>
        public Transform Spawn { get; private set; }
        /// <summary>The launch direction out of the hole (an arc down to the floor).</summary>
        public Vector3 LaunchVelocity => new Vector3(4.2f, 2.2f, 0f);
        /// <summary>The three drop shafts' mouths, left to right (Purge, Egg Steal, Escape).</summary>
        public readonly List<Transform> Shafts = new List<Transform>();
        /// <summary>The computer's screen and the mannequin's stand (filled in by the lobby's systems).</summary>
        public Transform ComputerSpot { get; private set; }
        public Transform MannequinSpot { get; private set; }

        public const float FloorRadius = 5.2f;
        public const float WallTop = 9.5f;
        /// <summary>Angle (degrees, round the Y axis from +X) of the launch hole: the far left of the bowl.</summary>
        const float HoleAngle = 180f;
        const float HoleY = 5.6f;

        public static LobbyWorld Build()
        {
            var root = new GameObject("Lobby");
            var lobby = root.AddComponent<LobbyWorld>();
            lobby.Make();
            return lobby;
        }

        /// <summary>The bowl's inside surface: radius at a height (flat floor, then curving up to the rim).</summary>
        static readonly Vector2[] Bowl =
        {
            new Vector2(0f, 0f), new Vector2(2.6f, 0f), new Vector2(FloorRadius, 0.02f), new Vector2(6.3f, 0.35f),
            new Vector2(7.1f, 1.2f), new Vector2(7.6f, 2.5f), new Vector2(7.9f, 4.1f), new Vector2(8.05f, 5.6f),
            new Vector2(8.1f, 7.2f), new Vector2(8.0f, 8.6f), new Vector2(7.7f, WallTop), new Vector2(7.2f, WallTop + 0.4f),
        };

        void Make()
        {
            var t = transform;
            const int sides = 36;
            // The bowl, with a gap in the wall where the launch tunnel opens.
            int holeSide = Mathf.RoundToInt(HoleAngle / 360f * sides);
            var bowl = new MeshBuilder().Seed(11);
            bowl.Paint(Look.Mud).Lathe(Bowl, sides, 0.035f, true, 3, (band, side) =>
                (band == 6 || band == 7) && Mathf.Abs(side - holeSide) <= 1);
            bowl.Spawn("Bowl", t, Look.Get(Look.Surface.Earth), true);

            BuildLaunchTunnel(t, sides);
            BuildDesk(t);
            BuildShafts(t);
            BuildEggPile(t);
            BuildDressing(t);
        }

        /// <summary>A short tunnel through the left wall, its floor a lip players launch from.</summary>
        void BuildLaunchTunnel(Transform t, int sides)
        {
            float a = HoleAngle * Mathf.Deg2Rad;
            Vector3 outward = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
            Vector3 mouth = outward * 7.9f + Vector3.up * (HoleY + 0.5f);
            var path = new[] { mouth - outward * 0.4f, mouth + outward * 1.2f, mouth + outward * 3.2f + Vector3.up * 0.4f };
            var mb = new MeshBuilder().Seed(5).Paint(Look.Soot);
            // A tube seen from inside: build it and flip by drawing it inside-out (walk the path backwards).
            mb.Tube(new[] { path[2], path[1], path[0] }, new[] { 1.05f, 1.15f, 1.25f }, 10, false);
            mb.Spawn("LaunchTunnel", t, Look.Get(Look.Surface.Earth), true);
            // A lip to stand on in the mouth, and darkness at the far end.
            Props.Rock(t, mouth - Vector3.up * 0.95f - outward * 0.2f, new Vector3(1.6f, 0.35f, 1.6f), 21, Look.Mud);
            Spawn = new GameObject("Spawn").transform;
            Spawn.SetParent(t, false);
            Spawn.position = mouth - Vector3.up * 0.75f + outward * 0.3f;
            Spawn.rotation = Quaternion.LookRotation(-outward, Vector3.up);
            Props.Torch(t, mouth - outward * 0.1f + new Vector3(0f, -0.8f, 0.9f), 6f, 3);
        }

        /// <summary>Bottom left: a small desk with the computer on it and the huge antenna rising from it.</summary>
        void BuildDesk(Transform t)
        {
            var at = new Vector3(-4.3f, 0f, -2.2f);
            var g = new GameObject("Desk").transform;
            g.SetParent(t, false);
            g.position = at;
            g.rotation = Quaternion.Euler(0f, 70f, 0f); // faces the middle of the nest
            var mb = new MeshBuilder().Seed(8).Paint(Look.Mud);
            mb.At(new Vector3(0f, 0.55f, 0f)).Box(new Vector3(1.4f, 0.08f, 0.7f));                    // top
            foreach (var x in new[] { -0.62f, 0.62f }) foreach (var z in new[] { -0.28f, 0.28f })
                mb.At(new Vector3(x, 0.27f, z)).Box(new Vector3(0.07f, 0.55f, 0.07f));                     // legs
            mb.Spawn("DeskWood", g, Look.Get(Look.Surface.Bark), true);
            var pc = new MeshBuilder().Seed(9).Paint(Look.Ash);
            pc.At(new Vector3(0f, 0.86f, 0.05f)).Box(new Vector3(0.62f, 0.5f, 0.5f));                     // the old monitor
            pc.At(new Vector3(0f, 0.63f, -0.2f)).Box(new Vector3(0.6f, 0.06f, 0.22f));                    // keyboard
            pc.Spawn("Computer", g, Look.Get(Look.Surface.Metal), true);
            ComputerSpot = new GameObject("ComputerScreen").transform;
            ComputerSpot.SetParent(g, false);
            ComputerSpot.localPosition = new Vector3(0f, 0.88f, -0.21f);
            ComputerSpot.localRotation = Quaternion.identity;

            // The antenna: a tall crooked mast from the back of the desk, rising up the wall, with a dish and a light.
            var mast = new MeshBuilder().Seed(10).Paint(Look.Ash);
            var path = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= 10; i++)
            {
                float f = i / 10f;
                path.Add(new Vector3(0.45f + Mathf.Sin(f * 2.3f) * 0.25f, 0.6f + f * 7.5f, 0.3f + f * f * 0.6f));
                radii.Add(Mathf.Lerp(0.07f, 0.025f, f));
            }
            mast.Tube(path, radii, 6);
            for (int i = 2; i < 10; i += 2) // cross-bars
                mast.At(path[i], Quaternion.Euler(0f, i * 25f, 0f), Vector3.one).Box(new Vector3(0.7f - i * 0.05f, 0.03f, 0.03f));
            mast.At(path[10] + Vector3.up * 0.2f, Quaternion.Euler(-30f, 0f, 0f), new Vector3(1f, 0.3f, 1f)).Ball(0.4f, 10, 0f);
            mast.Spawn("Antenna", g, Look.Get(Look.Surface.Metal), false);
            var tip = new GameObject("AntennaTip").transform;
            tip.SetParent(g, false);
            tip.localPosition = path[10] + Vector3.up * 0.45f;
            var light = tip.gameObject.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.9f, 0.25f, 0.18f);
            light.range = 5f;
            light.intensity = 1.2f;
            new MeshBuilder().Ball(0.07f, 6).Spawn("Bulb", tip, Look.Glow(new Color(1f, 0.2f, 0.15f)), false, false);
            tip.gameObject.AddComponent<SignalRings>();

            MannequinSpot = new GameObject("MannequinStand").transform;
            MannequinSpot.SetParent(t, false);
            MannequinSpot.position = at + new Vector3(1.7f, 0f, -0.9f);
            MannequinSpot.rotation = Quaternion.Euler(0f, 60f, 0f);
            new MeshBuilder().Seed(12).Paint(Look.Mud).Lathe(new[] { new Vector2(0.5f, 0f), new Vector2(0.45f, 0.3f), new Vector2(0.001f, 0.3f) }, 12)
                .Spawn("Stand", MannequinSpot, Look.Get(Look.Surface.Bark), true);
            Props.Torch(t, at + new Vector3(-0.9f, 0f, 1.3f), 7f, 4);
        }

        /// <summary>Centre-right: three drop shafts side by side, each with a sign on a post.</summary>
        void BuildShafts(Transform t)
        {
            string[] names = { "PURGE", "EGG STEAL", "ESCAPE" };
            for (int i = 0; i < 3; i++)
            {
                var mouth = new Vector3(0.8f + i * 2.1f, 0f, 0.6f);
                var g = new GameObject("Shaft_" + names[i]).transform;
                g.SetParent(t, false);
                g.position = mouth;
                // The rim: a raised ring of packed earth round a dark hole. The shaft goes down 30 m.
                var rim = new MeshBuilder().Seed(30 + i).Paint(Look.Clay);
                rim.Lathe(new[] { new Vector2(0.95f, -0.02f), new Vector2(0.9f, 0.12f), new Vector2(0.72f, 0.15f), new Vector2(0.62f, 0.02f) }, 16, 0.05f, false, i);
                rim.Spawn("Rim", g, Look.Get(Look.Surface.Earth), true);
                var shaft = new MeshBuilder().Seed(40 + i).Paint(Look.Pitch);
                shaft.Lathe(new[] { new Vector2(0.62f, 0.02f), new Vector2(0.64f, -3f), new Vector2(0.68f, -12f), new Vector2(0.7f, -30f) }, 14, 0.06f, false, i); // the profile runs downward, so "outside" faces the hole's middle
                shaft.Spawn("Shaft", g, Look.Get(Look.Surface.Rock), false);
                Shafts.Add(g);
                // The sign: a crooked post with a board.
                var sign = new MeshBuilder().Seed(50 + i).Paint(Look.Mud);
                sign.Tube(new[] { new Vector3(0.95f, 0f, -0.75f), new Vector3(0.98f, 1.9f, -0.78f) }, new[] { 0.045f, 0.04f }, 5);
                sign.At(new Vector3(0.97f, 1.75f, -0.82f), Quaternion.Euler(0f, 0f, i % 2 == 0 ? 3f : -4f), Vector3.one).Box(new Vector3(1.25f, 0.42f, 0.05f));
                sign.Spawn("Sign", g, Look.Get(Look.Surface.Bark), true);
                var label = new GameObject("SignLabel").transform;
                label.SetParent(g, false);
                label.localPosition = new Vector3(0.97f, 1.75f, -0.85f);
                SignText.Make(label, names[i]);
            }
            Props.Torch(t, new Vector3(3.0f, 0f, 2.6f), 8f, 6);
        }

        /// <summary>Right corner: giant eggs piled where the wall curves up.</summary>
        void BuildEggPile(Transform t)
        {
            var rng = new System.Random(77);
            var centre = new Vector3(6.1f, 0.4f, -2.6f);
            for (int i = 0; i < 11; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = (float)rng.NextDouble() * 1.5f;
                float layer = i < 6 ? 0f : i < 9 ? 0.75f : 1.4f;
                var p = centre + new Vector3(Mathf.Cos(a) * r * (1f - layer * 0.3f), layer, Mathf.Sin(a) * r * (1f - layer * 0.3f));
                Props.Egg(t, p, 1.1f + (float)rng.NextDouble() * 0.35f, 100 + i);
            }
            Props.Torch(t, centre + new Vector3(-1.9f, -0.4f, 1.6f), 7f, 7);
        }

        /// <summary>Roots poking through the walls, a few rocks and bones on the floor.</summary>
        void BuildDressing(Transform t)
        {
            var rng = new System.Random(90);
            var roots = new MeshBuilder().Seed(91).Paint(Look.Mud);
            for (int i = 0; i < 18; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f;
                if (Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, HoleAngle)) < 20f) continue; // keep the launch hole clear
                float y = 3f + (float)rng.NextDouble() * 5.5f;
                Vector3 wall = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 8.05f + Vector3.up * y;
                Vector3 inward = -new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                roots.Tube(new[] { wall - inward * 0.2f, wall + inward * 0.5f + Vector3.down * 0.6f, wall + inward * 0.7f + Vector3.down * 1.6f },
                    new[] { 0.09f, 0.05f, 0.012f }, 5);
            }
            roots.Spawn("Roots", t, Look.Get(Look.Surface.Bark), false, false);
            for (int i = 0; i < 7; i++)
            {
                float a = (float)rng.NextDouble() * Mathf.PI * 2f, r = 4.2f + (float)rng.NextDouble() * 1.4f;
                var p = new Vector3(Mathf.Cos(a) * r, 0.1f, Mathf.Sin(a) * r);
                if (p.x > 0f && p.x < 7f && Mathf.Abs(p.z - 0.6f) < 1.6f) continue; // not over the shafts
                Props.Rock(t, p, new Vector3(0.6f, 0.4f, 0.5f) * (0.7f + (float)rng.NextDouble() * 0.8f), 200 + i);
            }
        }
    }
}
