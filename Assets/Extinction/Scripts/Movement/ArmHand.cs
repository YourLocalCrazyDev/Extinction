using Extinction.Core;
using UnityEngine;
using UnityEngine.XR;

namespace Extinction.Movement
{
    /// <summary>
    /// One of the player's hands (a turtle's flipper, the bird's talon hand). It chases where the controller
    /// (or, in PC mode, the mouse arm) wants it, but it can't go through the world: it sweeps a small sphere
    /// along the way and stops on whatever it hits. A hand stopped on a surface is <see cref="Planted"/>
    /// there until it's pulled back off the surface; <see cref="ArmLocomotion"/> pushes the body against
    /// planted hands, which is how you move: no joystick, you walk and climb with your arms.
    /// </summary>
    public class ArmHand : MonoBehaviour
    {
        public XRNode node = XRNode.LeftHand;
        [Tooltip("The hand's size: how close it gets to a surface before it touches.")]
        public float radius = 0.07f;
        [Tooltip("How far (m) the controller must pull back off a surface before a planted hand lets go.")]
        public float release = 0.035f;

        /// <summary>Where the controller (or PC arm) wants the hand to be, in world space. Set every step.</summary>
        public Vector3 Target { get; set; }
        /// <summary>Is the hand pressed against a surface right now?</summary>
        public bool Planted { get; private set; }
        /// <summary>The surface point and its outward direction, while planted.</summary>
        public Vector3 PlantPoint { get; private set; }
        public Vector3 PlantNormal { get; private set; }
        /// <summary>When the hand last touched down (Time.time): used for grip strength and sounds.</summary>
        public float PlantedAt { get; private set; }
        /// <summary>Off: the hand never plants (a lost limb, or while holding something).</summary>
        public bool CanPlant { get; set; } = true;

        /// <summary>Fired when the hand touches down: the point and the surface collider.</summary>
        public event System.Action<ArmHand, Vector3, Collider> Touched;

        /// <summary>
        /// Moves the hand one physics step towards <see cref="Target"/>. Call from FixedUpdate (ArmLocomotion does).
        /// </summary>
        public void Step()
        {
            Vector3 from = transform.position;
            if (Planted)
            {
                // Let go when the controller pulls back out of the surface (or very far away from it).
                float off = Vector3.Dot(Target - PlantPoint, PlantNormal);
                if (!CanPlant || off > release || (Target - PlantPoint).sqrMagnitude > 0.6f * 0.6f) Planted = false;
                else { transform.position = PlantPoint; return; }
            }

            Vector3 move = Target - from;
            float dist = move.magnitude;
            if (CanPlant && dist > 1e-5f &&
                Physics.SphereCast(from, radius, move / dist, out var hit, dist, GameInfo.SolidMask, QueryTriggerInteraction.Ignore))
            {
                PlantPoint = from + move / dist * hit.distance;
                PlantNormal = hit.normal;
                Planted = true;
                PlantedAt = Time.time;
                transform.position = PlantPoint;
                Touched?.Invoke(this, hit.point, hit.collider);
                return;
            }
            transform.position = Target;
        }

        /// <summary>Moves a planted hand's grip point along the surface (slipping down a wall).</summary>
        public void Slide(Vector3 by)
        {
            if (!Planted) return;
            PlantPoint += Vector3.ProjectOnPlane(by, PlantNormal);
            transform.position = PlantPoint;
        }

        /// <summary>Puts the hand straight at its target (respawns, teleports), not planted.</summary>
        public void Snap()
        {
            Planted = false;
            transform.position = Target;
        }

        /// <summary>
        /// How far the body must move so the controller lands back on the planted point. Zero when not planted.
        /// </summary>
        public Vector3 Pull => Planted ? PlantPoint - Target : Vector3.zero;
    }
}
