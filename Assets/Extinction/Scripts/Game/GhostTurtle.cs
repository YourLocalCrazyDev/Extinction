using Extinction.Characters;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>A see-through floating turtle: what a caught AI turtle becomes until the round ends.</summary>
    public class GhostTurtle : MonoBehaviour
    {
        Vector3 _home;
        float _phase;
        float _rise;

        public static GhostTurtle Spawn(Vector3 at, Quaternion rotation, int shellVariant)
        {
            var art = GameArt.Instance;
            if (art == null || art.turtlePrefab == null) return null;
            var go = Instantiate(art.turtlePrefab, at, rotation);
            go.name = "GhostTurtle";
            var avatar = go.GetComponent<TurtleAvatar>();
            if (avatar != null)
            {
                avatar.SetShellVariant(shellVariant);
                avatar.UpdateLimbs();
                avatar.enabled = false;
            }
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (art.ghost != null)
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = art.ghost;
                    r.sharedMaterials = mats;
                }
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
                c.enabled = false;
            return go.AddComponent<GhostTurtle>();
        }

        void Start()
        {
            _home = transform.position;
            _phase = Random.value * 10f;
        }

        void Update()
        {
            _rise = Mathf.MoveTowards(_rise, 1.4f, Time.deltaTime * 0.8f);
            float t = Time.time + _phase;
            transform.position = _home + new Vector3(Mathf.Sin(t * 0.4f) * 0.6f, _rise + Mathf.Sin(t * 1.3f) * 0.12f, Mathf.Cos(t * 0.33f) * 0.6f);
            transform.Rotate(0f, 12f * Time.deltaTime, 0f);
        }
    }
}
