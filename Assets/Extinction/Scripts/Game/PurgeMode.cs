using System.Collections.Generic;
using System.Text;
using Extinction.Lobby;
using UnityEngine;
using UnityEngine.AI;

namespace Extinction.Game
{
    /// <summary>PURGE: the turtles survive the clock, or the bird catches them all.</summary>
    public class PurgeMode : GameModeManager
    {
        [Tooltip("Round length. Short rounds keep it snappy: 2 minutes.")]
        public float roundSeconds = 120f;

        public override GameMode Mode => GameMode.Purge;
        protected override float RoundLength => roundSeconds;

        protected override string RoleHint() => LocalRole == Role.Bird
            ? "Catch every turtle before the clock runs out!"
            : "Survive for 2 minutes!";

        protected override string StatusLine() => $"PURGE   {Clock(TimeLeft)}   Turtles left: {TurtlesLeft()}";

        protected override Role? CheckWinner()
        {
            if (TurtlesLeft() == 0) return Role.Bird;
            if (TimeLeft <= 0f) return Role.Turtle;
            return null;
        }
    }

}
