using System.Collections.Generic;
using Extinction.Characters;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Re-skins a bird avatar as one of the unlockable birds at runtime. Every bird prefab
    /// (Resources/Birds/Bird_&lt;Kind&gt;, made by the editor's BirdBuilder) has the same part names and
    /// layout, so this copies each part's mesh, materials and pose from the chosen bird onto the
    /// avatar that's already in the scene: the rig, the hand targets and the fingertips stay as they are.
    /// Parts the chosen bird has and the scene's bird doesn't (an owl's face disc, a frigatebird's pouch)
    /// are added; parts it doesn't have are hidden. Used for the local player's bird (PlayerRole) and for
    /// other players' birds online (NetPlayer).
    /// </summary>
    public static class BirdLook
    {
        static readonly Dictionary<BirdKind, GameObject> Prefabs = new Dictionary<BirdKind, GameObject>();

        static GameObject Prefab(BirdKind kind)
        {
            if (Prefabs.TryGetValue(kind, out var p) && p != null) return p;
            p = Resources.Load<GameObject>("Birds/Bird_" + kind);
            Prefabs[kind] = p;
            return p;
        }

        /// <summary>Which bird an avatar currently looks like (set by Apply).</summary>
        public static BirdKind? Current(TurtleAvatar bird)
        {
            var tag = bird != null ? bird.GetComponent<BirdLookTag>() : null;
            return tag != null ? tag.kind : (BirdKind?)null;
        }

        /// <summary>Makes <paramref name="bird"/> look like <paramref name="kind"/>. Cheap to call again with the same kind.</summary>
        public static void Apply(TurtleAvatar bird, BirdKind kind)
        {
            if (bird == null) return;
            var tag = bird.GetComponent<BirdLookTag>();
            if (tag != null && tag.kind == kind) return;
            var prefab = Prefab(kind);
            var source = prefab != null ? prefab.GetComponent<TurtleAvatar>() : null;
            if (source == null) return; // birds not built yet: keep the scene's bird
            if (tag == null) tag = bird.gameObject.AddComponent<BirdLookTag>();
            tag.kind = kind;

            // Parts added for a previous bird go first.
            foreach (var extra in bird.GetComponentsInChildren<BirdLookPart>(true))
            {
                extra.transform.SetParent(null, false); // out of the way now; Destroy only happens at the end of the frame
                if (Application.isPlaying) Object.Destroy(extra.gameObject);
                else Object.DestroyImmediate(extra.gameObject); // screenshots and builders call this in edit mode
            }

            var hiddenInSource = new HashSet<Renderer>(source.hiddenForLocal ?? new Renderer[0]);
            var hidden = new List<Renderer>();
            var used = new HashSet<Renderer>();

            if (source.head != null && bird.head != null) bird.head.localScale = source.head.localScale;

            foreach (var src in prefab.GetComponentsInChildren<MeshRenderer>(true))
            {
                string path = PathOf(src.transform, prefab.transform);
                var match = bird.transform.Find(path);
                var dst = match != null ? match.GetComponent<MeshRenderer>() : null;
                if (dst == null)
                {
                    // A part only this bird has: add it under the same parent.
                    string parentPath = PathOf(src.transform.parent, prefab.transform);
                    var parent = parentPath.Length == 0 ? bird.transform : bird.transform.Find(parentPath);
                    if (parent == null) continue;
                    var go = new GameObject(src.name);
                    go.layer = parent.gameObject.layer;
                    go.transform.SetParent(parent, false);
                    go.AddComponent<BirdLookPart>();
                    go.AddComponent<MeshFilter>();
                    dst = go.AddComponent<MeshRenderer>();
                }
                dst.transform.localPosition = src.transform.localPosition;
                dst.transform.localRotation = src.transform.localRotation;
                dst.transform.localScale = src.transform.localScale;
                dst.GetComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh;
                dst.sharedMaterials = src.sharedMaterials;
                dst.enabled = true;
                used.Add(dst);
                if (hiddenInSource.Contains(src)) hidden.Add(dst);
            }

            // Anything the chosen bird doesn't have is switched off (the vulture's extra pair of eyes...).
            foreach (var r in bird.GetComponentsInChildren<MeshRenderer>(true))
                if (!used.Contains(r) && IsBirdPart(r, bird)) r.enabled = false;

            bird.hiddenForLocal = hidden.ToArray();
            bird.ApplyLocalVisibility();
        }

        /// <summary>Only the bird's own body parts (not cosmetics, effects or anything parented later).</summary>
        static bool IsBirdPart(Renderer r, TurtleAvatar bird)
        {
            var mf = r.GetComponent<MeshFilter>();
            return mf != null && mf.sharedMesh != null && mf.sharedMesh.name.StartsWith("Bird_");
        }

        static string PathOf(Transform t, Transform root)
        {
            if (t == root) return "";
            var names = new List<string>();
            for (var x = t; x != null && x != root; x = x.parent) names.Add(x.name);
            names.Reverse();
            return string.Join("/", names);
        }
    }

    /// <summary>Marks which bird an avatar has been re-skinned as.</summary>
    public class BirdLookTag : MonoBehaviour { public BirdKind kind; }

    /// <summary>Marks a part BirdLook added (removed again when the bird changes).</summary>
    public class BirdLookPart : MonoBehaviour { }
}
