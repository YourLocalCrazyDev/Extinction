using Extinction.Characters;
using Extinction.Online;
using Extinction.Player;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace Extinction.Game
{
    /// <summary>
    /// The local player's one special move, on a cooldown. Same button for both roles:
    /// A or X on either controller in VR, E (or the right mouse button) in PC mode.
    /// <list type="bullet">
    /// <item><b>Turtle: shell tuck.</b> Pull into your shell and roll a short way forward. For
    /// <see cref="tuckSeconds"/> you can't be caught. Cooldown <see cref="tuckCooldown"/> s.</item>
    /// <item><b>Bird: dive.</b> A fast lunge forward with a screech. AI turtles near you panic and slow down
    /// for a moment. Cooldown <see cref="diveCooldown"/> s.</item>
    /// </list>
    /// Online, using it bumps a counter on your network player, so everyone else sees the tuck or hears
    /// the screech (and a bird's client won't catch you mid-tuck). Added to the rig by <see cref="PlayerRole"/>.
    /// </summary>
    public class PlayerAbility : MonoBehaviour
    {
        [Header("Turtle: shell tuck")]
        public float tuckSeconds = 0.6f;
        public float tuckCooldown = 4f;
        [Tooltip("Speed of the little roll forward (m/s).")]
        public float tuckRollSpeed = 5f;

        [Header("Bird: dive")]
        public float diveCooldown = 6f;
        [Tooltip("Speed of the lunge (m/s).")]
        public float diveSpeed = 8.5f;
        public float diveSeconds = 0.3f;
        [Tooltip("AI turtles this close when you screech slow down.")]
        public float screechRadius = 7f;
        public float screechSlowSeconds = 1.4f;

        public PlayerRole rig;

        /// <summary>Seconds until the ability can be used again (0 = ready).</summary>
        public float CooldownLeft => Mathf.Max(0f, _readyAt - Time.time);
        public static PlayerAbility Local { get; private set; }

        float _readyAt;
        bool _wasPressed;

        void OnEnable() => Local = this;
        void OnDisable() { if (Local == this) Local = null; }

        void Update()
        {
            var manager = GameModeManager.Instance;
            var me = rig != null ? rig.participant : null;
            bool canUse = manager != null && manager.State == RoundState.Playing && me != null && !me.Caught && !rig.IsGhost;

            bool pressed = ButtonHeld();
            if (canUse && pressed && !_wasPressed)
            {
                if (Time.time >= _readyAt) Use(me);
                else Sfx.Play(Sfx.Beep, null, 0.25f, 0.7f); // a low "not yet" blip
            }
            _wasPressed = pressed;
        }

        /// <summary>A or X on either controller, or E / right mouse button in PC mode.</summary>
        static bool ButtonHeld()
        {
            if (DesktopRig.PcModeActive)
                return (Keyboard.current != null && Keyboard.current.eKey.isPressed) ||
                       (Mouse.current != null && Mouse.current.rightButton.isPressed);
            foreach (var node in new[] { XRNode.LeftHand, XRNode.RightHand })
            {
                var dev = InputDevices.GetDeviceAtXRNode(node);
                if (dev.isValid && dev.TryGetFeatureValue(UnityEngine.XR.CommonUsages.primaryButton, out bool down) && down) return true;
            }
            return false;
        }

        void Use(Participant me)
        {
            Vector3 forward = rig.head != null ? rig.head.forward : transform.forward;
            forward = Vector3.ProjectOnPlane(forward, Vector3.up).normalized;
            Feedback.Ability();
            if (me.role == Role.Turtle)
            {
                _readyAt = Time.time + tuckCooldown;
                me.ProtectFor(tuckSeconds);
                rig.Boost(forward * tuckRollSpeed + Vector3.up * 1.2f, tuckSeconds * 0.6f);
                Sfx.Play(Sfx.Tuck, me.Position, 0.8f);
                Hud.Show("TUCK!", null, UI.UiTheme.Aqua, 0.5f, UI.UiTheme.Icon.Turtle);
            }
            else
            {
                _readyAt = Time.time + diveCooldown;
                rig.Boost(forward * diveSpeed + Vector3.up * 0.8f, diveSeconds);
                Sfx.Play(Sfx.Screech, me.Position + Vector3.up * 2f, 1f, Random.Range(1.05f, 1.2f));
                ScreechAt(me.Position, screechRadius, screechSlowSeconds);
                Hud.Show("DIVE!", null, UI.UiTheme.Coral, 0.5f, UI.UiTheme.Icon.Bird);
            }
            if (OnlinePlay.InMatch) OnlinePlay.Service.ReportAbility();
        }

        /// <summary>AI turtles near a screech panic: they slow down for a moment.</summary>
        public static void ScreechAt(Vector3 at, float radius, float seconds)
        {
            foreach (var p in Participant.All)
            {
                if (p == null || !p.isAI || p.role != Role.Turtle || p.Caught) continue;
                if ((p.Position - at).sqrMagnitude > radius * radius) continue;
                var ai = p.GetComponent<TurtleAI>();
                if (ai != null) ai.Panic(seconds);
            }
        }
    }

    /// <summary>
    /// The shell-tuck look on any turtle (AI, or another player online): the head and flippers pull in
    /// and the body squashes down into the shell, then everything pops back out. Purely visual.
    /// Runs after <see cref="TurtleAvatar"/> has posed the parts for the frame.
    /// </summary>
    public class ShellTuck : MonoBehaviour
    {
        TurtleAvatar _avatar;
        float _until, _length;
        Vector3 _headScale, _leftScale, _rightScale, _bodyScale;
        bool _active;

        public static void Play(TurtleAvatar avatar, float seconds)
        {
            if (avatar == null) return;
            var tuck = avatar.GetComponent<ShellTuck>();
            if (tuck == null) tuck = avatar.gameObject.AddComponent<ShellTuck>();
            tuck.Begin(avatar, seconds);
        }

        void Begin(TurtleAvatar avatar, float seconds)
        {
            _avatar = avatar;
            if (!_active)
            {
                // Remember the normal sizes once, so repeated tucks always return to them.
                _headScale = avatar.head != null ? avatar.head.localScale : Vector3.one;
                _leftScale = avatar.leftFlipper != null ? avatar.leftFlipper.localScale : Vector3.one;
                _rightScale = avatar.rightFlipper != null ? avatar.rightFlipper.localScale : Vector3.one;
                _bodyScale = avatar.body != null ? avatar.body.localScale : Vector3.one;
            }
            _length = seconds;
            _until = Time.time + seconds;
            _active = true;
        }

        void LateUpdate()
        {
            if (!_active || _avatar == null) return;
            float left = _until - Time.time;
            float t = 1f - Mathf.Clamp01(left / _length);              // 0 -> 1 over the tuck
            float inAmount = Mathf.Clamp01(Mathf.Min(t, 1f - t) * 6f); // quick in, hold, quick out
            float s = Mathf.Lerp(1f, 0.25f, inAmount);
            if (_avatar.head != null) _avatar.head.localScale = _headScale * s;
            if (_avatar.leftFlipper != null) _avatar.leftFlipper.localScale = _leftScale * s;
            if (_avatar.rightFlipper != null) _avatar.rightFlipper.localScale = _rightScale * s;
            // Squash the body down into the shell. (No spin: TurtleAvatar blends the body's rotation from
            // the previous frame, so a roll applied here would build up instead of returning.)
            if (_avatar.body != null)
                _avatar.body.localScale = Vector3.Scale(_bodyScale, new Vector3(1.08f, Mathf.Lerp(1f, 0.72f, inAmount), 1.08f));
            if (left <= 0f)
            {
                if (_avatar.head != null) _avatar.head.localScale = _headScale;
                if (_avatar.leftFlipper != null) _avatar.leftFlipper.localScale = _leftScale;
                if (_avatar.rightFlipper != null) _avatar.rightFlipper.localScale = _rightScale;
                if (_avatar.body != null) _avatar.body.localScale = _bodyScale;
                _active = false;
            }
        }
    }
}
