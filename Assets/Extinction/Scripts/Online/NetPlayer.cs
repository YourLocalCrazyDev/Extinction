#if NORMCORE
using System.Collections.Generic;
using Extinction.Characters;
using Extinction.Cosmetics;
using Extinction.Game;
using Normal.Realtime;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Extinction.Online
{
    /// <summary>One person in the room, as everyone sees them (synced by Normcore).</summary>
    [RealtimeModel]
    public partial class NetPlayerModel
    {
        [RealtimeProperty(1, true, true)] string _playerName;
        [RealtimeProperty(2, true, true)] int _shell;
        [RealtimeProperty(3, true, true)] string _cosmetics;
        [RealtimeProperty(4, true, true)] int _role;          // 0 turtle, 1 bird
        [RealtimeProperty(5, true, true)] bool _caught;
        [RealtimeProperty(6, true, true)] int _vote;          // map index, -1 none
        [RealtimeProperty(7, true, true)] int _voteRound;     // which vote the vote is for
        [RealtimeProperty(8, true, true)] bool _muted;
        [RealtimeProperty(9, true, true)] int _catchTarget;   // client id the bird caught last
        [RealtimeProperty(10, true, true)] int _catchSeq;     // bumps on every catch
        [RealtimeProperty(11, true, true)] int _carryEgg;     // egg index carried, -1 none
        [RealtimeProperty(12, true, true)] int _requestMode;  // mode hole this player dropped into
        [RealtimeProperty(13, true, true)] int _requestSeq;   // bumps on every request
        [RealtimeProperty(14, true, true)] int _endedRound;   // the last round this player finished
        [RealtimeProperty(15, true, true)] int _abilitySeq;   // bumps every time they tuck (turtle) or dive (bird)
        [RealtimeProperty(16, true, true)] int _grabTarget;   // client id I'm holding, -1 nobody
        [RealtimeProperty(17, true, true)] int _grabHand;     // 0 left, 1 right
        [RealtimeProperty(18, true, true)] int _throwTarget;  // client id I last let go of
        [RealtimeProperty(19, true, true)] int _throwSeq;     // bumps on every let-go
        [RealtimeProperty(20, true, true)] Vector3 _throwVel; // the let-go velocity (capped by PlayerGrab)
        // (21 is unused: it was an escape counter; grabbed players can't struggle free)
        [RealtimeProperty(22, true, true)] int _ripTarget;    // client id whose flipper I last ripped
        [RealtimeProperty(23, true, true)] int _ripSide;      // 0 left, 1 right
        [RealtimeProperty(24, true, true)] int _ripSeq;       // bumps on every rip
        [RealtimeProperty(25, true, true)] int _armsLost;     // my own ripped flippers (bits), so late joiners see them
        [RealtimeProperty(26, true, true)] int _birdKind;     // which bird I fly as (BirdKind)
        [RealtimeProperty(27, true, true)] int _chompSeq;     // bumps every time I eat a severed part
    }

    /// <summary>
    /// A player in the room. The prefab (Resources/ExtNetPlayer, built by Extinction/Build Network Prefabs)
    /// has Head / LeftHand / RightHand children with RealtimeTransforms and a RealtimeAvatarVoice on the head.
    /// Your own copy follows your rig (head + flippers) and writes your name, shell, outfit, role and state;
    /// everyone else's copy shows a turtle (or the bird) driven by those transforms, with a name tag and a
    /// speaking dot. It survives scene loads (lobby, maps), and rebuilds its look in each new scene.
    /// </summary>
    public class NetPlayer : RealtimeComponent<NetPlayerModel>
    {
        public static readonly List<NetPlayer> All = new List<NetPlayer>();

        public Transform head;
        public Transform leftHand;
        public Transform rightHand;
        public RealtimeAvatarVoice voice;

        public int ClientId => realtimeView != null ? realtimeView.ownerIDSelf : -1;
        public bool IsMine => realtimeView != null && realtimeView.isOwnedLocallySelf;
        public string PlayerName => model != null && !string.IsNullOrEmpty(model.playerName) ? model.playerName : "TURTLE";
        public Role Role => model != null && model.role == 1 ? Role.Bird : Role.Turtle;
        public bool Caught => model != null && model.caught;
        public int Vote => model != null ? model.vote : -1;
        public int VoteRound => model != null ? model.voteRound : -1;
        public int RequestMode => model != null ? model.requestMode : -1;
        public int RequestSeq => model != null ? model.requestSeq : 0;
        public int CatchTarget => model != null ? model.catchTarget : -1;
        public int CatchSeq => model != null ? model.catchSeq : 0;
        public int EndedRound => model != null ? model.endedRound : -1;
        public int GrabTarget => model != null ? model.grabTarget : -1;
        public int GrabHand => model != null ? model.grabHand : 0;
        public int ThrowTarget => model != null ? model.throwTarget : -1;
        public int ThrowSeq => model != null ? model.throwSeq : 0;
        public Vector3 ThrowVelocity => model != null ? model.throwVel : Vector3.zero;
        public int BirdKindIndex => model != null ? model.birdKind : 0;

        /// <summary>Remote players only: the participant the mode manager plays with.</summary>
        public Participant Participant { get; private set; }

        TurtleAvatar _turtle, _bird, _shown;
        Transform _feet;
        CatchTarget _catchZone;
        TextMeshPro _tag;
        Transform _dot, _tagRoot;
        SpriteRenderer _tagPanel, _mic;
        string _tagText;
        string _builtOutfit;
        int _builtShell = -1;
        int _lastCarry = -1;
        int _syncedArms;
        float _nextSlowCheck;
        bool _ownedTransforms;

        // ------------------------------------------------------------------ life

        void Awake()
        {
            DontDestroyOnLoad(gameObject);
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            All.Remove(this);
            if (Participant != null) Destroy(Participant);
        }

        protected override void OnRealtimeModelReplaced(NetPlayerModel previous, NetPlayerModel current)
        {
            if (previous != null)
            {
                previous.caughtDidChange -= CaughtChanged;
                previous.catchSeqDidChange -= CatchSeqChanged;
                previous.carryEggDidChange -= CarryChanged;
                previous.abilitySeqDidChange -= AbilityChanged;
                previous.ripSeqDidChange -= RipChanged;
                previous.chompSeqDidChange -= ChompChanged;
            }
            if (current == null) return;
            if (current.isFreshModel)
            {
                current.grabTarget = -1;
                current.throwTarget = -1;
                current.ripTarget = -1;
                current.vote = -1;
                current.voteRound = -1;
                current.catchTarget = -1;
                current.carryEgg = -1;
                current.requestMode = -1;
                current.endedRound = -1;
            }
            current.caughtDidChange += CaughtChanged;
            current.catchSeqDidChange += CatchSeqChanged;
            current.carryEggDidChange += CarryChanged;
            current.abilitySeqDidChange += AbilityChanged;
            current.ripSeqDidChange += RipChanged;
            current.chompSeqDidChange += ChompChanged;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            _localAvatar = null;
            if (!IsMine) RebuildLook();
        }

        // ------------------------------------------------------------------ my own copy

        TurtleAvatar _localAvatar;

        /// <summary>The local player's visible avatar in this scene (the turtle, or the bird in a match).</summary>
        static TurtleAvatar FindLocalAvatar()
        {
            foreach (var a in FindObjectsByType<TurtleAvatar>(FindObjectsSortMode.None))
                if (a.isLocal && a.isActiveAndEnabled) return a;
            return null;
        }

        void LateUpdate()
        {
            if (model == null) return;
            if (IsMine) UpdateMine();
            else UpdateRemote();
        }

        void UpdateMine()
        {
            if (!_ownedTransforms)
            {
                // The head/hand transforms are written by us; ask for them once.
                foreach (var t in new[] { head, leftHand, rightHand })
                {
                    var rt = t != null ? t.GetComponent<RealtimeTransform>() : null;
                    if (rt != null) rt.RequestOwnership();
                }
                _ownedTransforms = true;
            }

            if (_localAvatar == null || !_localAvatar.isActiveAndEnabled) _localAvatar = FindLocalAvatar();
            var a = _localAvatar;
            if (a != null)
            {
                Copy(a.headTarget != null ? a.headTarget : a.head, head);
                Copy(a.leftFlipper, leftHand);
                Copy(a.rightFlipper, rightHand);
            }

            if (Time.unscaledTime < _nextSlowCheck) return;
            _nextSlowCheck = Time.unscaledTime + 0.25f;

            // Name / shell / outfit (cheap checks four times a second; models only send what changed).
            string name = PlayerPrefs.GetString("Extinction.PlayerName", "TURTLE");
            if (model.playerName != name) model.playerName = name;
            int shell = PlayerPrefs.GetInt("Extinction.ShellColour", 0); // the lobby computer's COLOUR key saves it
            if (model.shell != shell) model.shell = shell;
            string outfit = LocalOutfit();
            if (model.cosmetics != outfit) model.cosmetics = outfit;
            if (voice != null && voice.mute != model.muted) voice.mute = model.muted;

            // Match state the others need: role, caught, the egg you carry.
            var manager = GameModeManager.Instance;
            var me = manager != null ? manager.LocalPlayer : null;
            if (me != null)
            {
                int role = me.role == Role.Bird ? 1 : 0;
                if (model.role != role) model.role = role;
                int carry = me.Carrying != null ? me.Carrying.Index : -1;
                if (model.carryEgg != carry) model.carryEgg = carry;
                if (model.armsLost != me.ArmsLost) model.armsLost = me.ArmsLost;
            }
            else
            {
                if (model.role != 0) model.role = 0;
                if (model.carryEgg != -1) model.carryEgg = -1;
                if (model.armsLost != 0) model.armsLost = 0;
                if (model.grabTarget != -1) model.grabTarget = -1; // out of a match: holding nobody
            }
            int bird = (int)BirdKinds.Selected;
            if (model.birdKind != bird) model.birdKind = bird;
        }

        static void Copy(Transform from, Transform to)
        {
            if (from == null || to == null) return;
            to.SetPositionAndRotation(from.position, from.rotation);
        }

        static string LocalOutfit()
        {
            var ids = new List<string>();
            foreach (CosmeticSlot slot in System.Enum.GetValues(typeof(CosmeticSlot)))
            {
                string id = CosmeticState.Equipped(slot);
                if (!string.IsNullOrEmpty(id)) ids.Add(id);
            }
            return string.Join(",", ids);
        }

        public void SetMuted(bool muted)
        {
            if (model != null && IsMine) model.muted = muted;
            if (voice != null && IsMine) voice.mute = muted;
        }

        public void CastVote(int mapIndex, int round)
        {
            if (model == null || !IsMine) return;
            model.voteRound = round;
            model.vote = mapIndex;
        }

        public void RequestModeHole(int mode)
        {
            if (model == null || !IsMine) return;
            model.requestMode = mode;
            model.requestSeq = model.requestSeq + 1;
        }

        public void SendCatch(int victimClientId)
        {
            if (model == null || !IsMine) return;
            model.catchTarget = victimClientId;
            model.catchSeq = model.catchSeq + 1;
        }

        public void MarkEnded(int round)
        {
            if (model != null && IsMine) model.endedRound = round;
        }

        /// <summary>I used my special move: bump the counter so everyone else plays it on my copy.</summary>
        public void SendAbility()
        {
            if (model != null && IsMine) model.abilitySeq = model.abilitySeq + 1;
        }

        /// <summary>I ate a severed part (others see my head chomp).</summary>
        public void SendChomp()
        {
            if (model != null && IsMine) model.chompSeq = model.chompSeq + 1;
        }

        /// <summary>Someone else ate a part: their head chomps, with the sound and a puff at their mouth.</summary>
        void ChompChanged(NetPlayerModel m, int seq)
        {
            if (IsMine || seq <= 0 || Participant == null) return;
            Vector3 mouth = head != null ? head.position + head.forward * 0.12f - head.up * 0.06f : Participant.Position + Vector3.up;
            Chomp.Play(Participant.avatar, mouth, false);
        }

        /// <summary>I'm holding that player (by client id) with that hand; -1 = holding nobody.</summary>
        public void SendGrab(int targetClientId, int hand)
        {
            if (model == null || !IsMine) return;
            model.grabHand = hand;
            model.grabTarget = targetClientId;
        }

        /// <summary>I let go of that player with this velocity. Clears the grab in the same update.</summary>
        public void SendThrow(int targetClientId, Vector3 velocity)
        {
            if (model == null || !IsMine) return;
            model.throwTarget = targetClientId;
            model.throwVel = velocity;
            model.throwSeq = model.throwSeq + 1;
            model.grabTarget = -1;
        }

        /// <summary>I ripped that turtle's flipper off: their own client applies it (and counts the catch).</summary>
        public void SendRip(int targetClientId, int side)
        {
            if (model == null || !IsMine) return;
            model.ripTarget = targetClientId;
            model.ripSide = side;
            model.ripSeq = model.ripSeq + 1;
        }

        public void SetCaught(bool caught)
        {
            if (model != null && IsMine && model.caught != caught) model.caught = caught;
        }

        // ------------------------------------------------------------------ everyone else's copy

        void UpdateRemote()
        {
            if (_turtle == null && _bird == null) RebuildLook();
            if (_turtle == null && _bird == null) return;

            string outfit = model.cosmetics ?? "";
            if (outfit != _builtOutfit || model.shell != _builtShell) ApplyLook();

            var want = Role == Role.Bird && _bird != null ? _bird : _turtle;
            if (_shown != want) Show(want);
            if (_bird != null && BirdLook.Current(_bird) != (BirdKind)model.birdKind) BirdLook.Apply(_bird, (BirdKind)model.birdKind); // their chosen bird

            // Feet under the head (for catching, chasing and eggs).
            if (_feet != null && head != null)
            {
                float eye = Role == Role.Bird ? 2.0f : 1.3f;
                _feet.position = head.position + Vector3.down * eye;
            }

            // Name tag over the head, facing the camera; the mic icon shows (and bounces) while they talk.
            var cam = Camera.main;
            if (_tagRoot != null && head != null)
            {
                _tagRoot.position = head.position + Vector3.up * (Role == Role.Bird ? 0.75f : 0.55f);
                if (cam != null) _tagRoot.rotation = Quaternion.LookRotation(_tagRoot.position - cam.transform.position);
                string label = PlayerName;
                if (label != _tagText)
                {
                    _tagText = label;
                    _tag.text = label;
                    _tag.ForceMeshUpdate();
                    UI.UiTheme.SetPanel(_tagPanel, new Vector2(_tag.preferredWidth + 0.08f, 0.13f), UI.PanelStyle.Dark, 0.018f);
                }
            }
            if (_mic != null)
            {
                float level = voice != null && !model.muted ? voice.voiceVolume : 0f;
                bool talking = level > 0.05f;
                UI.UiTheme.SetIcon(_mic, model.muted ? UI.UiTheme.Icon.MicOff : UI.UiTheme.Icon.Mic);
                _mic.enabled = talking || model.muted;
                _dot.localScale = Vector3.one * (0.07f + (talking ? level * 0.05f : 0f));
            }
            if (Participant != null)
            {
                Participant.role = Role;
                Participant.displayName = PlayerName;
                Participant.avatar = _shown;
                Participant.BirdKindIndex = model.birdKind;
                // Ripped flippers: hide each one they've lost (and show them again on a new round).
                if (_syncedArms != model.armsLost) // only when they publish a change (the bird hides it at once on its own side)
                {
                    _syncedArms = model.armsLost;
                    Participant.ArmsLost = model.armsLost;
                    if (_turtle != null)
                    {
                        // A new round (nothing lost) gives the flippers back and clears the stumps; otherwise
                        // just hide what's lost (the stump comes from the severed part's NetPart, with the exact cut).
                        if (model.armsLost == 0) ArmRip.RestoreArms(_turtle);
                        for (int side = 0; side < 2; side++)
                            if ((model.armsLost & (1 << side)) != 0) ArmRip.HideArm(_turtle, side);
                    }
                }
            }
            MakeVoiceSpatial();
        }

        void Show(TurtleAvatar which)
        {
            if (_turtle != null) _turtle.gameObject.SetActive(_turtle == which);
            if (_bird != null) _bird.gameObject.SetActive(_bird == which);
            _shown = which;
            if (_catchZone != null) _catchZone.gameObject.SetActive(Role == Role.Turtle);
        }

        /// <summary>Builds (or rebuilds after a scene change / a pop) the turtle and bird bodies for this player.</summary>
        void RebuildLook()
        {
            if (IsMine) return;
            if (_turtle != null) Destroy(_turtle.gameObject);
            if (_bird != null) Destroy(_bird.gameObject);
            _turtle = _bird = _shown = null;
            _builtOutfit = null;
            _builtShell = -1;

            var art = GameArt.Instance;
            if (art == null || head == null) return;
            _turtle = MakeBody(art.turtlePrefab, "Turtle");
            _bird = MakeBody(art.birdPrefab, "Bird");

            if (_feet == null)
            {
                _feet = new GameObject("Feet").transform;
                _feet.SetParent(transform, false);
                var zone = new GameObject("CatchZone");
                zone.transform.SetParent(_feet, false);
                zone.layer = 2; // Ignore Raycast, like the AI's catch zones
                var col = zone.AddComponent<CapsuleCollider>();
                col.isTrigger = true;
                col.radius = 0.45f;
                col.height = 1.2f;
                col.center = new Vector3(0f, 0.55f, 0f);
                _catchZone = zone.AddComponent<CatchTarget>();
            }
            if (Participant == null)
            {
                Participant = gameObject.AddComponent<Participant>();
                Participant.isLocal = false;
                Participant.isAI = false;
            }
            Participant.feet = _feet;
            _catchZone.participant = Participant;

            if (_tag == null)
            {
                // Name tag: pixel text on a small sea-blue frame, a mic icon that lights up while they talk.
                _tagRoot = new GameObject("NameTag").transform;
                _tagRoot.SetParent(transform, false);
                _tagPanel = UI.UiTheme.Panel(_tagRoot, "Frame", new Vector3(0f, 0f, 0.005f), new Vector2(0.5f, 0.13f), UI.PanelStyle.Dark, 0.018f, 0);
                _tag = UI.UiTheme.Text(_tagRoot, "Name", Vector3.zero, 0.9f, UI.TextKind.Body);
                _tag.rectTransform.sizeDelta = new Vector2(2f, 0.3f);
                _tag.sortingOrder = 2;
                _mic = UI.UiTheme.IconObject(_tagRoot, UI.UiTheme.Icon.Mic, new Vector3(0f, 0.13f, 0f), 0.07f, 3);
                _dot = _mic.transform;
            }
            ApplyLook();
            Show(Role == Role.Bird && _bird != null ? _bird : _turtle);
        }

        TurtleAvatar MakeBody(GameObject prefab, string label)
        {
            if (prefab == null) return null;
            var go = Instantiate(prefab, transform);
            go.name = $"{label} ({PlayerName})";
            var a = go.GetComponent<TurtleAvatar>();
            if (a == null) { Destroy(go); return null; }
            a.isLocal = false;
            a.headTarget = head;
            a.leftHandTarget = leftHand;
            a.rightHandTarget = rightHand;
            a.ApplyLocalVisibility();
            // Display bodies only: no physics from remote players' bodies.
            foreach (var c in go.GetComponentsInChildren<Collider>()) c.enabled = false;
            return a;
        }

        void ApplyLook()
        {
            _builtOutfit = model.cosmetics ?? "";
            _builtShell = model.shell;
            if (_turtle != null)
            {
                _turtle.SetShellVariant(model.shell);
                var wearer = _turtle.GetComponent<CosmeticWearer>();
                if (wearer == null) wearer = _turtle.gameObject.AddComponent<CosmeticWearer>();
                wearer.source = CosmeticWearer.Source.Fixed;
                wearer.Wear(_builtOutfit.Length > 0 ? _builtOutfit.Split(',') : new string[0]);
            }
        }

        bool _voiceSpatial;

        /// <summary>Proximity voice: the voice's audio source plays from the head, quieter further away.</summary>
        void MakeVoiceSpatial()
        {
            if (_voiceSpatial || voice == null) return;
            var source = voice.GetComponentInChildren<AudioSource>();
            if (source == null) return;
            source.spatialBlend = 1f;
            source.rolloffMode = AudioRolloffMode.Linear;
            source.minDistance = 1.5f;
            source.maxDistance = 22f;
            source.dopplerLevel = 0f;
            _voiceSpatial = true;
        }

        // ------------------------------------------------------------------ match events

        void CaughtChanged(NetPlayerModel m, bool caught)
        {
            if (IsMine || !caught || Participant == null) return;
            var manager = GameModeManager.Instance;
            if (manager != null && !Participant.Caught) manager.Catch(Participant, Participant.Position + Vector3.up);
        }

        void CatchSeqChanged(NetPlayerModel m, int seq)
        {
            // Someone (the bird) caught somebody. If it's me, I pop.
            var service = NetService.Instance;
            if (IsMine || service == null || m.catchTarget != service.LocalClientId) return;
            var manager = GameModeManager.Instance;
            var me = manager != null ? manager.LocalPlayer : null;
            if (me != null && !me.Caught) manager.Catch(me, head != null ? head.position : me.Position);
        }

        /// <summary>
        /// Someone else used their special move. A turtle tucks (and can't be caught here for the same
        /// 0.6 s, so my bird won't catch them mid-tuck); a bird screeches from where it is.
        /// </summary>
        void AbilityChanged(NetPlayerModel m, int seq)
        {
            if (IsMine || Participant == null || seq <= 0) return;
            if (Role == Role.Turtle)
            {
                Participant.ProtectFor(0.6f);
                ShellTuck.Play(_shown, 0.6f);
                Sfx.Play(Sfx.Tuck, Participant.Position, 0.8f);
            }
            else
            {
                // Each bird's move as others notice it (PlayerAbility has the bird's own side).
                Vector3 at = head != null ? head.position : Participant.Position + Vector3.up * 2f;
                var kind = (BirdKind)model.birdKind;
                if (kind == BirdKind.Owl) return; // silent: nobody hears night eyes
                if (kind == BirdKind.Frigatebird) { Sfx.Play(Sfx.Tuck, at, 0.5f, 0.6f); return; }
                if (kind == BirdKind.Shrike) { Sfx.Play(Sfx.Crunch, at, 0.5f, 1.4f); return; }
                Sfx.Play(Sfx.Screech, at, 1f, kind == BirdKind.Gull ? 1.35f : 1.1f);
                if (kind == BirdKind.Gull)
                {
                    // The gull's stun screech: my turtle stops dead if it's close.
                    var manager = GameModeManager.Instance;
                    var me = manager != null ? manager.LocalPlayer : null;
                    var ability = PlayerAbility.Local;
                    float radius = ability != null ? ability.stunRadius : 6f;
                    if (me != null && me.role == Role.Turtle && !me.Caught && (me.Position - Participant.Position).sqrMagnitude < radius * radius)
                        PlayerAbility.StunLocal(ability != null ? ability.stunSeconds : 1f);
                }
            }
        }

        /// <summary>
        /// Someone ripped a flipper off somebody. If it's mine, my client applies it: the flipper flies off,
        /// I lose that hand's locomotion, and losing both counts as caught (ArmRip.Apply handles all of it).
        /// </summary>
        void RipChanged(NetPlayerModel m, int seq)
        {
            var service = NetService.Instance;
            if (IsMine || seq <= 0 || service == null || m.ripTarget != service.LocalClientId) return;
            var manager = GameModeManager.Instance;
            var me = manager != null ? manager.LocalPlayer : null;
            if (me == null || me.Caught || ArmRip.HasLost(me, m.ripSide)) return;
            ArmRip.Apply(me, m.ripSide, head != null ? head.position : me.Position, 0.6f, false); // the ripper spawned the part; its NetPart sets the exact stump
        }

        void CarryChanged(NetPlayerModel m, int egg)
        {
            if (IsMine || Participant == null) return;
            var es = GameModeManager.Instance as EggStealMode;
            var eggs = es != null ? es.eggs : null;
            if (eggs == null) return;
            if (egg >= 0 && egg < eggs.Length && eggs[egg] != null && Participant.Carrying == null)
                eggs[egg].TryPickUp(Participant);
            else if (egg < 0 && _lastCarry >= 0 && Participant.Carrying != null && !Participant.Caught)
            {
                // Put down without being caught: if they're at the burrow, EggStealMode delivers it by itself;
                // anywhere else they dropped it.
                var carried = Participant.Carrying;
                bool home = es.home != null && Vector3.Distance(Participant.Position, es.home.position) < es.homeRadius + 1.5f;
                if (!home && carried.State == StealEgg.EggState.Carried && carried.Carrier == Participant) carried.Drop();
            }
            _lastCarry = egg;
        }
    }
}
#endif
