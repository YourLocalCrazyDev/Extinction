using Extinction.Audio;
using Extinction.World;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// An Egg Steal egg. It sits in its nest until a turtle touches it (a hand, or a bot walking into it); then
    /// it's carried on the turtle's back (and slows them down). Caught carriers drop it where they fall; an egg
    /// left on the ground rolls itself back to its nest after a while. Brought to the home burrow, it's delivered.
    /// </summary>
    public class StealEgg : MonoBehaviour
    {
        public enum State { InNest, Carried, Dropped, Delivered }

        public Vector3 nest;
        public State Now { get; private set; } = State.InNest;
        public Creature Carrier { get; private set; }
        float _droppedAt;

        /// <summary>How much slower a carrier moves.</summary>
        public const float CarrySlow = 0.75f;

        public static StealEgg Make(Transform parent, Vector3 nest, int seed)
        {
            var egg = Props.Egg(parent, nest + Vector3.up * 0.1f, 0.42f, seed);
            var mat = Look.Glow(new Color(0.75f, 0.68f, 0.45f) * 0.35f); // a faint glow so it can be found in the dark
            egg.GetComponent<MeshRenderer>().sharedMaterial = mat;
            Object.Destroy(egg.GetComponent<Collider>());
            var e = egg.AddComponent<StealEgg>();
            e.nest = nest;
            return e;
        }

        public bool TryPick(Creature c)
        {
            if (Now == State.Carried || Now == State.Delivered || c == null || c.role != Role.Turtle || c.Caught || c.Carrying != null) return false;
            Now = State.Carried;
            Carrier = c;
            c.Carrying = this;
            Sfx.Play(Sfx.Pop, transform.position, 0.6f, 1.4f);
            return true;
        }

        public void Drop()
        {
            if (Now != State.Carried) return;
            if (Carrier != null) Carrier.Carrying = null;
            Carrier = null;
            Now = State.Dropped;
            _droppedAt = Time.time;
            transform.position = IslandWorld.Ground(transform.position.x, transform.position.z, 0.05f);
        }

        public void Deliver()
        {
            if (Carrier != null) Carrier.Carrying = null;
            Carrier = null;
            Now = State.Delivered;
            gameObject.SetActive(false);
        }

        void Update()
        {
            switch (Now)
            {
                case State.Carried:
                    if (Carrier == null || Carrier.Caught) { Drop(); break; }
                    // On the carrier's back, bobbing a little.
                    var a = Carrier.avatar;
                    var back = a != null ? a.body.position - a.body.forward * 0.25f + Vector3.up * 0.3f : Carrier.Position + Vector3.up;
                    transform.position = back + Vector3.up * Mathf.Sin(Time.time * 8f) * 0.02f;
                    break;
                case State.Dropped:
                    if (Time.time - _droppedAt > 12f) { transform.position = nest + Vector3.up * 0.1f; Now = State.InNest; } // back home
                    break;
            }
        }
    }
}
