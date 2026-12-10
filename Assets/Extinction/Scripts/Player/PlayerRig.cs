using Extinction.Characters;
using Extinction.Core;
using Extinction.Movement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.XR;
using UnityEngine.XR;

namespace Extinction.Player
{
    /// <summary>
    /// The local player, built entirely in code by <see cref="Create"/>:
    /// <code>
    /// Player (Rigidbody, ball collider, layer Player)        &lt;- moved by the arms (VR) or WASD (PC)
    ///   Tracking Space (scaled to the creature's size)
    ///     Head (Camera, AudioListener)                      &lt;- the headset / PC eye height
    ///     Left Controller, Right Controller                 &lt;- tracked controllers (VR)
    /// Player Hands (in the world, so a planted hand stays put)
    ///   Left Hand, Right Hand (ArmHand)
    /// </code>
    /// <b>Size:</b> a real person's head and arm reach are scaled down to the creature (a turtle is small),
    /// so the world feels big. <b>VR</b> uses <see cref="ArmLocomotion"/>; <b>PC</b> (no headset: BOT MODE)
    /// uses <see cref="PcControls"/>, with the mouse buttons as the arms.
    /// </summary>
    public class PlayerRig : MonoBehaviour
    {
        public static PlayerRig Local { get; private set; }

        public Rigidbody Body { get; private set; }
        public Transform TrackingSpace { get; private set; }
        public Camera Eyes { get; private set; }
        public Transform Head => Eyes != null ? Eyes.transform : transform;
        public Transform LeftController { get; private set; }
        public Transform RightController { get; private set; }
        public ArmHand LeftHand { get; private set; }
        public ArmHand RightHand { get; private set; }
        public bool IsVr { get; private set; }
        public ArmLocomotion Arms { get; private set; }
        public PcControls Pc { get; private set; }

        /// <summary>A hand by side (0 left, 1 right).</summary>
        public ArmHand Hand(int side) => side == 0 ? LeftHand : RightHand;

        /// <summary>The visible creature the player is (driven by the head and hands).</summary>
        public CreatureAvatar Avatar { get; private set; }
        public bool IsBird => Avatar != null && Avatar.isBird;

        /// <summary>
        /// Becomes a turtle (with a shell colour) or the bird: builds the new body, sizes the player to it
        /// (turtle small, bird tall) and hides your own head and body from your eyes (shadows stay).
        /// </summary>
        public void SetCreature(bool bird, int shellColor = 0)
        {
            if (Avatar != null) Destroy(Avatar.gameObject);
            Avatar = bird ? BirdModel.Build(null) : TurtleModel.Build(null, shellColor);
            Avatar.headTarget = Eyes.transform;
            Avatar.leftHandTarget = LeftHand.transform;
            Avatar.rightHandTarget = RightHand.transform;
            Avatar.SetLocal(true);
            if (!bird) Lobby.Cosmetics.Dress(Avatar, Lobby.Cosmetics.Outfit);
            SetSize(bird ? 1.25f : 0.55f);
        }

        /// <summary>How big the creature is compared with the real player (turtle small, bird tall).</summary>
        public float Size { get; private set; } = 1f;

        /// <summary>Makes the local player at a spot, facing a direction.</summary>
        public static PlayerRig Create(Vector3 at, Quaternion facing)
        {
            var root = new GameObject("Player");
            root.layer = GameInfo.PlayerLayer;
            root.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, facing.eulerAngles.y, 0f));
            var rig = root.AddComponent<PlayerRig>();
            rig.Build();
            return rig;
        }

        void Build()
        {
            Local = this;
            IsVr = GameInfo.VrActive;

            Body = gameObject.AddComponent<Rigidbody>();
            Body.mass = 40f;
            Body.linearDamping = 0.05f;
            Body.freezeRotation = true;
            Body.interpolation = RigidbodyInterpolation.Interpolate;
            Body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var ball = gameObject.AddComponent<SphereCollider>();
            ball.radius = 0.26f;
            ball.center = new Vector3(0f, 0.26f, 0f);
            var slick = new PhysicsMaterial("Body") { dynamicFriction = 0.1f, staticFriction = 0.1f, frictionCombine = PhysicsMaterialCombine.Minimum };
            ball.sharedMaterial = slick; // the arms do the moving; the body shouldn't stick to walls

            TrackingSpace = Child("Tracking Space", transform);
            var head = Child("Head", TrackingSpace);
            Eyes = head.gameObject.AddComponent<Camera>();
            Eyes.tag = "MainCamera";
            Eyes.nearClipPlane = 0.03f;
            Eyes.farClipPlane = 250f;
            Eyes.clearFlags = CameraClearFlags.SolidColor;
            Eyes.backgroundColor = RenderSettings.fogColor; // beyond the fog is just more dark
            head.gameObject.AddComponent<AudioListener>();
            LeftController = Child("Left Controller", TrackingSpace);
            RightController = Child("Right Controller", TrackingSpace);

            var hands = new GameObject("Player Hands").transform;
            LeftHand = MakeHand(hands, "Left Hand", XRNode.LeftHand);
            RightHand = MakeHand(hands, "Right Hand", XRNode.RightHand);
            foreach (var h in new[] { LeftHand, RightHand }) h.Touched += Slap;

            if (IsVr)
            {
                Track(head, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation");
                Track(LeftController, "<XRController>{LeftHand}/devicePosition", "<XRController>{LeftHand}/deviceRotation");
                Track(RightController, "<XRController>{RightHand}/devicePosition", "<XRController>{RightHand}/deviceRotation");
                Arms = gameObject.AddComponent<ArmLocomotion>();
                Arms.left = LeftHand;
                Arms.right = RightHand;
                Arms.trackingSpace = TrackingSpace;
                Arms.leftController = LeftController;
                Arms.rightController = RightController;
            }
            else
            {
                Pc = gameObject.AddComponent<PcControls>();
                Pc.rig = this;
            }
            SetCreature(false); // a turtle until the round says otherwise
            LeftHand.Target = LeftHand.transform.position = transform.position + Vector3.up * 0.4f;
            RightHand.Target = RightHand.transform.position = transform.position + Vector3.up * 0.4f;
        }

        /// <summary>
        /// Scales the player: the tracking space shrinks (VR: your real height and reach map onto the creature)
        /// and the PC eye height follows. Turtle about 0.55, the bird about 1.2.
        /// </summary>
        public void SetSize(float size)
        {
            Size = size;
            TrackingSpace.localScale = Vector3.one * size;
            if (Pc != null) Pc.SetEyeHeight(1.45f * size);
            foreach (var h in new[] { LeftHand, RightHand }) if (h != null) h.radius = 0.12f * size;
        }

        /// <summary>
        /// Lets the player move themselves, or not (falling down a drop shaft, being carried, cut-scenes).
        /// Off: hands follow but never grip, and the PC keys don't walk.
        /// </summary>
        public void SetControl(bool on)
        {
            if (Arms != null) Arms.Pushing = on;
            if (Pc != null) Pc.Walking = on;
            LeftHand.CanPlant = on;
            RightHand.CanPlant = on;
        }

        /// <summary>Puts the player somewhere at once (respawn, round start, leaving the lobby).</summary>
        public void Teleport(Vector3 at, float yaw)
        {
            Body.position = at;
            Body.linearVelocity = Vector3.zero;
            transform.SetPositionAndRotation(at, Quaternion.Euler(0f, yaw, 0f));
            if (Pc != null) Pc.SetYaw(yaw);
            foreach (var h in new[] { LeftHand, RightHand })
            {
                h.Target = at + Vector3.up * 0.5f * Size;
                h.Snap();
            }
        }

        float _nextSlap;

        /// <summary>A hand meets something: a soft thud, a little dust, a tap in that controller.</summary>
        void Slap(ArmHand hand, Vector3 at, Collider what)
        {
            if (Time.time < _nextSlap) return;
            _nextSlap = Time.time + 0.1f; // running on your hands shouldn't spam it
            Audio.Sfx.Play(Audio.Sfx.Thud, at, 0.35f);
            if (what != null && what.GetComponentInParent<Game.Severed>() == null) Dust(at);
            var dev = UnityEngine.XR.InputDevices.GetDeviceAtXRNode(hand.node);
            if (dev.isValid) dev.SendHapticImpulse(0u, 0.25f, 0.035f);
        }

        static void Dust(Vector3 at)
        {
            var go = new GameObject("Dust");
            go.transform.position = at;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f; main.loop = false; main.startLifetime = 0.6f; main.startSpeed = 0.6f; main.startSize = 0.05f;
            main.startColor = new Color(0.45f, 0.4f, 0.34f, 0.7f); main.gravityModifier = -0.05f;
            var em = ps.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 6) });
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = new Material(Shader.Find("Sprites/Default"));
            ps.Play();
            Destroy(go, 1f);
        }

        static Transform Child(string name, Transform parent)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.gameObject.layer = GameInfo.PlayerLayer;
            return t;
        }

        static ArmHand MakeHand(Transform parent, string name, XRNode node)
        {
            var t = Child(name, parent);
            var hand = t.gameObject.AddComponent<ArmHand>();
            hand.node = node;
            return hand;
        }

        /// <summary>Drives a transform from a headset or controller pose (Input System bindings).</summary>
        static void Track(Transform t, string position, string rotation)
        {
            var driver = t.gameObject.AddComponent<TrackedPoseDriver>();
            driver.positionInput = new InputActionProperty(new InputAction(t.name + " Position", InputActionType.Value, position, expectedControlType: "Vector3"));
            driver.rotationInput = new InputActionProperty(new InputAction(t.name + " Rotation", InputActionType.Value, rotation, expectedControlType: "Quaternion"));
            driver.positionInput.action.Enable();
            driver.rotationInput.action.Enable();
        }

        void OnDestroy()
        {
            if (Local == this) Local = null;
            if (Avatar != null) Destroy(Avatar.gameObject);
        }
    }
}
