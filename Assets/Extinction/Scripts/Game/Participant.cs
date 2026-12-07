using System.Collections.Generic;
using Extinction.Characters;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Someone taking part in a round: the local player, an AI, or (later) a networked player.
    /// The mode manager keeps the list; nothing here assumes there is only one player.
    /// </summary>
    public class Participant : MonoBehaviour
    {
        public static readonly List<Participant> All = new List<Participant>();

        public string displayName = "Turtle";
        public Role role = Role.Turtle;
        public bool isLocal;
        public bool isAI;
        [Tooltip("Where the creature is for catching and chasing (feet). Defaults to this transform.")]
        public Transform feet;
        [Tooltip("The visible creature (for popping apart when caught).")]
        public TurtleAvatar avatar;

        public bool Caught { get; private set; }
        /// <summary>Mode-specific: safe this wave (Escape), etc. The bird ignores safe turtles.</summary>
        public bool Safe { get; set; }
        /// <summary>The egg (or anything else) this turtle carries, if any.</summary>
        public StealEgg Carrying { get; set; }

        public Vector3 Position
        {
            get
            {
                if (feet == null) return transform.position;
                return feet.position;
            }
        }

        /// <summary>Can the bird catch this one right now? (A turtle, not caught, not safe, not mid shell-tuck.)</summary>
        public bool Huntable => role == Role.Turtle && !Caught && !Safe && !Protected;

        /// <summary>True during a shell tuck: can't be caught. See <see cref="ProtectFor"/>.</summary>
        public bool Protected => Time.time < _protectedUntil;
        float _protectedUntil;

        /// <summary>Can't be caught for this many seconds (the turtle's shell-tuck dodge).</summary>
        public void ProtectFor(float seconds) => _protectedUntil = Mathf.Max(_protectedUntil, Time.time + seconds);

        /// <summary>Flippers ripped off this round, as bits: 1 = left, 2 = right, 3 = both. See ArmRip.</summary>
        public int ArmsLost { get; set; }

        /// <summary>Remote players: which bird (BirdKind) they fly as, synced by NetPlayer. Local players use BirdKinds.Selected.</summary>
        public int BirdKindIndex { get; set; }

        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() { All.Remove(this); }

        public void MarkCaught() => Caught = true;
        public void ResetForRound() { Caught = false; Safe = false; Carrying = null; _protectedUntil = 0f; ArmsLost = 0; }
    }
}
