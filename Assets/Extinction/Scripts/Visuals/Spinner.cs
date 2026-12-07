using UnityEngine;

namespace Extinction.Visuals
{
    /// <summary>Spins something round its own axis (the propeller on the propeller cap).</summary>
    public class Spinner : MonoBehaviour
    {
        public Vector3 axis = Vector3.up;
        public float degreesPerSecond = 540f;

        void Update() => transform.Rotate(axis, degreesPerSecond * Time.deltaTime, Space.Self);
    }
}
