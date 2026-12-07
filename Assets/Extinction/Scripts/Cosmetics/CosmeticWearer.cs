using System.Collections.Generic;
using Extinction.Characters;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace Extinction.Cosmetics
{
    /// <summary>
    /// Puts cosmetics on a turtle. Head and Face items go on the head, Neck and Back items on the body,
    /// so they follow the turtle however it moves. What it wears depends on <see cref="source"/>:
    /// - LocalPlayer: whatever you have equipped (updates when you buy or swap at the shop).
    /// - Fixed: the ids in <see cref="fixedItems"/> (display turtles).
    /// - Random: a random outfit picked from <see cref="randomSeed"/> (AI turtles).
    /// On your own turtle, head and face items only cast shadows so they never block your view.
    /// </summary>
    [DisallowMultipleComponent]
    public class CosmeticWearer : MonoBehaviour
    {
        public enum Source { LocalPlayer, Fixed, Random }

        public Source source = Source.Fixed;
        public string[] fixedItems = new string[0];
        public int randomSeed;

        TurtleAvatar _avatar;
        readonly Dictionary<CosmeticSlot, (string id, GameObject go)> _worn = new Dictionary<CosmeticSlot, (string, GameObject)>();

        void OnEnable()
        {
            _avatar = GetComponent<TurtleAvatar>();
            if (source == Source.LocalPlayer)
            {
                CosmeticState.Changed += Refresh;
                Economy.Seaweed.Changed += OnSeaweed; // PC mode switching on unlocks everything
            }
            Refresh();
        }

        void OnDisable()
        {
            CosmeticState.Changed -= Refresh;
            Economy.Seaweed.Changed -= OnSeaweed;
        }

        void OnSeaweed(int _) => Refresh();

        /// <summary>Switches what it wears (e.g. a display turtle) and refreshes.</summary>
        public void Wear(params string[] ids)
        {
            CosmeticState.Changed -= Refresh;
            Economy.Seaweed.Changed -= OnSeaweed;
            source = Source.Fixed;
            fixedItems = ids ?? new string[0];
            Refresh();
        }

        /// <summary>Works out the outfit and swaps only the slots that changed.</summary>
        public void Refresh()
        {
            var catalog = CosmeticCatalog.Instance;
            if (_avatar == null) _avatar = GetComponent<TurtleAvatar>();
            if (catalog == null || _avatar == null) return;
            if (_worn.Count == 0) ClearStray();
            var want = new Dictionary<CosmeticSlot, CosmeticItem>();
            switch (source)
            {
                case Source.LocalPlayer:
                    foreach (CosmeticSlot slot in System.Enum.GetValues(typeof(CosmeticSlot)))
                    {
                        var item = catalog.Find(CosmeticState.Equipped(slot));
                        if (item != null && CosmeticState.Owns(item.id)) want[slot] = item;
                    }
                    break;
                case Source.Fixed:
                    foreach (var id in fixedItems)
                        if (catalog.Find(id) is CosmeticItem f) want[f.slot] = f;
                    break;
                case Source.Random:
                    var rng = new System.Random(randomSeed);
                    foreach (CosmeticSlot slot in System.Enum.GetValues(typeof(CosmeticSlot)))
                    {
                        if (rng.NextDouble() > 0.45) continue; // not every AI turtle dresses up fully
                        var options = System.Array.FindAll(catalog.items, i => i != null && i.slot == slot);
                        if (options.Length > 0) want[slot] = options[rng.Next(options.Length)];
                    }
                    break;
            }

            foreach (CosmeticSlot slot in System.Enum.GetValues(typeof(CosmeticSlot)))
            {
                want.TryGetValue(slot, out var item);
                _worn.TryGetValue(slot, out var current);
                string id = item != null ? item.id : "";
                if (current.go != null && current.id == id) continue;
                if (current.go != null) Kill(current.go);
                _worn.Remove(slot);
                if (item == null || item.prefab == null) continue;
                _worn[slot] = (id, Attach(item));
            }
        }

        /// <summary>Removes cosmetics left on the model from the editor (saved in a scene or prefab), before wearing.</summary>
        void ClearStray()
        {
            foreach (var anchor in new[] { _avatar.head, _avatar.body })
            {
                if (anchor == null) continue;
                for (int i = anchor.childCount - 1; i >= 0; i--)
                    if (anchor.GetChild(i).name.StartsWith("Cosmetic_")) Kill(anchor.GetChild(i).gameObject);
            }
        }

        /// <summary>Destroy that also works in the editor (screenshots, building the lobby's display turtles).</summary>
        static void Kill(Object o)
        {
            if (Application.isPlaying) Destroy(o);
            else DestroyImmediate(o);
        }

        GameObject Attach(CosmeticItem item)
        {
            bool onHead = item.slot == CosmeticSlot.Head || item.slot == CosmeticSlot.Face;
            Transform anchor = onHead ? _avatar.head : _avatar.body;
            if (anchor == null) anchor = transform;
            var go = Instantiate(item.prefab, anchor, false);
            go.name = "Cosmetic_" + item.id;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = Vector3.one;
            foreach (var t in go.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = gameObject.layer;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) Kill(c);
            if (_avatar.isLocal && onHead)
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                    r.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            return go;
        }
    }
}
