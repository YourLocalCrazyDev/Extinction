using Extinction.Characters;
using Extinction.Core;
using UnityEngine;

namespace Extinction.Lobby
{
    /// <summary>
    /// The turtle mannequin on its little stand next to the computer: a still turtle wearing your shell
    /// colour (and, once the shop is in, everything you've equipped). It slowly turns so you see all of it.
    /// </summary>
    public class Mannequin : MonoBehaviour
    {
        CreatureAvatar _turtle;
        int _shown = -1;

        public static Mannequin Build(Transform stand)
        {
            var m = new GameObject("Mannequin").AddComponent<Mannequin>();
            m.transform.SetParent(stand, false);
            m.transform.localPosition = new Vector3(0f, 0.3f, 0f);
            return m;
        }

        void Update()
        {
            if (_shown != Settings.ShellColor) Rebuild();
            transform.Rotate(0f, 12f * Time.deltaTime, 0f);
            if (_turtle != null) TurtleModel.RestPose(_turtle);
        }

        /// <summary>Puts a fresh turtle on the stand in the current look.</summary>
        public void Rebuild()
        {
            if (_turtle != null) Destroy(_turtle.gameObject);
            _shown = Settings.ShellColor;
            _turtle = TurtleModel.Build(transform, _shown, 31);
            TurtleModel.RestPose(_turtle);
            Cosmetics?.Invoke(_turtle);
        }

        /// <summary>The shop plugs in here to dress the mannequin (shop milestone).</summary>
        public static System.Action<CreatureAvatar> Cosmetics;
    }
}
