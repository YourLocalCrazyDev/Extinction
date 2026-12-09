using Extinction.Characters;
using Extinction.Online;
using Extinction.UI;
using TMPro;
using UnityEngine;

namespace Extinction.Lobby
{
    /// <summary>
    /// The lobby computer. The keyboard types into it: a room code (up to 8 characters), your name,
    /// and your shell colour. JOIN / CREATE put you in that private room online (CREATE makes up a code
    /// if you didn't type one), LEAVE goes back offline, MUTE turns your microphone off and on.
    /// BLOOD switches blood on and off (remembered). BIRD flips through the birds you can play: an owned
    /// one is picked straight away; a locked one shows its price, and ENTER buys it with seaweed.
    /// The bottom line shows the online status
    /// ("online not set up" when there's no app key).
    /// </summary>
    public class ComputerTerminal : MonoBehaviour
    {
        enum Field { Room, Name, Bird }

        public TextMeshPro screen;
        public AudioSource clickSource;
        [Tooltip("The local player's turtle (found automatically if empty). COLOUR cycles its shell.")]
        public TurtleAvatar localTurtle;
        public int maxCodeLength = 8;
        public int maxNameLength = 10;

        public string RoomCode { get; private set; } = "";
        public string PlayerName { get; private set; } = "";
        /// <summary>The room the player asked to join or create (null when none). Networking will read this.</summary>
        public string RequestedRoom { get; private set; }
        public bool RequestedCreate { get; private set; }

        Field _field = Field.Room;
        string _status = "poke the keys!";
        bool _cursorOn = true;
        float _cursorTimer;
        AudioClip _blip;
        /// <summary>The bird shown on the BIRD line: your pick, or a locked one you're looking at (ENTER buys it).</summary>
        Game.BirdKind _browseBird;

        const string NameKey = "Extinction.PlayerName";
        const string ColourKey = "Extinction.ShellColour";

        void Awake()
        {
            PlayerName = PlayerPrefs.GetString(NameKey, "TURTLE" + Random.Range(10, 99));
            _browseBird = Game.BirdKinds.Selected;
            _blip = MakeBlip();
            DressScreen();
        }

        /// <summary>
        /// The pixel-terminal look: Shell Pixel in glowing sea-green, a dark sea frame, faint scanlines
        /// over the glass, and a little turtle in the corner. All made at runtime, no scene rebuild needed.
        /// </summary>
        void DressScreen()
        {
            if (screen == null) return;
            UiTheme.Style(screen, TextKind.Screen);
            screen.fontStyle = FontStyles.Normal;
            screen.lineSpacing = 4f;
            screen.sortingOrder = 2;
            var glass = screen.transform.parent;
            var size = screen.rectTransform.sizeDelta + new Vector2(0.03f, 0.03f);
            var z = screen.transform.localPosition.z;
            UiTheme.Panel(glass, "ScreenFrame", new Vector3(0f, 0f, z + 0.004f), size, PanelStyle.Dark, 0.022f, 1);
            var lines = new GameObject("Scanlines").AddComponent<SpriteRenderer>();
            lines.transform.SetParent(glass, false);
            lines.transform.localPosition = new Vector3(0f, 0f, z - 0.002f);
            lines.sprite = ScanlineSprite();
            lines.drawMode = SpriteDrawMode.Tiled;
            lines.size = size - new Vector2(0.03f, 0.03f);
            lines.sortingOrder = 3;
            var corner = UiTheme.IconObject(glass, UiTheme.Icon.Turtle, new Vector3(size.x * 0.5f - 0.08f, size.y * 0.5f - 0.07f, z - 0.001f), 0.09f, 2);
            corner.color = new Color(1f, 1f, 1f, 0.9f);
        }

        static Sprite _scanlines;

        static Sprite ScanlineSprite()
        {
            if (_scanlines != null) return _scanlines;
            var tex = new Texture2D(1, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat };
            tex.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.22f));
            tex.SetPixel(0, 1, new Color(0f, 0f, 0f, 0f));
            tex.SetPixel(0, 2, new Color(0f, 0f, 0f, 0f));
            tex.SetPixel(0, 3, new Color(0f, 0f, 0f, 0f));
            tex.Apply();
            _scanlines = Sprite.Create(tex, new Rect(0, 0, 1, 4), new Vector2(0.5f, 0.5f), 4f / 0.012f, 0, SpriteMeshType.FullRect);
            return _scanlines;
        }

        void Start()
        {
            if (localTurtle == null)
                foreach (var t in FindObjectsByType<TurtleAvatar>(FindObjectsSortMode.None))
                    if (t.isLocal) { localTurtle = t; break; }
            if (localTurtle != null && PlayerPrefs.HasKey(ColourKey))
                localTurtle.SetShellVariant(PlayerPrefs.GetInt(ColourKey));
            Refresh();
        }

        string _lastOnline;

        void Update()
        {
            string online = OnlinePlay.StatusLine;
            if (online != _lastOnline) { _lastOnline = online; Refresh(); }
            _cursorTimer += Time.deltaTime;
            if (_cursorTimer > 0.45f)
            {
                _cursorTimer = 0f;
                _cursorOn = !_cursorOn;
                Refresh();
            }
        }

        public void Press(PokeKey key)
        {
            float pitch = 1f;
            switch (key.kind)
            {
                case KeyKind.Character:
                    Type(key.character);
                    break;
                case KeyKind.Delete:
                    if (_field == Field.Room && RoomCode.Length > 0) RoomCode = RoomCode.Substring(0, RoomCode.Length - 1);
                    if (_field == Field.Name && PlayerName.Length > 0) PlayerName = PlayerName.Substring(0, PlayerName.Length - 1);
                    pitch = 0.8f;
                    break;
                case KeyKind.Enter:
                    if (_field == Field.Name) FinishName();
                    else if (_field == Field.Bird) BuyBird();
                    else Join(false);
                    pitch = 1.25f;
                    break;
                case KeyKind.Join:
                    if (_field == Field.Name) FinishName();
                    Join(false);
                    pitch = 1.25f;
                    break;
                case KeyKind.Create:
                    if (_field == Field.Name) FinishName();
                    Join(true);
                    pitch = 1.25f;
                    break;
                case KeyKind.Leave:
                    _status = OnlinePlay.InRoom ? "left the room" : "you're not in a room";
                    RequestedRoom = null;
                    OnlinePlay.Leave();
                    pitch = 0.7f;
                    break;
                case KeyKind.Mute:
                    OnlinePlay.Muted = !OnlinePlay.Muted;
                    _status = OnlinePlay.Muted ? "mic muted" : "mic on";
                    break;
                case KeyKind.Blood:
                    Game.Gore.Enabled = !Game.Gore.Enabled;
                    _status = Game.Gore.Enabled ? "blood on" : "blood off: dust puffs instead";
                    break;
                case KeyKind.Bird:
                    if (_field == Field.Name) FinishName();
                    NextBird();
                    break;
                case KeyKind.Name:
                    if (_field == Field.Name) FinishName();
                    else { _field = Field.Name; _status = "type your name, ENTER to save"; }
                    break;
                case KeyKind.Colour:
                    if (localTurtle != null)
                    {
                        localTurtle.SetShellVariant(localTurtle.shellVariant + 1);
                        PlayerPrefs.SetInt(ColourKey, localTurtle.shellVariant);
                        _status = "shell: " + localTurtle.ShellName.ToLowerInvariant();
                    }
                    break;
            }

            if (clickSource != null && _blip != null)
            {
                clickSource.pitch = pitch * Random.Range(0.94f, 1.06f);
                clickSource.PlayOneShot(_blip);
            }
            _cursorOn = true;
            _cursorTimer = 0f;
            Refresh();
        }

        void Type(char c)
        {
            if (_field == Field.Bird) _field = Field.Room; // typing leaves the bird you were looking at
            if (_field == Field.Room)
            {
                if (RoomCode.Length < maxCodeLength) RoomCode += c;
                else _status = "codes are " + maxCodeLength + " characters max";
            }
            else if (PlayerName.Length < maxNameLength)
            {
                PlayerName += c;
            }
        }

        void FinishName()
        {
            if (PlayerName.Length == 0) PlayerName = "TURTLE";
            PlayerPrefs.SetString(NameKey, PlayerName);
            _field = Field.Room;
            _status = "hi " + PlayerName + "!";
        }

        /// <summary>BIRD: show the next bird. Owned ones become your bird at once; locked ones wait for ENTER.</summary>
        void NextBird()
        {
            var all = Game.BirdKinds.All;
            int i = System.Array.FindIndex(all, b => b.kind == _browseBird);
            var next = all[(i + 1) % all.Length];
            _browseBird = next.kind;
            if (Game.BirdKinds.Owns(next.kind))
            {
                Game.BirdKinds.Selected = next.kind;
                _field = Field.Room;
                _status = next.name.ToLowerInvariant() + ": " + next.ability.ToLowerInvariant() + ", " + next.blurb;
            }
            else
            {
                _field = Field.Bird;
                _status = $"{next.name.ToLowerInvariant()}: {next.blurb}. ENTER buys for {next.price} seaweed";
            }
        }

        /// <summary>ENTER on a locked bird: buy it with seaweed and fly it.</summary>
        void BuyBird()
        {
            var info = Game.BirdKinds.Get(_browseBird);
            if (Game.BirdKinds.Buy(_browseBird))
            {
                Game.BirdKinds.Selected = _browseBird;
                _field = Field.Room;
                _status = "bought the " + info.name.ToLowerInvariant() + "!";
                Game.Sfx.Play(Game.Sfx.Jingle, null, 0.6f);
            }
            else
                _status = $"need {info.price} seaweed (you have {Economy.Seaweed.Balance}). play rounds!";
        }

        void Join(bool create)
        {
            if (create && RoomCode.Length == 0)
            {
                const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
                for (int i = 0; i < 4; i++) RoomCode += chars[Random.Range(0, chars.Length)];
            }
            if (RoomCode.Length == 0)
            {
                _status = "type a room code first";
                return;
            }
            RequestedRoom = RoomCode;
            RequestedCreate = create;
            if (!OnlinePlay.Available)
            {
                _status = OnlinePlay.StatusLine;
                return;
            }
            OnlinePlay.JoinPrivate(RoomCode, PlayerName);
            _status = (create ? "creating " : "joining ") + RoomCode + "...";
            Debug.Log($"[Extinction] {(create ? "Create" : "Join")} room requested: {RoomCode} as {PlayerName}");
        }


        /// <summary>Fills the screen with its idle text (used by the editor so the screen isn't blank before Play).</summary>
        public void ShowPreview()
        {
            if (string.IsNullOrEmpty(PlayerName)) PlayerName = "TURTLE";
            Refresh();
        }
        void Refresh()
        {
            if (screen == null)
                return;
            string cursor = _cursorOn ? "_" : " ";
            string room = RoomCode + (_field == Field.Room ? cursor : "");
            string name = PlayerName + (_field == Field.Name ? cursor : "");
            string shell = localTurtle != null ? localTurtle.ShellName.ToUpperInvariant() : "-";
            string roomMark = _field == Field.Room ? ">" : " ";
            string nameMark = _field == Field.Name ? ">" : " ";
            string sun = UiTheme.Html(UiTheme.Ember), cream = UiTheme.Html(UiTheme.Bone), green = UiTheme.Html(UiTheme.Moss);
            string sand = UiTheme.Html(UiTheme.BoneDim), coral = UiTheme.Html(UiTheme.Blood);
            // PC (no headset) is BOT MODE: offline against a full match of bots.
            string botMode = Player.DesktopRig.PcModeActive ? "  <color=" + coral + ">BOT MODE</color>" : "";
            screen.text =
                $"<size=125%><color={sun}>EXTINCTION</color></size>{botMode}\n" +
                $"<mspace=0.7em>{roomMark}ROOM  <color={cream}>{room}</color>\n" +
                $"{nameMark}NAME  <color={cream}>{name}</color>\n" +
                $" SHELL <color={cream}>{shell}</color>\n" +
                $" BLOOD <color={(Game.Gore.Enabled ? coral : cream)}>{(Game.Gore.Enabled ? "ON" : "OFF")}</color>\n" +
                $"{(_field == Field.Bird ? ">" : " ")}BIRD  {BirdLine(cream, coral)}</mspace>\n" +
                $"<size=70%><color={green}>{_status}</color></size>\n" +
                $"<size=55%><color={sand}>{OnlinePlay.StatusLine}</color>{(OnlinePlay.Muted ? $"  <color={coral}>MUTED</color>" : "")}</size>";
        }

        /// <summary>"VULTURE" for your bird, or "OWL 180" (price, in coral) for a locked one you're looking at.</summary>
        string BirdLine(string cream, string coral)
        {
            var info = Game.BirdKinds.Get(_field == Field.Bird ? _browseBird : Game.BirdKinds.Selected);
            return Game.BirdKinds.Owns(info.kind)
                ? $"<color={cream}>{info.name}</color>"
                : $"<color={coral}>{info.name} {info.price}</color>";
        }

        static AudioClip MakeBlip()
        {
            const int rate = 44100;
            int n = rate / 20;
            var data = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)rate;
                float env = Mathf.Exp(-t * 90f);
                float tone = Mathf.Sin(2f * Mathf.PI * 1250f * t) + 0.35f * Mathf.Sign(Mathf.Sin(2f * Mathf.PI * 625f * t));
                data[i] = tone * env * 0.35f;
            }
            var clip = AudioClip.Create("KeyBlip", n, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
