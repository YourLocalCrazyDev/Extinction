using Extinction.Core;
using Extinction.Player;
using Extinction.World;
using TMPro;
using UnityEngine;

namespace Extinction.Lobby
{
    /// <summary>
    /// The lobby computer on the desk: a screen and a keypad you poke.
    /// <list type="bullet">
    /// <item>NAME steps through grim names; COLOUR changes your shell (the mannequin shows it); BLOOD turns blood
    /// on/off; MUTE mutes your mic.</item>
    /// <item>Rooms: type a 4-digit code on the number keys, JOIN to join it, HOST to make a new room with a
    /// random code, LEAVE to go back offline. Without a headset it says BOT MODE (online is for VR).</item>
    /// </list>
    /// The screen: big pale phosphor text on near-black, at least 7:1 contrast, readable from the floor.
    /// </summary>
    public class Terminal : MonoBehaviour
    {
        /// <summary>The online side plugs in here (multiplayer milestone): status line, and the room actions.</summary>
        public static System.Func<string> OnlineStatus = () => PlayerRig.Local != null && !PlayerRig.Local.IsVr
            ? $"BOT MODE  -  next: {(Settings.NextRoundBird == null ? "RANDOM" : Settings.NextRoundBird.Value ? "BIRD" : "TURTLE")} (B/T/R)"
            : "OFFLINE";
        public static System.Action<string> Join, Host;
        public static System.Action Leave;

        TextMeshPro _screen;
        string _code = "";
        string _flash;
        float _flashUntil;

        public static Terminal Build(Transform screenSpot)
        {
            var t = screenSpot.gameObject.AddComponent<Terminal>();
            t.Make();
            return t;
        }

        void Make()
        {
            // The screen: near-black glass with phosphor text, set into the monitor's face.
            var glass = new MeshBuilder { Grit = 0f }.Paint(new Color(0.03f, 0.04f, 0.03f)).Box(new Vector3(0.5f, 0.36f, 0.01f))
                .Spawn("Glass", transform, Look.Glow(new Color(0.02f, 0.05f, 0.03f)), false, false);
            glass.transform.localPosition = new Vector3(0f, 0f, -0.006f);
            var textGo = new GameObject("ScreenText");
            textGo.transform.SetParent(transform, false);
            textGo.transform.localPosition = new Vector3(0f, 0f, -0.013f);
            _screen = textGo.AddComponent<TextMeshPro>();
            _screen.fontSize = 0.33f;
            _screen.alignment = TextAlignmentOptions.TopLeft;
            _screen.color = new Color(0.78f, 0.9f, 0.66f);
            _screen.outlineWidth = 0.15f;
            _screen.outlineColor = Look.Pitch;
            _screen.rectTransform.sizeDelta = new Vector2(0.46f, 0.32f);
            var light = textGo.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = new Color(0.5f, 0.9f, 0.6f);
            light.range = 2.2f;
            light.intensity = 0.5f;

            // The keypad: in front of the monitor, tilted up towards you.
            var pad = new GameObject("Keypad").transform;
            pad.SetParent(transform, false);
            pad.localPosition = new Vector3(0f, -0.24f, -0.12f); // lying on the desk in front of the monitor
            pad.localRotation = Quaternion.Euler(55f, 0f, 0f);
            var key = new Vector2(0.075f, 0.065f);
            for (int i = 0; i < 10; i++)
            {
                int digit = (i + 1) % 10;
                int col = i % 5, row = i / 5;
                PokeKey.Make(pad, digit.ToString(), new Vector3(-0.17f + col * 0.085f, 0.04f - row * 0.075f, 0f), key, Look.Ash, () => Type(digit));
            }
            var wide = new Vector2(0.13f, 0.06f);
            PokeKey.Make(pad, "JOIN", new Vector3(0.31f, 0.06f, 0f), wide, Look.Moss, () => { if (_code.Length == 4) Join?.Invoke(_code); else Flash("type a 4-digit code"); });
            PokeKey.Make(pad, "HOST", new Vector3(0.31f, -0.01f, 0f), wide, Look.Moss, () => Host?.Invoke(Random.Range(1000, 10000).ToString()));
            PokeKey.Make(pad, "LEAVE", new Vector3(0.31f, -0.08f, 0f), wide, Look.DriedBlood, () => Leave?.Invoke());
            PokeKey.Make(pad, "CLR", new Vector3(-0.31f, 0.06f, 0f), wide, Look.Soot, () => _code = "");
            PokeKey.Make(pad, "NAME", new Vector3(-0.31f, -0.01f, 0f), wide, Look.Soot, Settings.NextName);
            PokeKey.Make(pad, "COLOUR", new Vector3(-0.31f, -0.08f, 0f), wide, Look.Soot, () =>
            {
                Settings.ShellColor = (Settings.ShellColor + 1) % Characters.TurtleModel.ShellColors.Length;
                if (PlayerRig.Local != null && !PlayerRig.Local.IsBird) PlayerRig.Local.SetCreature(false, Settings.ShellColor);
            });
            PokeKey.Make(pad, "BLOOD", new Vector3(-0.1f, -0.16f, 0f), wide, Look.DriedBlood, () => Settings.Blood = !Settings.Blood);
            PokeKey.Make(pad, "MUTE", new Vector3(0.1f, -0.16f, 0f), wide, Look.Soot, () => Settings.Muted = !Settings.Muted);
            Redraw();
        }

        void Type(int digit)
        {
            if (_code.Length >= 4) _code = "";
            _code += digit;
        }

        void Flash(string text)
        {
            _flash = text;
            _flashUntil = Time.time + 2f;
        }

        void Update()
        {
            if (Time.frameCount % 6 == 0) Redraw(); // the screen doesn't need redrawing every frame
        }

        void Redraw()
        {
            string cursor = Time.time % 1f < 0.5f ? "_" : " ";
            _screen.text =
                $"<b>NEST TERMINAL</b>\n" +
                $"NAME   {Settings.PlayerName}\n" +
                $"SHELL  #{Settings.ShellColor + 1}     BLOOD {(Settings.Blood ? "ON" : "OFF")}\n" +
                $"MIC    {(Settings.Muted ? "MUTED" : "ON")}\n" +
                $"CODE   {_code.PadRight(4, '-')}{cursor}\n" +
                $"<color=#E8B04A>{(Time.time < _flashUntil ? _flash : OnlineStatus())}</color>";
        }
    }
}
