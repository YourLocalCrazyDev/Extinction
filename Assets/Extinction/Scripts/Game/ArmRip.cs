using Extinction.Characters;
using Extinction.Online;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// The bird ripping a turtle's flipper off: it grabs the turtle's arm or flipper (PlayerGrab) and pulls
    /// away. The limb is cut exactly where it was grabbed (<see cref="SeveredPart.CutLimb"/>): the shoulder
    /// keeps a capped, bloody stump, and the rest (arm beyond the cut and the flipper) becomes a severed part
    /// that stays for the round (grab it, throw it, eat it). That turtle can't use that hand to move until
    /// the round ends. Losing both flippers is a catch.
    /// <para>Who applies it: for AI turtles, the bird's own client. For another player, the bird's client
    /// spawns the (networked) part and asks the victim's client (ReportRip); the victim applies it to
    /// themselves and publishes which flippers they have left (armsLost), so everyone hides the right ones.
    /// Every machine puts the stump where the part's model says the cut was.</para>
    /// </summary>
    public static class ArmRip
    {
        /// <summary>Has this turtle lost that flipper (0 left, 1 right)?</summary>
        public static bool HasLost(Participant p, int side) => p != null && (p.ArmsLost & (1 << side)) != 0;

        /// <summary>
        /// The bird (<paramref name="ripper"/>) rips <paramref name="target"/>'s flipper off at
        /// <paramref name="cut"/> along the arm (0 shoulder, 1 flipper). Returns the severed part when it is
        /// local (offline / AI), so the ripper can keep holding it; null online (it arrives as a network object).
        /// </summary>
        public static SeveredPart Rip(Participant target, int side, Participant ripper, Vector3 at, float cut)
        {
            if (target == null || HasLost(target, side)) return null;
            bool bothGone = (target.ArmsLost | (1 << side)) == 3;
            if (!target.isAI && !target.isLocal && OnlinePlay.InMatch)
                OnlinePlay.Service.ReportRip(target, side); // the victim applies it on their side
            var part = Apply(target, side, at, cut, true);
            if (ripper != null && ripper.isLocal) Feedback.MadeCatch();
            if (bothGone)
            {
                var manager = GameModeManager.Instance;
                if (manager != null) manager.Catch(target, at, ripper);
            }
            return part;
        }

        /// <summary>
        /// Shows a lost flipper on any turtle and, for the local player, takes that hand's movement away.
        /// <paramref name="spawnPart"/>: this machine makes the severed part (only the ripper does).
        /// Safe to call twice (it only acts the first time).
        /// </summary>
        public static SeveredPart Apply(Participant target, int side, Vector3 at, float cut, bool spawnPart)
        {
            if (target == null || HasLost(target, side)) return null;
            target.ArmsLost |= 1 << side;
            SeveredPart part = null;
            var avatar = target.avatar;
            Vector3 wound = at;
            if (avatar != null)
            {
                var anchor = side == 0 ? avatar.leftShoulder : avatar.rightShoulder;
                Vector3 shoulder = anchor != null ? anchor.position : at;
                var flipper = side == 0 ? avatar.leftFlipper : avatar.rightFlipper;
                wound = flipper != null ? Vector3.Lerp(shoulder, flipper.position, Mathf.Min(cut, 1f)) : shoulder;
                if (spawnPart)
                {
                    // The cut-off piece flies the way it was pulled, with a little lift.
                    Vector3 pull = at - wound;
                    Vector3 v = (pull.sqrMagnitude > 1e-4f ? pull.normalized : Vector3.up) * 2.5f + Vector3.up * 1.2f;
                    part = SeveredPart.SpawnFrom(target, side == 0 ? PartKind.LeftLimbCut : PartKind.RightLimbCut, cut, v);
                }
                SeveredPart.MakeStump(avatar, side, cut); // the network part redoes this on every machine with the same cut
                HideArm(avatar, side);
            }
            Gore.Burst(wound, (wound - at).sqrMagnitude > 1e-4f ? wound - at : Vector3.up, 14);
            Gore.SplatAt(wound, 0.4f);
            Sfx.Play(Sfx.Crunch, wound, 1f, Random.Range(1.05f, 1.25f));
            Feedback.Bark(target, wound, true);       // a yelp from the victim
            if (spawnPart || target.isLocal)
            {
                Feedback.HitStop(0.07f);              // the rip lands with weight
                Feedback.Shake(0.04f, 0.25f);
            }

            if (target.isLocal)
            {
                Feedback.Rumble(side == 0 ? UnityEngine.XR.XRNode.LeftHand : UnityEngine.XR.XRNode.RightHand, 1f, 0.4f);
                var rig = Object.FindFirstObjectByType<PlayerRole>();
                if (rig != null) rig.LoseHand(side);
                Hud.Show("FLIPPER RIPPED OFF!", target.ArmsLost == 3 ? null : "that hand can't move you now", UI.UiTheme.Blood, 1.5f);
            }
            return part;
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

        /// <summary>Gives an avatar both flippers back and takes the stumps away (a new round).</summary>
        public static void RestoreArms(TurtleAvatar avatar)
        {
            if (avatar == null) return;
            foreach (var t in new[] { avatar.leftFlipper, avatar.rightFlipper, avatar.leftArm, avatar.rightArm })
                if (t != null && !t.gameObject.activeSelf) t.gameObject.SetActive(true);
            SeveredPart.RemoveStumps(avatar);
        }
    }
}
