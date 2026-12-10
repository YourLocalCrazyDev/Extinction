using Extinction.Characters;
using Extinction.Core;
using Extinction.Game;
using Extinction.World;
using TMPro;
using UnityEngine;

namespace Extinction.Lobby
{
    /// <summary>
    /// The Shell Shop, as Bred drew it: a dark board standing in the lobby.
    /// <list type="bullet">
    /// <item><b>Left: About.</b> Your turtle, live, slowly turning, wearing the item you've selected (and the rest
    /// of your outfit), with the item's name, price and a line about it.</item>
    /// <item><b>Right: a grid of item cards.</b> Each card: a little swatch for its slot, the name, and the price
    /// in seaweed, or OWNED / WEARING. Poke a card to select it.</item>
    /// <item><b>BUY</b> spends seaweed on the selected item (free and everything owned in BOT MODE);
    /// <b>WEAR</b> puts it on or takes it off.</item>
    /// </list>
    /// Dark, readable: charcoal board, bone text with black outlines, ember for prices, moss for owned.
    /// </summary>
    public class ShopBoard : MonoBehaviour
    {
        CreatureAvatar _preview;
        Transform _turntable;
        TextMeshPro _title, _about, _wallet;
        readonly PokeKey[] _cards = new PokeKey[Cosmetics.All.Length];
        int _selected;

        public static ShopBoard Build(Transform parent, Vector3 at, float yaw)
        {
            var root = new GameObject("Shell Shop").transform;
            root.SetParent(parent, false);
            root.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            var shop = root.gameObject.AddComponent<ShopBoard>();
            shop.Make();
            return shop;
        }

        void Make()
        {
            var t = transform;
            // The board: a wide charcoal slab on two posts, a dried-blood rule along the top.
            var mb = new MeshBuilder().Seed(5).Paint(Look.Soot);
            mb.At(new Vector3(0f, 1.25f, 0.03f)).Box(new Vector3(2.6f, 1.5f, 0.06f));
            mb.Paint(Look.DriedBlood).At(new Vector3(0f, 1.96f, 0f)).Box(new Vector3(2.5f, 0.04f, 0.02f));
            mb.Paint(Look.Mud).At(new Vector3(-1.2f, 0.6f, 0.08f)).Box(new Vector3(0.08f, 1.2f, 0.08f));
            mb.At(new Vector3(1.2f, 0.6f, 0.08f)).Box(new Vector3(0.08f, 1.2f, 0.08f));
            mb.Spawn("Board", t, Look.Get(Look.Surface.Bark), true);
            Text(t, "SHELL SHOP", new Vector3(0f, 1.85f, -0.01f), 0.9f, Look.Bone);

            // ---- left: About, with a live turtle on a little turntable in front of the board
            _turntable = new GameObject("Turntable").transform;
            _turntable.SetParent(t, false);
            _turntable.localPosition = new Vector3(-0.8f, 0.55f, -0.35f);
            new MeshBuilder().Paint(Look.Mud).Lathe(new[] { new Vector2(0.35f, -0.55f), new Vector2(0.32f, 0f), new Vector2(0.001f, 0f) }, 14)
                .Spawn("Plinth", _turntable, Look.Get(Look.Surface.Bark), true);
            _title = Text(t, "", new Vector3(-0.8f, 1.62f, -0.01f), 0.6f, Look.Bone);
            _about = Text(t, "", new Vector3(-0.8f, 0.78f, -0.01f), 0.34f, Look.Bone);
            _about.textWrappingMode = TextWrappingModes.Normal;
            _about.rectTransform.sizeDelta = new Vector2(1f, 0.3f);
            _wallet = Text(t, "", new Vector3(0.55f, 0.6f, -0.01f), 0.4f, Look.Ember);

            // ---- right: the card grid (3 x 3)
            for (int i = 0; i < Cosmetics.All.Length; i++)
            {
                int k = i;
                var item = Cosmetics.All[i];
                int col = i % 3, row = i / 3;
                var card = PokeKey.Make(t, "", new Vector3(0.15f + col * 0.43f, 1.52f - row * 0.3f, -0.03f), new Vector2(0.4f, 0.27f), Look.Soot, () => Select(k));
                card.label.fontSize = 0.3f;
                card.label.alignment = TextAlignmentOptions.Bottom;
                // A swatch showing the slot, top-left on the card.
                var sw = new MeshBuilder().Paint(item.slot == Cosmetics.Slot.Head ? Look.Ember : item.slot == Cosmetics.Slot.Neck ? Look.Blood * 2f : Look.Moss)
                    .Box(new Vector3(0.05f, 0.05f, 0.01f)).Spawn("Swatch", card.transform, Look.Glow(Color.white * 0.4f), false, false);
                sw.transform.localPosition = new Vector3(-0.15f, 0.09f, -0.025f);
                _cards[i] = card;
            }
            PokeKey.Make(t, "BUY", new Vector3(0.15f, 0.62f, -0.03f), new Vector2(0.3f, 0.14f), Look.DriedBlood, Buy);
            PokeKey.Make(t, "WEAR", new Vector3(-0.2f, 0.62f, -0.03f), new Vector2(0.3f, 0.14f), Look.Moss, () => { if (Cosmetics.Owns(Cosmetics.All[_selected].id)) Cosmetics.Toggle(Cosmetics.All[_selected].id); Refresh(); });
            Cosmetics.Changed += Refresh;
            Select(0);
        }

        void OnDestroy() => Cosmetics.Changed -= Refresh;

        static TextMeshPro Text(Transform parent, string s, Vector3 at, float size, Color c)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = at;
            var t = go.AddComponent<TextMeshPro>();
            t.text = s; t.fontSize = size; t.fontStyle = FontStyles.Bold; t.color = c;
            t.alignment = TextAlignmentOptions.Center; t.textWrappingMode = TextWrappingModes.NoWrap;
            t.outlineWidth = 0.28f; t.outlineColor = Look.Pitch;
            t.rectTransform.sizeDelta = new Vector2(1.2f, 0.25f);
            return t;
        }

        void Select(int i)
        {
            _selected = i;
            if (_preview != null) Destroy(_preview.gameObject);
            _preview = TurtleModel.Build(_turntable, Settings.ShellColor, 77);
            _preview.transform.localScale = Vector3.one * 0.75f;
            TurtleModel.RestPose(_preview);
            Cosmetics.Dress(_preview, Cosmetics.Outfit, Cosmetics.All[i].id);
            Refresh();
        }

        void Buy()
        {
            var item = Cosmetics.All[_selected];
            if (Cosmetics.Owns(item.id)) { _wallet.text = "ALREADY YOURS"; return; }
            if (!Seaweed.Spend(item.price)) { _wallet.text = $"NEED {item.price} SEAWEED"; Audio.Sfx.Play(Audio.Sfx.Beep, transform.position, 0.6f, 0.6f); return; }
            Cosmetics.Own(item.id);
            Cosmetics.Toggle(item.id); // and put it straight on
            Audio.Sfx.Play(Audio.Sfx.Pop, transform.position, 1f, 1.2f);
            Refresh();
        }

        void Refresh()
        {
            var item = Cosmetics.All[_selected];
            _title.text = item.name;
            _about.text = $"{item.about}\n<color=#F2C45A>{(Cosmetics.Owns(item.id) ? (Cosmetics.Wearing(item.id) ? "WEARING" : "OWNED") : item.price + " SEAWEED")}</color>";
            _wallet.text = Seaweed.Label;
            for (int i = 0; i < _cards.Length; i++)
            {
                var it = Cosmetics.All[i];
                string state = Cosmetics.Wearing(it.id) ? "<color=#B5D98F>WEARING</color>" : Cosmetics.Owns(it.id) ? "<color=#B5D98F>OWNED</color>" : $"<color=#F2C45A>{it.price} SW</color>";
                _cards[i].label.text = (i == _selected ? "> " : "") + it.name + "\n" + state;
            }
        }

        void Update()
        {
            if (_turntable != null) _turntable.Rotate(0f, 20f * Time.deltaTime, 0f);
            if (_preview != null) TurtleModel.RestPose(_preview);
        }
    }
}
