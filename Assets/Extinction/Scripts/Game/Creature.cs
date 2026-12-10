using System.Collections.Generic;
using Extinction.Characters;
using UnityEngine;

namespace Extinction.Game
{
    public enum Role { Turtle, Bird }

    /// <summary>
    /// Someone in a match: the local player, a bot, or another player online. The match keeps them in
    /// <see cref="All"/>; nothing assumes there's only one human.
    /// </summary>
    public class Creature : MonoBehaviour
    {
        public static readonly List<Creature> All = new List<Creature>();

        public string displayName = "TURTLE";
        public Role role;
        public bool isLocal, isBot;
        /// <summary>The visible body (head, body, arms, hands).</summary>
        public CreatureAvatar avatar;
        /// <summary>Where it stands (for catching, objectives and the bot brains).</summary>
        public Transform feet;

        public bool Caught { get; private set; }
        /// <summary>Safe this wave (Escape: reached the sea). The bird ignores safe turtles.</summary>
        public bool Safe { get; set; }
        /// <summary>Limbs ripped off this round: bit 1 left, bit 2 right. Both gone counts as caught.</summary>
        public int ArmsLost { get; set; }
        /// <summary>The egg it's carrying (Egg Steal), if any.</summary>
        public StealEgg Carrying { get; set; }
        /// <summary>Held by someone right now (no struggling free).</summary>
        public bool Held { get; set; }
        /// <summary>The hand holding it (the bird bot's talons, another player's synced hand), when known.</summary>
        public Transform HeldBy { get; set; }
        /// <summary>Can't be caught until then (a turtle's shell tuck).</summary>
        public float ProtectedUntil { get; set; }

        public Vector3 Position => feet != null ? feet.position : transform.position;
        public bool Huntable => role == Role.Turtle && !Caught && !Safe && Time.time >= ProtectedUntil;
        public bool LostArm(int side) => (ArmsLost & (1 << side)) != 0;

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);

        public void MarkCaught() => Caught = true;
        public void ResetForRound() { Caught = false; Safe = false; ArmsLost = 0; Carrying = null; Held = false; ProtectedUntil = 0f; }
    }
}
