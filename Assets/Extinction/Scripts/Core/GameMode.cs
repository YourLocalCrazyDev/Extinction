namespace Extinction.Core
{
    /// <summary>The three ways to play (the three drop shafts in the lobby, left to right).</summary>
    public enum GameMode
    {
        /// <summary>Survive 3 minutes against the bird anywhere on the island.</summary>
        Purge = 0,
        /// <summary>Carry the eggs from the 3 nests back to your home burrow before time runs out.</summary>
        EggSteal = 1,
        /// <summary>Bulldog run: from the camp down the winding path to the ocean past the bird, in waves.</summary>
        Escape = 2,
    }

    public static class GameModes
    {
        public static string Title(GameMode m) => m == GameMode.Purge ? "PURGE" : m == GameMode.EggSteal ? "EGG STEAL" : "ESCAPE THE ISLAND";
    }
}
