using System.Collections.Generic;
using System.IO;
using Extinction.Cosmetics;
using Extinction.Visuals;
using UnityEditor;
using UnityEngine;
using Random = System.Random;

namespace Extinction.EditorTools
{
    /// <summary>
    /// Generates every cosmetic (all original, made from code in the same toon/pixel style as the
    /// turtle), saves each as a prefab in Assets/Extinction/Art/Cosmetics, and writes the list with names,
    /// slots and seaweed prices to Resources/CosmeticCatalog.asset, which the game loads at runtime.
    ///
    /// Each prefab's origin is its anchor on the turtle, in the turtle's own measurements:
    /// - Head / Face items: the head pivot (centre of the round skull, radii 0.185 x 0.17 x 0.175, +Z forward;
    ///   the dot eyes sit on the front-sides).
    /// - Neck / Back items: the body pivot (torso 0.42 x 0.48 x 0.34; the shell is the back half of an oval
    ///   centred at (0, -0.03, -0.04) with radii 0.25 x 0.29 x 0.24; the neck leaves the body at (0, 0.19, 0.03)).
    /// Menu: Extinction/Build Cosmetics.
    /// </summary>
    public static class CosmeticBuilder
    {
        public const string Folder = StyleKit.ArtFolder + "/Cosmetics";
        public const string CatalogPath = "Assets/Extinction/Resources/CosmeticCatalog.asset";

        static readonly Vector3 Skull = new Vector3(0.185f, 0.17f, 0.175f);
        static readonly Vector3 ShellCentre = new Vector3(0f, -0.03f, -0.04f);
        static readonly Vector3 ShellRadii = new Vector3(0.25f, 0.29f, 0.24f);

        static Random _rng;
        static int _meshCount;
        static string _current;

        [MenuItem("Extinction/Build Cosmetics")]
        public static void BuildMenu()
        {
            StyleKit.BuildAll();
            Build();
        }

        public static CosmeticCatalog Build()
        {
            if (StyleKit.Cosmetic == null) StyleKit.BuildAll();
            Directory.CreateDirectory(Folder);
            Directory.CreateDirectory(Path.GetDirectoryName(CatalogPath));
            foreach (var guid in AssetDatabase.FindAssets("Cosmetic_ t:Mesh", new[] { MeshKit.MeshFolder }))
                AssetDatabase.DeleteAsset(AssetDatabase.GUIDToAssetPath(guid));
            _rng = new Random(777);
            _meshCount = 0;

            // Prices: a round pays roughly 10-20 seaweed (see Seaweed's reward table), so 35-75 is
            // about 3 to 6 rounds per item. Keep new items in that range.
            var items = new List<CosmeticItem>
            {
                Make("leaf_cap", "Leaf Cap", CosmeticSlot.Head, 40, LeafCap),
                Make("coconut_helmet", "Coconut Helmet", CosmeticSlot.Head, 50, CoconutHelmet),
                Make("flower_crown", "Flower Crown", CosmeticSlot.Head, 55, FlowerCrown),
                Make("lucky_starfish", "Lucky Starfish", CosmeticSlot.Head, 35, Starfish),
                Make("propeller_cap", "Propeller Cap", CosmeticSlot.Head, 70, PropellerCap),
                Make("sandcastle_crown", "Sandcastle Crown", CosmeticSlot.Head, 75, SandcastleCrown),
                Make("shell_shades", "Shell Shades", CosmeticSlot.Face, 55, ShellShades),
                Make("snorkel", "Snorkel", CosmeticSlot.Face, 60, Snorkel),
                Make("kelp_scarf", "Kelp Scarf", CosmeticSlot.Neck, 45, KelpScarf),
                Make("pebble_necklace", "Pebble Necklace", CosmeticSlot.Neck, 65, PebbleNecklace),
                Make("little_sail", "Little Sail", CosmeticSlot.Back, 65, LittleSail),
                Make("barnacles", "Barnacle Patch", CosmeticSlot.Back, 40, Barnacles),
            };

            var catalog = AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CosmeticCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }
            catalog.items = items.ToArray();
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Extinction] {items.Count} cosmetics saved to {Folder} and {CatalogPath}");
            return catalog;
        }

        static CosmeticItem Make(string id, string name, CosmeticSlot slot, int price, System.Action<Transform> build)
        {
            _current = id;
            var root = new GameObject(id);
            build(root.transform);
            string path = $"{Folder}/{id}.prefab";
            var prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return new CosmeticItem { id = id, displayName = name, slot = slot, price = price, prefab = prefab };
        }

        // ================================================================== head

        /// <summary>A bunch of fresh tropical leaves sprouting from the top of the head, drooping round it.</summary>
        static void LeafCap(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var crown = new Vector3(0f, Skull.y - 0.01f, -0.01f);
            for (int i = 0; i < 7; i++)
            {
                float yaw = i / 7f * 360f + Range(-10f, 10f);
                var leaf = MeshKit.Frond(Range(0.22f, 0.28f), Range(0.06f, 0.075f), 0.07f, 6,
                    new Color(0.35f, 0.62f, 0.25f), new Color(0.62f, 0.86f, 0.35f), 0.3f);
                parts.Add((leaf, Matrix4x4.TRS(crown, Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-22f, 0f, 0f), Vector3.one)));
            }
            var stem = new List<Vector3> { crown, crown + new Vector3(0.01f, 0.05f, 0f), crown + new Vector3(0.03f, 0.08f, -0.01f) };
            parts.Add((MeshKit.Tube(stem, new List<float> { 0.014f, 0.01f, 0.006f }, 6, (i, s) => new Color(0.45f, 0.35f, 0.2f)), Matrix4x4.identity));
            Add(root, "Leaves", MeshKit.Combine(parts), StyleKit.Cosmetic);
        }

        /// <summary>Half a coconut shell worn as a helmet, with the three little dots on top.</summary>
        static void CoconutHelmet(Transform root)
        {
            var dome = MeshKit.Dome(0.205f, 0.16f, 10, 24, new Color(0.47f, 0.31f, 0.19f), 0.04f);
            // Darker hairy rings round the shell (vertex colours), so it reads as a coconut.
            var cols = dome.colors;
            var verts = dome.vertices;
            for (int i = 0; i < cols.Length; i++)
            {
                float band = Mathf.Sin(verts[i].y * 120f + Mathf.Atan2(verts[i].x, verts[i].z) * 3f);
                cols[i] = band > 0.6f ? new Color(0.36f, 0.23f, 0.14f) : cols[i];
            }
            dome.colors = cols;
            var parts = new List<(Mesh, Matrix4x4)> { (dome, Matrix4x4.identity) };
            var rim = MeshKit.Annulus(0.19f, 0.225f, 24, new Color(0.93f, 0.88f, 0.78f), faceDown: true);
            parts.Add((rim, Matrix4x4.Translate(new Vector3(0f, 0.002f, 0f))));
            for (int i = 0; i < 3; i++)
            {
                float a = i / 3f * Mathf.PI * 2f + 0.4f;
                parts.Add((MeshKit.Blob(new Vector3(0.025f, 0.012f, 0.025f), new Color(0.2f, 0.12f, 0.08f), 1),
                    Matrix4x4.Translate(new Vector3(Mathf.Cos(a) * 0.03f, 0.158f, Mathf.Sin(a) * 0.03f))));
            }
            Add(root, "Coconut", MeshKit.Combine(parts), StyleKit.Cosmetic, new Vector3(0f, 0.045f, -0.015f), Quaternion.Euler(-8f, 0f, 0f));
        }

        /// <summary>A green vine ring round the top of the head with bright five-petal flowers on it.</summary>
        static void FlowerCrown(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            const float y = 0.105f, r = 0.158f;
            parts.Add((Ring(r, 0.013f, new Color(0.3f, 0.58f, 0.28f), 32), Matrix4x4.Translate(new Vector3(0f, y, 0f))));
            var petals = new[] { new Color(1f, 0.55f, 0.7f), new Color(1f, 0.97f, 0.92f), new Color(1f, 0.7f, 0.35f), new Color(0.75f, 0.6f, 1f) };
            for (int i = 0; i < 8; i++)
            {
                float a = i / 8f * Mathf.PI * 2f;
                var outward = new Vector3(Mathf.Sin(a), 0.35f, Mathf.Cos(a)).normalized;
                var at = new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r);
                var face = Quaternion.FromToRotation(Vector3.up, outward);
                Color col = petals[i % petals.Length];
                for (int k = 0; k < 5; k++)
                {
                    float pa = k / 5f * 360f;
                    var petal = MeshKit.Blob(new Vector3(0.032f, 0.01f, 0.05f), col, 1);
                    parts.Add((petal, Matrix4x4.TRS(at, face * Quaternion.Euler(0f, pa, 0f), Vector3.one) * Matrix4x4.Translate(new Vector3(0f, 0f, 0.022f))));
                }
                parts.Add((MeshKit.Blob(Vector3.one * 0.022f, new Color(1f, 0.85f, 0.25f), 1), Matrix4x4.TRS(at + outward * 0.006f, face, Vector3.one)));
            }
            Add(root, "Crown", MeshKit.Combine(parts), StyleKit.Cosmetic);
        }

        /// <summary>A chubby orange starfish stuck on top of the head at a jaunty angle.</summary>
        static void Starfish(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var orange = new Color(1f, 0.55f, 0.32f);
            for (int i = 0; i < 5; i++)
            {
                float a = i / 5f * Mathf.PI * 2f;
                var dir = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var path = new List<Vector3>();
                var radii = new List<float>();
                for (int k = 0; k <= 5; k++)
                {
                    float f = k / 5f;
                    path.Add(dir * (0.012f + f * 0.1f) + Vector3.down * f * f * 0.03f); // arms curl down round the head
                    radii.Add(Mathf.Lerp(0.026f, 0.008f, f));
                }
                parts.Add((MeshKit.Tube(path, radii, 8, (k, s) => k % 2 == 0 ? orange : orange * 1.08f), Matrix4x4.Scale(new Vector3(1f, 0.55f, 1f))));
            }
            parts.Add((MeshKit.Blob(new Vector3(0.06f, 0.03f, 0.06f), orange * 1.05f, 2), Matrix4x4.identity));
            // Little pale bumps along the top.
            for (int i = 0; i < 15; i++)
            {
                float a = (i % 5) / 5f * Mathf.PI * 2f;
                float f = 0.25f + (i / 5) * 0.25f;
                var p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * (0.012f + f * 0.1f) + Vector3.down * f * f * 0.03f * 0.55f;
                parts.Add((MeshKit.Blob(Vector3.one * 0.012f, new Color(1f, 0.85f, 0.7f), 0), Matrix4x4.Translate(p + Vector3.up * Mathf.Lerp(0.014f, 0.005f, f))));
            }
            Add(root, "Starfish", MeshKit.Combine(parts), StyleKit.Cosmetic, new Vector3(0.06f, 0.158f, 0.02f), Quaternion.Euler(8f, 20f, -22f));
        }

        /// <summary>A striped beanie with a button on top and a propeller that spins.</summary>
        static void PropellerCap(Transform root)
        {
            var cap = MeshKit.Dome(0.19f, 0.125f, 8, 24, Color.white, 0.03f);
            var verts = cap.vertices;
            var cols = new Color[verts.Length];
            var stripes = new[] { new Color(1f, 0.35f, 0.3f), new Color(1f, 0.85f, 0.25f), new Color(0.3f, 0.6f, 1f), new Color(0.4f, 0.85f, 0.45f) };
            for (int i = 0; i < verts.Length; i++)
            {
                float a = Mathf.Atan2(verts[i].x, verts[i].z) / (Mathf.PI * 2f) + 0.5f;
                cols[i] = stripes[Mathf.FloorToInt(a * 8f) % stripes.Length];
            }
            cap.colors = cols;
            var parts = new List<(Mesh, Matrix4x4)> { (cap, Matrix4x4.identity) };
            var stem = new List<Vector3> { new Vector3(0f, 0.12f, 0f), new Vector3(0f, 0.17f, 0f) };
            parts.Add((MeshKit.Tube(stem, new List<float> { 0.012f, 0.01f }, 8, (i, s) => new Color(0.85f, 0.85f, 0.88f)), Matrix4x4.identity));
            parts.Add((MeshKit.Blob(new Vector3(0.035f, 0.02f, 0.035f), new Color(1f, 0.35f, 0.3f), 1), Matrix4x4.Translate(new Vector3(0f, 0.125f, 0f))));
            var hat = Add(root, "Cap", MeshKit.Combine(parts), StyleKit.Cosmetic, new Vector3(0f, 0.06f, -0.01f), Quaternion.Euler(-6f, 0f, 0f));

            var blades = new List<(Mesh, Matrix4x4)>();
            foreach (var (side, col) in new[] { (1f, new Color(1f, 0.85f, 0.25f)), (-1f, new Color(1f, 0.35f, 0.3f)) })
                blades.Add((MeshKit.Blob(new Vector3(0.16f, 0.01f, 0.04f), col, 1),
                    Matrix4x4.TRS(new Vector3(side * 0.08f, 0f, 0f), Quaternion.Euler(side * 12f, 0f, 0f), Vector3.one)));
            blades.Add((MeshKit.Blob(Vector3.one * 0.022f, new Color(0.85f, 0.85f, 0.88f), 1), Matrix4x4.identity));
            var prop = Add(hat.transform, "Propeller", MeshKit.Combine(blades), StyleKit.Cosmetic, Vector3.zero, Quaternion.identity);
            prop.transform.localPosition = new Vector3(0f, 0.172f, 0f);
            prop.AddComponent<Spinner>().degreesPerSecond = 420f;
        }

        /// <summary>A crown of little sandcastle towers with battlements, a shell, and a tiny flag.</summary>
        static void SandcastleCrown(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var sand = new Color(0.93f, 0.8f, 0.56f);
            var sandDark = new Color(0.82f, 0.68f, 0.45f);
            const float r = 0.135f;
            parts.Add((Ring(r, 0.03f, sandDark, 28, 0.15f), Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(1f, 0.7f, 1f))));
            for (int i = 0; i < 6; i++)
            {
                float a = i / 6f * Mathf.PI * 2f;
                var at = new Vector3(Mathf.Sin(a) * r, 0.04f, Mathf.Cos(a) * r);
                var rot = Quaternion.Euler(0f, a * Mathf.Rad2Deg, 0f);
                float h = i == 0 ? 0.1f : 0.075f;
                var tower = new List<Vector3> { at - Vector3.up * 0.03f, at + Vector3.up * h * 0.5f, at + Vector3.up * h };
                parts.Add((MeshKit.Tube(tower, new List<float> { 0.034f, 0.03f, 0.03f }, 8, (k, s) => k % 2 == 0 ? sand : sandDark, true, true, false, 0.12f, i), Matrix4x4.identity));
                // Battlements: four little blocks round the top of each tower.
                for (int k = 0; k < 4; k++)
                {
                    var off = Quaternion.Euler(0f, k * 90f + 45f, 0f) * new Vector3(0f, 0f, 0.024f);
                    parts.Add((MeshKit.RoundedBox(new Vector3(0.018f, 0.02f, 0.018f), 0.004f, 1, sand), Matrix4x4.TRS(at + Vector3.up * (h + 0.009f) + off, rot, Vector3.one)));
                }
            }
            // A tiny flag on the front tower and a pink shell stuck on the band.
            var front = new Vector3(0f, 0.04f, r);
            var pole = new List<Vector3> { front + Vector3.up * 0.1f, front + Vector3.up * 0.19f };
            parts.Add((MeshKit.Tube(pole, new List<float> { 0.004f, 0.004f }, 5, (k, s) => new Color(0.55f, 0.4f, 0.25f)), Matrix4x4.identity));
            parts.Add((Triangle(front + Vector3.up * 0.185f, front + Vector3.up * 0.15f, front + new Vector3(0.06f, 0.168f, 0.005f), new Color(0.95f, 0.3f, 0.3f)), Matrix4x4.identity));
            parts.Add((MeshKit.Blob(new Vector3(0.03f, 0.012f, 0.026f), new Color(1f, 0.7f, 0.72f), 1),
                Matrix4x4.TRS(new Vector3(Mathf.Sin(0.52f) * (r + 0.026f), 0.02f, Mathf.Cos(0.52f) * (r + 0.026f)), Quaternion.Euler(80f, 30f, 0f), Vector3.one)));
            Add(root, "Castle", MeshKit.Combine(parts), StyleKit.Cosmetic, new Vector3(0f, 0.1f, -0.005f), Quaternion.Euler(-5f, 0f, 0f));
        }

        // ================================================================== face

        static Vector3 OnSkull(Vector3 d)
        {
            d.Normalize();
            float k = 1f / Mathf.Sqrt(d.x * d.x / (Skull.x * Skull.x) + d.y * d.y / (Skull.y * Skull.y) + d.z * d.z / (Skull.z * Skull.z));
            return d * k;
        }

        /// <summary>Round sunglasses with shell-pink rims, one lens over each side eye, joined over the snout.</summary>
        static void ShellShades(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var rimCol = new Color(1f, 0.62f, 0.68f);
            foreach (int side in new[] { -1, 1 })
            {
                var dir = new Vector3(side, 0.12f, 0.62f).normalized; // the same place the eyes are built
                var at = OnSkull(dir) + dir * 0.022f;
                var face = Quaternion.FromToRotation(Vector3.up, dir);
                parts.Add((MeshKit.Disc(0.056f, 20, new Color(0.08f, 0.1f, 0.16f), new Color(0.15f, 0.22f, 0.32f)), Matrix4x4.TRS(at, face, Vector3.one)));
                parts.Add((Ring(0.058f, 0.009f, rimCol, 20), Matrix4x4.TRS(at, face, Vector3.one)));
                // Arm back towards where an ear would be.
                var arm = new List<Vector3> { at + Quaternion.AngleAxis(-90f * side, Vector3.up) * Vector3.forward * 0.0f + new Vector3(side * 0.01f, 0f, -0.05f), new Vector3(side * 0.19f, 0.02f, -0.02f), new Vector3(side * 0.175f, 0.0f, -0.1f) };
                parts.Add((MeshKit.Tube(arm, new List<float> { 0.007f, 0.007f, 0.006f }, 6, (k, s) => rimCol), Matrix4x4.identity));
            }
            var l = OnSkull(new Vector3(-1f, 0.12f, 0.62f)) + new Vector3(0.03f, 0.03f, 0.04f);
            var bridge = new List<Vector3> { l, new Vector3(-0.07f, 0.06f, 0.18f), new Vector3(0f, 0.065f, 0.195f), new Vector3(0.07f, 0.06f, 0.18f), Vector3.Scale(l, new Vector3(-1f, 1f, 1f)) };
            parts.Add((MeshKit.Tube(bridge, new List<float> { 0.008f, 0.008f, 0.008f, 0.008f, 0.008f }, 6, (k, s) => rimCol), Matrix4x4.identity));
            Add(root, "Shades", MeshKit.Combine(parts), StyleKit.CosmeticShiny);
        }

        /// <summary>A bright snorkel running up the side of the head, held on by a strap.</summary>
        static void Snorkel(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var path = new List<Vector3>
            {
                new Vector3(0.07f, -0.1f, 0.15f), new Vector3(0.15f, -0.1f, 0.1f), new Vector3(0.2f, -0.03f, 0.04f),
                new Vector3(0.21f, 0.08f, 0.0f), new Vector3(0.2f, 0.2f, -0.02f), new Vector3(0.19f, 0.3f, -0.03f),
            };
            var radii = new List<float> { 0.02f, 0.021f, 0.021f, 0.021f, 0.021f, 0.024f };
            parts.Add((MeshKit.Tube(path, radii, 10, (k, s) => k >= 5 ? new Color(1f, 0.45f, 0.2f) : new Color(1f, 0.85f, 0.2f)), Matrix4x4.identity));
            parts.Add((MeshKit.Blob(new Vector3(0.05f, 0.035f, 0.035f), new Color(1f, 0.45f, 0.2f), 1), Matrix4x4.Translate(new Vector3(0.19f, 0.31f, -0.03f))));
            // Strap round the head, tilted, and the clip that holds the tube.
            parts.Add((Ring(0.188f, 0.012f, new Color(0.18f, 0.2f, 0.26f), 32), Matrix4x4.TRS(new Vector3(0f, 0.04f, 0f), Quaternion.Euler(-12f, 0f, 0f), new Vector3(1f, 1f, 0.97f))));
            parts.Add((MeshKit.RoundedBox(new Vector3(0.03f, 0.04f, 0.035f), 0.008f, 2, new Color(0.18f, 0.2f, 0.26f)), Matrix4x4.Translate(new Vector3(0.205f, 0.05f, 0.005f))));
            parts.Add((MeshKit.Blob(new Vector3(0.05f, 0.03f, 0.03f), new Color(0.18f, 0.2f, 0.26f), 1), Matrix4x4.Translate(new Vector3(0.06f, -0.1f, 0.16f))));
            Add(root, "Snorkel", MeshKit.Combine(parts), StyleKit.CosmeticShiny);
        }

        // ================================================================== neck

        /// <summary>A loop of ragged kelp round the neck with two long ends hanging down the front.</summary>
        static void KelpScarf(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var kelp = new Color(0.42f, 0.55f, 0.22f);
            parts.Add((Ring(0.125f, 0.035f, kelp, 28, 0.25f), Matrix4x4.TRS(new Vector3(0f, 0.17f, 0.03f), Quaternion.Euler(-10f, 0f, 0f), new Vector3(1f, 0.75f, 1f))));
            foreach (var (x, len, tilt) in new[] { (0.055f, 0.26f, 8f), (0.1f, 0.2f, 18f) })
            {
                var end = MeshKit.Frond(len, 0.045f, 0.02f, 6, kelp * 0.95f, new Color(0.55f, 0.68f, 0.28f), 0.15f);
                var rot = Quaternion.LookRotation(new Vector3(Mathf.Sin(tilt * Mathf.Deg2Rad) * 0.4f, -1f, 0.18f), Vector3.forward);
                parts.Add((end, Matrix4x4.TRS(new Vector3(x, 0.15f, 0.175f), rot, Vector3.one)));
            }
            Add(root, "Kelp", MeshKit.Combine(parts), StyleKit.Cosmetic);
        }

        /// <summary>Smooth beach pebbles of every colour on a string, with one shiny pearl at the front.</summary>
        static void PebbleNecklace(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var tilt = Matrix4x4.TRS(new Vector3(0f, 0.155f, 0.035f), Quaternion.Euler(-24f, 0f, 0f), Vector3.one);
            const float r = 0.14f;
            parts.Add((Ring(r, 0.004f, new Color(0.55f, 0.42f, 0.3f), 32), tilt));
            var cols = new[] { new Color(0.55f, 0.75f, 0.85f), new Color(0.95f, 0.7f, 0.55f), new Color(0.7f, 0.85f, 0.6f), new Color(0.85f, 0.8f, 0.95f), new Color(0.95f, 0.9f, 0.7f) };
            for (int i = 0; i < 13; i++)
            {
                float a = (i - 6) / 13f * Mathf.PI * 1.3f; // round the front half, where people can see them
                var p = new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r);
                var size = new Vector3(Range(0.026f, 0.034f), Range(0.018f, 0.024f), Range(0.02f, 0.026f));
                if (i == 6) continue;
                parts.Add((MeshKit.Blob(size, cols[i % cols.Length], 1), tilt * Matrix4x4.TRS(p, Quaternion.Euler(0f, a * Mathf.Rad2Deg, Range(-20f, 20f)), Vector3.one)));
            }
            parts.Add((MeshKit.Blob(Vector3.one * 0.045f, new Color(1f, 0.98f, 0.96f), 2), tilt * Matrix4x4.Translate(new Vector3(0f, -0.022f, r + 0.008f))));
            Add(root, "Necklace", MeshKit.Combine(parts), StyleKit.CosmeticShiny);
        }

        // ================================================================== back

        static Vector3 OnShell(float yaw, float y)
        {
            // yaw 0 = straight back, +-90 = the sides.
            float ring = Mathf.Sqrt(Mathf.Max(0f, 1f - (y * y) / (ShellRadii.y * ShellRadii.y)));
            float a = yaw * Mathf.Deg2Rad;
            return ShellCentre + new Vector3(Mathf.Sin(a) * ShellRadii.x * ring, y, -Mathf.Cos(a) * ShellRadii.z * ring);
        }

        static Vector3 ShellNormal(Vector3 p)
        {
            var q = p - ShellCentre;
            return new Vector3(q.x / (ShellRadii.x * ShellRadii.x), q.y / (ShellRadii.y * ShellRadii.y), q.z / (ShellRadii.z * ShellRadii.z)).normalized;
        }

        /// <summary>A little mast stuck in the shell with a striped sail and a pennant: sail away from the bird.</summary>
        static void LittleSail(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var wood = new Color(0.6f, 0.43f, 0.28f);
            var basePos = OnShell(0f, 0.04f);
            var mast = new List<Vector3> { basePos + new Vector3(0f, -0.02f, 0.02f), basePos + new Vector3(0f, 0.3f, -0.01f), basePos + new Vector3(0f, 0.58f, -0.02f) };
            parts.Add((MeshKit.Tube(mast, new List<float> { 0.016f, 0.013f, 0.01f }, 8, (k, s) => wood), Matrix4x4.identity));
            var boom = new List<Vector3> { basePos + new Vector3(0f, 0.12f, -0.01f), basePos + new Vector3(0f, 0.11f, -0.27f) };
            parts.Add((MeshKit.Tube(boom, new List<float> { 0.009f, 0.008f }, 6, (k, s) => wood), Matrix4x4.identity));
            // The sail: a triangle from the top of the mast to the end of the boom, bellied out a little to one side.
            var sail = SailMesh(basePos + new Vector3(0f, 0.56f, -0.025f), basePos + new Vector3(0f, 0.13f, -0.02f), basePos + new Vector3(0f, 0.125f, -0.26f));
            parts.Add((sail, Matrix4x4.identity));
            parts.Add((Triangle(basePos + new Vector3(0f, 0.585f, -0.02f), basePos + new Vector3(0f, 0.545f, -0.02f), basePos + new Vector3(0f, 0.57f, -0.1f), new Color(0.3f, 0.6f, 1f)), Matrix4x4.identity));
            parts.Add((MeshKit.Blob(new Vector3(0.06f, 0.025f, 0.06f), wood * 0.9f, 1), Matrix4x4.TRS(basePos, Quaternion.FromToRotation(Vector3.up, ShellNormal(basePos)), Vector3.one)));
            Add(root, "Sail", MeshKit.Combine(parts), StyleKit.Cosmetic);
        }

        /// <summary>A cluster of little volcano-shaped barnacles crusted on the shell.</summary>
        static void Barnacles(Transform root)
        {
            var parts = new List<(Mesh, Matrix4x4)>();
            var spots = new[] { (-30f, -0.05f), (-12f, 0.02f), (-40f, 0.08f), (-20f, 0.12f), (-48f, -0.02f), (-5f, -0.09f), (-28f, 0.17f), (-55f, 0.1f), (8f, 0.06f) };
            foreach (var (yaw, y) in spots)
            {
                var p = OnShell(yaw, y);
                var n = ShellNormal(p);
                float s = Range(0.75f, 1.25f);
                var cone = new List<Vector3> { Vector3.zero, Vector3.up * 0.018f * s, Vector3.up * 0.03f * s };
                var radii = new List<float> { 0.032f * s, 0.024f * s, 0.013f * s };
                var shell = MeshKit.Tube(cone, radii, 9, (k, t) => k == 0 ? new Color(0.78f, 0.76f, 0.72f) : new Color(0.93f, 0.92f, 0.88f), false, false, false, 0.18f, Mathf.RoundToInt(yaw));
                var m = Matrix4x4.TRS(p - n * 0.004f, Quaternion.FromToRotation(Vector3.up, n), Vector3.one);
                parts.Add((shell, m));
                parts.Add((MeshKit.Disc(0.013f * s, 9, new Color(0.25f, 0.22f, 0.24f), new Color(0.4f, 0.37f, 0.38f)), m * Matrix4x4.Translate(Vector3.up * 0.028f * s)));
            }
            Add(root, "Barnacles", MeshKit.Combine(parts), StyleKit.Cosmetic);
        }

        // ================================================================== helpers

        static float Range(float a, float b) => a + (float)_rng.NextDouble() * (b - a);

        /// <summary>A closed ring (torus) lying flat in XZ.</summary>
        static Mesh Ring(float radius, float thickness, Color color, int segments, float wobble = 0f)
        {
            var path = new List<Vector3>();
            var radii = new List<float>();
            for (int i = 0; i <= segments; i++)
            {
                float a = i / (float)segments * Mathf.PI * 2f;
                path.Add(new Vector3(Mathf.Sin(a) * radius, 0f, Mathf.Cos(a) * radius));
                radii.Add(thickness);
            }
            return MeshKit.Tube(path, radii, 8, (i, s) => color, false, false, false, wobble, segments);
        }

        /// <summary>A flat double-sided triangle (flags, pennants).</summary>
        static Mesh Triangle(Vector3 a, Vector3 b, Vector3 c, Color color)
        {
            var v = new List<Vector3> { a, b, c, a, b, c };
            var t = new List<int> { 0, 1, 2, 3, 5, 4 };
            var n = Vector3.Cross(b - a, c - a).normalized;
            var cols = new List<Color> { color, color, color, color, color, color };
            var uv = new List<Vector2> { Vector2.zero, Vector2.up, Vector2.right, Vector2.zero, Vector2.up, Vector2.right };
            return MeshKit.Finish(v, t, cols, uv, new List<Vector3> { n, n, n, -n, -n, -n }, keepNormals: true);
        }

        /// <summary>A double-sided, slightly bellied triangular sail with two coloured stripes.</summary>
        static Mesh SailMesh(Vector3 top, Vector3 tack, Vector3 clew)
        {
            const int n = 8;
            var v = new List<Vector3>();
            var c = new List<Color>();
            var uv = new List<Vector2>();
            var t = new List<int>();
            for (int i = 0; i <= n; i++)
            for (int j = 0; j <= n - i; j++)
            {
                float u = i / (float)n, w = j / (float)n;
                var p = tack + (clew - tack) * u + (top - tack) * w;
                float belly = u * w * (1f - u - w) * 4f; // zero along every edge
                p.x += belly * 0.12f;
                v.Add(p);
                float stripe = Mathf.Repeat(w * 3f, 1f);
                c.Add(stripe < 0.28f ? new Color(0.95f, 0.35f, 0.3f) : new Color(1f, 0.97f, 0.92f));
                uv.Add(new Vector2(u, w));
            }
            int Index(int i, int j) { int k = 0; for (int r = 0; r < i; r++) k += n - r + 1; return k + j; }
            for (int i = 0; i < n; i++)
            for (int j = 0; j < n - i; j++)
            {
                t.AddRange(new[] { Index(i, j), Index(i + 1, j), Index(i, j + 1) });
                if (j < n - i - 1) t.AddRange(new[] { Index(i + 1, j), Index(i + 1, j + 1), Index(i, j + 1) });
            }
            var front = MeshKit.Finish(v, t, c, uv);
            var back = Object.Instantiate(front);
            var bt = back.triangles;
            for (int i = 0; i < bt.Length; i += 3) (bt[i + 1], bt[i + 2]) = (bt[i + 2], bt[i + 1]);
            back.triangles = bt;
            back.RecalculateNormals();
            return MeshKit.Combine(new[] { (front, Matrix4x4.identity), (back, Matrix4x4.identity) });
        }

        static GameObject Add(Transform parent, string name, Mesh mesh, Material mat, Vector3? pos = null, Quaternion? rot = null)
        {
            mesh = MeshKit.Save(mesh, $"Cosmetic_{_current}_{name}_{_meshCount++:00}");
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos ?? Vector3.zero;
            go.transform.localRotation = rot ?? Quaternion.identity;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }
    }
}
