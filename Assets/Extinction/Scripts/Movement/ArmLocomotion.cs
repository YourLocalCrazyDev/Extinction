using UnityEngine;

namespace Extinction.Movement
{
    /// <summary>
    /// Moving with your arms (VR). Each physics step:
    /// <list type="number">
    /// <item>Each hand chases its controller but stops on surfaces (<see cref="ArmHand"/>).</item>
    /// <item>For every planted hand, the body must move by however far the controller has slid past the
    /// planted point (push the ground down and back and you go up and forward). With both hands planted,
    /// the average.</item>
    /// <item>That move becomes the body's velocity, so when you let go you keep it: flings and leaps.
    /// Speed is capped at <see cref="maxSpeed"/>; with no hand planted, gravity takes over.</item>
    /// </list>
    /// The body is a Rigidbody with a ball collider, so it rolls over bumps and can't go through walls.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class ArmLocomotion : MonoBehaviour
    {
        public ArmHand left, right;
        [Tooltip("Where the controllers are tracked: the rig's tracking space (child of this body).")]
        public Transform trackingSpace;
        [Tooltip("The tracked controller poses (children of the tracking space).")]
        public Transform leftController, rightController;

        [Header("Feel")]
        [Tooltip("Fastest the body can go from pushing (m/s).")]
        public float maxSpeed = 7.5f;
        [Tooltip("How much of the push turns into speed (1 = exactly the hand's motion).")]
        public float pushGain = 1.15f;
        [Tooltip("Walls are a little slippery: a planted hand on a steep surface slides down this fast (m/s) after a short grip.")]
        public float wallSlide = 0.35f;
        [Tooltip("A fresh grip on a wall holds this long (s) before it starts to slide, so climbing works.")]
        public float wallGrip = 0.4f;

        /// <summary>Scales pushing (slower while carrying an egg, stunned, ...). 1 = normal.</summary>
        public float SpeedScale { get; set; } = 1f;
        /// <summary>Off: hands still follow, but the body isn't moved (held by someone, spectating).</summary>
        public bool Pushing { get; set; } = true;

        Rigidbody _body;

        void Awake()
        {
            _body = GetComponent<Rigidbody>();
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            _body.freezeRotation = true;
        }

        void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            if (left != null && leftController != null) left.Target = leftController.position;
            if (right != null && rightController != null) right.Target = rightController.position;
            left?.Step();
            right?.Step();

            Vector3 pull = Vector3.zero;
            int planted = 0;
            foreach (var h in new[] { left, right })
            {
                if (h == null || !h.Planted) continue;
                pull += h.Pull;
                planted++;
                // Slide down steep walls a little after the first moment of grip.
                if (Vector3.Dot(h.PlantNormal, Vector3.up) < 0.5f && Time.time - h.PlantedAt > wallGrip)
                    h.Slide(Vector3.down * wallSlide * dt);
            }
            if (!Pushing || planted == 0) return; // free: momentum and gravity

            pull /= planted;
            Vector3 v = pull / dt * pushGain * SpeedScale;
            if (v.magnitude > maxSpeed) v = v.normalized * maxSpeed;
            // Gravity still pulls a little while pushing on the ground, so you can't float on one hand.
            _body.linearVelocity = Vector3.Lerp(_body.linearVelocity, v, 0.85f);
        }
    }
}
