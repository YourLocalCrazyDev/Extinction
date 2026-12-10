using System.Collections.Generic;
using System.Linq;
using Extinction.Characters;
using Extinction.World;
using UnityEngine;

namespace Extinction.Lobby
{
    /// <summary>
    /// Things turtles can wear, bought in the shop with seaweed: hats (as in Bred's cosmetics sketch: a top hat,
    /// a cap, a bucket hat, plus a bone crown and a skull helm), something round the neck and something on the
    /// shell. Each is built in code and fixed to the turtle's head, neck or shell. One item per slot.
    /// What you own and wear is saved on this device; online, others see your outfit.
    /// </summary>
    public static class Cosmetics
    {
        public enum Slot { Head, Neck, Back }

        public class Item
        {
            public string id, name, about;
            public Slot slot;
            public int price;
            public System.Action<MeshBuilder> build; // built at the slot's anchor, facing +Z
        }

        public static readonly Item[] All =
        {
            new Item { id = "tophat", name = "TOP HAT", slot = Slot.Head, price = 60, about = "Tall, battered, a moth-eaten band. Very proper. Very dead.",
                build = mb => { mb.Paint(Look.Pitch).Lathe(new[] { new Vector2(0.2f, 0f), new Vector2(0.2f, 0.02f), new Vector2(0.12f, 0.02f), new Vector2(0.115f, 0.24f), new Vector2(0.001f, 0.25f) }, 14);
                                mb.Paint(Look.DriedBlood).At(new Vector3(0f, 0.045f, 0f)).Lathe(new[] { new Vector2(0.123f, 0f), new Vector2(0.123f, 0.04f) }, 14); } },
            new Item { id = "cap", name = "OLD CAP", slot = Slot.Head, price = 40, about = "A cap with a cracked peak, pulled low over the brow.",
                build = mb => { mb.Paint(Look.Moss * 0.8f).At(Vector3.zero, Quaternion.identity, new Vector3(1f, 0.6f, 1.05f)).Ball(0.15f, 10);
                                mb.At(new Vector3(0f, 0.01f, 0.15f), Quaternion.Euler(-8f, 0f, 0f), new Vector3(0.24f, 0.015f, 0.14f)).Box(Vector3.one); } },
            new Item { id = "bucket", name = "BUCKET HAT", slot = Slot.Head, price = 45, about = "Floppy, faded and full of holes. Keeps the rain off. Mostly.",
                build = mb => { mb.Paint(Look.Sand * 0.8f).Lathe(new[] { new Vector2(0.24f, -0.03f), new Vector2(0.16f, 0.02f), new Vector2(0.14f, 0.13f), new Vector2(0.001f, 0.14f) }, 14, 0.06f); } },
            new Item { id = "bonecrown", name = "BONE CROWN", slot = Slot.Head, price = 75, about = "Teeth and knuckle bones tied in a ring. Earned, not given.",
                build = mb => { mb.Paint(Look.Bone).Lathe(new[] { new Vector2(0.15f, 0f), new Vector2(0.15f, 0.04f) }, 14);
                                for (int i = 0; i < 9; i++) { float a = i / 9f * Mathf.PI * 2f; mb.At(new Vector3(Mathf.Cos(a) * 0.15f, 0.03f, Mathf.Sin(a) * 0.15f)).Spike(new Vector3(0f, 0.08f + (i % 2) * 0.04f, 0f), 0.018f, 4); } } },
            new Item { id = "skullhelm", name = "SKULL HELM", slot = Slot.Head, price = 70, about = "Something else's skull, worn as a helmet. It still has a few teeth.",
                build = mb => { mb.Paint(Look.Bone * 0.9f).At(new Vector3(0f, 0.02f, 0.02f), Quaternion.identity, new Vector3(1.05f, 0.7f, 1.1f)).Ball(0.19f, 10, 0.08f);
                                mb.Paint(Look.Pitch); foreach (float s in new[] { -1f, 1f }) mb.At(new Vector3(s * 0.07f, 0.06f, 0.18f)).Ball(0.035f, 6);
                                mb.Paint(Look.Bone); for (int i = 0; i < 5; i++) mb.At(new Vector3(-0.06f + i * 0.03f, -0.03f, 0.19f)).Spike(new Vector3(0f, -0.04f, 0f), 0.01f, 4); } },
            new Item { id = "rag", name = "NECK RAG", slot = Slot.Neck, price = 35, about = "A strip of filthy cloth knotted round the neck.",
                build = mb => { mb.Paint(Look.DriedBlood * 1.3f).Lathe(new[] { new Vector2(0.1f, -0.03f), new Vector2(0.105f, 0.03f) }, 12, 0.08f);
                                mb.At(new Vector3(0.02f, -0.04f, 0.09f), Quaternion.Euler(20f, 0f, 10f), new Vector3(0.05f, 0.12f, 0.02f)).Box(Vector3.one); } },
            new Item { id = "teeth", name = "TOOTH STRING", slot = Slot.Neck, price = 50, about = "Teeth on a cord. Not all of them are from fish.",
                build = mb => { mb.Paint(Look.Mud).Lathe(new[] { new Vector2(0.105f, -0.01f), new Vector2(0.105f, 0.005f) }, 12); mb.Paint(Look.Bone);
                                for (int i = 0; i < 7; i++) { float a = Mathf.PI * (0.15f + i * 0.1f); mb.At(new Vector3(Mathf.Cos(a) * 0.105f, -0.005f, Mathf.Sin(a) * 0.105f)).Spike(new Vector3(0f, -0.04f, 0f), 0.009f, 4); } } },
            new Item { id = "lantern", name = "SHELL LANTERN", slot = Slot.Back, price = 65, about = "A little lantern lashed to your shell. Lights the way. Also lights you up for the bird.",
                build = mb => { mb.Paint(Look.Soot).Box(new Vector3(0.1f, 0.14f, 0.1f)); mb.Paint(Look.Mud).At(new Vector3(0f, -0.08f, 0f)).Box(new Vector3(0.2f, 0.02f, 0.06f)); } },
            new Item { id = "spikes", name = "BONE SPIKES", slot = Slot.Back, price = 55, about = "Sharpened bones jammed into your shell plates. Grim.",
                build = mb => { mb.Paint(Look.Bone); for (int i = 0; i < 5; i++) mb.At(new Vector3((i - 2) * 0.06f, 0f, Mathf.Abs(i - 2) * -0.03f), Quaternion.Euler(-30f, 0f, (i - 2) * 12f), Vector3.one).Spike(new Vector3(0f, 0.12f, 0f), 0.018f, 4); } },
        };

        public static Item Find(string id) => All.FirstOrDefault(i => i.id == id);

        // ------------------------------------------------------------------ owned and worn (saved)

        public static bool Owns(string id) => Game.Seaweed.Infinite || PlayerPrefs.GetInt("ext.own." + id, 0) == 1;
        public static void Own(string id) { PlayerPrefs.SetInt("ext.own." + id, 1); PlayerPrefs.Save(); }

        public static string Worn(Slot s) => PlayerPrefs.GetString("ext.wear." + s, "");
        public static bool Wearing(string id) { var i = Find(id); return i != null && Worn(i.slot) == id; }

        /// <summary>Puts it on (taking off whatever was in that slot), or takes it off if it's already on.</summary>
        public static void Toggle(string id)
        {
            var i = Find(id);
            if (i == null) return;
            PlayerPrefs.SetString("ext.wear." + i.slot, Worn(i.slot) == id ? "" : id);
            PlayerPrefs.Save();
            Changed?.Invoke();
        }

        public static event System.Action Changed;

        /// <summary>Your outfit as one string (for the network): "tophat,rag,".</summary>
        public static string Outfit => string.Join(",", new[] { Worn(Slot.Head), Worn(Slot.Neck), Worn(Slot.Back) });

        // ------------------------------------------------------------------ wearing

        /// <summary>Dresses a turtle in an outfit (comma-separated item ids); replaces whatever it wore before.</summary>
        public static void Dress(CreatureAvatar a, string outfit, string preview = null)
        {
            if (a == null || a.isBird) return;
            foreach (var old in a.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Worn ")).ToArray()) Object.Destroy(old.gameObject);
            var ids = new List<string>((outfit ?? "").Split(','));
            if (preview != null)
            {
                var p = Find(preview);
                if (p != null) { ids.RemoveAll(x => Find(x) != null && Find(x).slot == p.slot); ids.Add(preview); }
            }
            foreach (var id in ids)
            {
                var item = Find(id);
                if (item == null) continue;
                Transform anchor = item.slot == Slot.Head ? a.head : item.slot == Slot.Neck ? a.neck : a.body;
                Vector3 at = item.slot == Slot.Head ? new Vector3(0f, 0.13f, -0.02f) : item.slot == Slot.Neck ? new Vector3(0f, 0.5f, 0f) : new Vector3(0f, 0.3f, -0.25f);
                var mb = new MeshBuilder().Seed(id.GetHashCode());
                item.build(mb);
                var go = mb.Spawn("Worn " + id, anchor, Look.Get(Look.Surface.Cloth), false);
                // Your own hat would sit right in front of your eyes: for you it only casts a shadow.
                if (a.IsLocal && item.slot != Slot.Back) go.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
                go.transform.localPosition = at;
                if (item.slot == Slot.Neck) go.transform.localScale = new Vector3(1f, 1f / Mathf.Max(anchor.lossyScale.y, 0.05f), 1f); // the neck is a stretched tube
                if (item.slot == Slot.Back) go.transform.localRotation = Quaternion.Euler(-40f, 0f, 0f);
                if (id == "lantern")
                {
                    var l = new GameObject("Glow").AddComponent<Light>();
                    l.transform.SetParent(go.transform, false);
                    l.type = LightType.Point; l.color = new Color(1f, 0.7f, 0.4f); l.range = 4f; l.intensity = 0.9f; l.shadows = LightShadows.None;
                }
            }
        }
    }
}
