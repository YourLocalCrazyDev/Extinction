using Extinction.Characters;
using Extinction.Online;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// The bird ripping a turtle's flipper off: it grabs a flipper (PlayerGrab) and yanks its hand away.
    /// The flipper flies off with blood (or a dust puff with blood off), and that turtle can't use that
    /// hand to move until the round ends. Losing both flippers is a catch.
    /// <para>Who applies it: for AI turtles, the bird's own client. For another player, the bird's client
    /// asks the victim's client (ReportRip); the victim applies it to themselves and publishes which
    /// flippers they have left (armsLost), so everyone hides the right flippers.</para>
    /// </summary>
    public static class ArmRip
    {
        /// <summary>Has this turtle lost that flipper (0 left, 1 right)?</summary>
        public static bool HasLost(Participant p, int side) => p != null && (p.ArmsLost & (1 << side)) != 0;

        /// <summary>The bird (<paramref name="ripper"/>) rips <paramref name="target"/>'s flipper off.</summary>
        public static void Rip(Participant target, int side, Participant ripper, Vector3 at)
        {
            if (target == null || HasLost(target, side)) return;
            bool bothGone = (target.ArmsLost | (1 << side)) == 3;
            if (!target.isAI && !target.isLocal && OnlinePlay.InMatch)
                OnlinePlay.Service.ReportRip(target, side); // the victim applies it on their side
            Apply(target, side, at);
            if (ripper != null && ripper.isLocal) Feedback.MadeCatch();
            if (bothGone)
            {
                var manager = GameModeManager.Instance;
                if (manager != null) manager.Catch(target, at, ripper);
            }
        }

        /// <summary>
        /// Shows a lost flipper on any turtle and, for the local player, takes that hand's movement away.
        /// Safe to call twice (it only acts the first time).
        /// </summary>
        public static void Apply(Participant target, int side, Vector3 at)
        {
            if (target == null || HasLost(target, side)) return;
            target.ArmsLost |= 1 << side;
            var avatar = target.avatar;
            Vector3 shoulder = at;
            if (avatar != null)
            {
                var flipper = side == 0 ? avatar.leftFlipper : avatar.rightFlipper;
                var arm = side == 0 ? avatar.leftArm : avatar.rightArm;
                var anchor = side == 0 ? avatar.leftShoulder : avatar.rightShoulder;
                if (anchor != null) shoulder = anchor.position;
                if (flipper != null) Dismember.FlyOff(flipper, arm, shoulder - (flipper.position - shoulder));
                HideArm(avatar, side);
            }
            Gore.Burst(shoulder, (shoulder - at).sqrMagnitude > 1e-4f ? shoulder - at : Vector3.up, 12);
            Gore.SplatAt(shoulder, 0.4f);
            Sfx.Play(Sfx.Crunch, shoulder, 1f, 1.15f);

            if (target.isLocal)
            {
                Feedback.Rumble(side == 0 ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand, 1f, 0.4f);
                var rig = Object.FindFirstObjectByType<PlayerRole>();
                if (rig != null) rig.LoseHand(side);
                Hud.Show("FLIPPER RIPPED OFF!", target.ArmsLost == 3 ? null : "that hand can't move you now", UI.UiTheme.Coral, 1.5f);
            }
        }

        /// <summary>Hides a flipper and its arm on an avatar (until <see cref="RestoreArms"/>).</summary>
        public static void HideArm(TurtleAvatar avatar, int side)
        {
            if (avatar == null) return;
            var flipper = side == 0 ? avatar.leftFlipper : avatar.rightFlipper;
            var arm = side == 0 ? avatar.leftArm : avatar.rightArm;
            if (flipper != null) flipper.gameObject.SetActive(false);
            if (arm != null) arm.gameObject.SetActive(false);
        }

        /// <summary>Gives an avatar both flippers back (a new round).</summary>
        public static void RestoreArms(TurtleAvatar avatar)
        {
            if (avatar == null) return;
            foreach (var t in new[] { avatar.leftFlipper, avatar.rightFlipper, avatar.leftArm, avatar.rightArm })
                if (t != null && !t.gameObject.activeSelf) t.gameObject.SetActive(true);
        }
    }
}
