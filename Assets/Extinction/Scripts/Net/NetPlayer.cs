#if NORMCORE
using System.Collections.Generic;
using Extinction.Characters;
using Extinction.Core;
using Extinction.Game;
using Extinction.Player;
using Normal.Realtime;
using UnityEngine;

namespace Extinction.Net
{
    /// <summary>One person in the room, as everyone sees them (synced by Normcore).</summary>
    [RealtimeModel]
    public partial class NetPlayerModel
    {
        [RealtimeProperty(1, true, true)] string _name;
        [RealtimeProperty(2, true, true)] int _shell;
        [RealtimeProperty(3, true, true)] int _role;          // 0 turtle, 1 bird
        [RealtimeProperty(4, true, true)] bool _caught;
        [RealtimeProperty(5, true, true)] int _armsLost;      // bits: 1 left, 2 right
        [RealtimeProperty(6, true, true)] int _grabTarget;    // client id I'm holding, -1 nobody
        [RealtimeProperty(7, true, true)] int _grabHand;      // 0 left, 1 right
        [RealtimeProperty(8, true, true)] int _throwTarget;   // client id I last let go of
        [RealtimeProperty(9, true, true)] int _throwSeq;      // bumps on every let-go
        [RealtimeProperty(10, true, true)] Vector3 _throwVel;
        [RealtimeProperty(11, true, true)] int _catchTarget;  // client id I (the bird) caught last
        [RealtimeProperty(12, true, true)] int _catchSeq;
        [RealtimeProperty(13, true, true)] int _ripTarget;    // client id whose arm I ripped last
        [RealtimeProperty(14, true, true)] int _ripSide;
        [RealtimeProperty(15, true, true)] float _ripCut;     // where along the arm
        [RealtimeProperty(16, true, true)] int _ripSeq;
        [RealtimeProperty(17, true, true)] int _chompSeq;     // bumps every time I eat a part
        [RealtimeProperty(18, true, true)] int _requestMode;  // the drop shaft I jumped down, -1 none
        [RealtimeProperty(19, true, true)] int _requestSeq;
        [RealtimeProperty(20, true, true)] bool _inMatch;     // playing the current round
        [RealtimeProperty(21, true, true)] bool _muted;
        [RealtimeProperty(22, true, true)] string _outfit;    // what I'm wearing: "tophat,rag,"
    }

    /// <summary>
    /// A player in the room (prefab Resources/ExtNetPlayer: Head, LeftHand, RightHand with RealtimeTransforms,
    /// RealtimeAvatarVoice on the head). Your own copy follows your rig and writes your state; everyone else's
    /// copy shows their creature (turtle or bird), driven by those synced transforms, and is a
    /// <see cref="Creature"/> the match plays with. Nobody ever moves anyone else's body: grabs, throws,
    /// catches and rips are counters the target's own machine reacts to.
    /// </summary>
    public class NetPlayer : RealtimeComponent<NetPlayerModel>
    {
        public static readonly List<NetPlayer> All = new List<NetPlayer>();

        public Transform head, leftHand, rightHand;
        public RealtimeAvatarVoice voice;

        public int ClientId => realtimeView != null ? realtimeView.ownerIDSelf : -1;
        public bool IsMine => realtimeView != null && realtimeView.isOwnedLocallySelf;
        public NetPlayerModel State => model;
        /// <summary>Remote players: the creature the match sees.</summary>
        public Creature Creature { get; private set; }

        Transform _feet;
        int _builtRole = -1, _builtShell = -1;
        string _builtOutfit;
        bool _ownsTransforms;
        readonly Dictionary<string, int> _seen = new Dictionary<string, int>();

        void Awake() => DontDestroyOnLoad(gameObject);
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);
        void OnDestroy()
        {
            All.Remove(this);
            if (Creature != null && Creature.avatar != null) Destroy(Creature.avatar.gameObject);
        }

        protected override void OnRealtimeModelReplaced(NetPlayerModel previous, NetPlayerModel current)
        {
            if (current == null || !current.isFreshModel) return;
            current.grabTarget = -1; current.throwTarget = -1; current.catchTarget = -1; current.ripTarget = -1; current.requestMode = -1;
        }

        void LateUpdate()
        {
            if (model == null) return;
            if (IsMine) UpdateMine(); else UpdateRemote();
        }

        // ------------------------------------------------------------------ my own copy

        void UpdateMine()
        {
            var rig = PlayerRig.Local;
            if (rig == null) return;
            if (!_ownsTransforms)
            {
                foreach (var t in new[] { head, leftHand, rightHand }) t.GetComponent<RealtimeTransform>().RequestOwnership();
                _ownsTransforms = true;
            }
            head.SetPositionAndRotation(rig.Head.position, rig.Head.rotation);
            leftHand.SetPositionAndRotation(rig.LeftHand.transform.position, rig.LeftHand.transform.rotation);
            rightHand.SetPositionAndRotation(rig.RightHand.transform.position, rig.RightHand.transform.rotation);

            if (Time.frameCount % 15 != 0) return; // the slow fields: four times a second is plenty
            Set(Settings.PlayerName, model.name, v => model.name = v);
            if (model.shell != Settings.ShellColor) model.shell = Settings.ShellColor;
            int role = rig.IsBird ? 1 : 0;
            if (model.role != role) model.role = role;
            var match = Match.Current;
            bool inMatch = match != null && match.Local != null;
            if (model.inMatch != inMatch) model.inMatch = inMatch;
            if (!inMatch && model.caught) model.caught = false;
            if (!inMatch && model.armsLost != 0) model.armsLost = 0;
            if (model.muted != Settings.Muted) model.muted = Settings.Muted;
            Set(Lobby.Cosmetics.Outfit, model.outfit, v => model.outfit = v);
            if (voice != null) voice.mute = Settings.Muted;
            Reactions();
        }

        static void Set(string want, string have, System.Action<string> write) { if (want != have) write(want); }

        /// <summary>
        /// Things other players did to me: caught me, ripped my arm, grabbed me, threw me. Each is a counter on
        /// their copy, so it's acted on exactly once.
        /// </summary>
        void Reactions()
        {
            int me = ClientId;
            var match = Match.Current;
            var local = match != null ? match.Local : null;
            bool held = false;
            foreach (var p in All)
            {
                if (p == this || p.model == null || p.Creature == null) continue;
                var m = p.model;
                if (Fresh(p, "catch", m.catchSeq) && m.catchTarget == me && local != null) match.Catch(local, p.Creature);
                if (Fresh(p, "rip", m.ripSeq) && m.ripTarget == me && local != null) match.Rip(local, m.ripSide, m.ripCut, p.Creature);
                if (m.grabTarget == me && local != null && !local.Caught)
                {
                    held = true;
                    local.Held = true;
                    local.HeldBy = m.grabHand == 0 ? p.leftHand : p.rightHand;
                }
                if (Fresh(p, "throw", m.throwSeq) && m.throwTarget == me && PlayerRig.Local != null)
                {
                    if (local != null) { local.Held = false; local.HeldBy = null; }
                    PlayerRig.Local.Body.linearVelocity = Vector3.ClampMagnitude(m.throwVel, LocalGrab.MaxThrow);
                }
            }
            if (!held && local != null && local.HeldBy != null && local.HeldBy.GetComponentInParent<NetPlayer>() != null)
            {
                local.Held = false;
                local.HeldBy = null;
            }
        }

        /// <summary>True once each time another player's counter moves on (the first sighting just records it).</summary>
        bool Fresh(NetPlayer p, string what, int seq)
        {
            string key = p.ClientId + what;
            if (!_seen.TryGetValue(key, out int seen)) { _seen[key] = seq; return false; }
            if (seen == seq) return false;
            _seen[key] = seq;
            return true;
        }

        // ------------------------------------------------------------------ everyone else's copy

        void UpdateRemote()
        {
            if (_builtRole != model.role || (_builtShell != model.shell && model.role == 0)) Rebuild();
            if (_builtOutfit != model.outfit) { _builtOutfit = model.outfit; Lobby.Cosmetics.Dress(Creature.avatar, model.outfit); }
            var c = Creature;
            c.displayName = string.IsNullOrEmpty(model.name) ? "TURTLE" : model.name;
            c.enabled = model.inMatch; // only counted by the match while they're actually in it
            _feet.position = head.position - Vector3.up * (model.role == 1 ? 1.85f : 0.82f);
            // Caught (seen by everyone but the catcher, who already burst them): burst without making parts.
            if (model.caught && !c.Caught && model.inMatch) { c.MarkCaught(); Severed.Burst(c, head.position + Vector3.up, false); }
            if (!model.caught && c.Caught) { c.ResetForRound(); c.avatar.gameObject.SetActive(true); Severed.Restore(c.avatar); }
            c.ArmsLost = model.armsLost;
            if (Fresh(this, "chomp", model.chompSeq)) Chomp.Play(c.avatar, head.position + head.forward * 0.1f, false);
            if (voice != null) voice.mute = false;
            // Voice in 3D: loud close up, gone past ~22 m.
            var src = voice != null ? voice.GetComponentInChildren<AudioSource>() : null;
            if (src != null && src.spatialBlend < 1f) { src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Linear; src.minDistance = 1.5f; src.maxDistance = 22f; }
        }

        /// <summary>Builds (or rebuilds) the creature others see: their turtle in their shell, or the bird.</summary>
        void Rebuild()
        {
            _builtRole = model.role;
            _builtShell = model.shell;
            if (Creature == null)
            {
                Creature = gameObject.AddComponent<Creature>();
                _feet = new GameObject("Feet").transform;
                _feet.SetParent(transform, false);
                Creature.feet = _feet;
            }
            if (Creature.avatar != null) Destroy(Creature.avatar.gameObject);
            var a = model.role == 1 ? BirdModel.Build(null) : TurtleModel.Build(null, model.shell, ClientId + 1);
            a.headTarget = head;
            a.leftHandTarget = leftHand;
            a.rightHandTarget = rightHand;
            Creature.avatar = a;
            Creature.role = model.role == 1 ? Role.Bird : Role.Turtle;
            _builtOutfit = null; // dress the new body
        }
    }
}
#endif
