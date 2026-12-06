using Extinction.Characters;
using UnityEngine;

namespace Extinction.Game
{
    /// <summary>
    /// Simple procedural animation for AI creatures (no tracked head or hands): the body bobs with
    /// each step, the arms swing, the head looks ahead. Bigger, jerkier hops for the bird.
    /// </summary>
    [RequireComponent(typeof(TurtleAvatar))]
    public class CreatureMotion : MonoBehaviour
    {
        public float bobHeight = 0.05f;
        public float stepRate = 9f;
        public float armSwing = 0.12f;
        [Tooltip("Bird: long arms raised and flapping when moving fast.")]
        public bool flap;

        TurtleAvatar _avatar;
        Vector3 _bodyRest, _headRest, _leftRest, _rightRest;
        Quaternion _leftRot, _rightRot;
        Vector3 _lastPos;
        float _phase, _speed;

        void Awake()
        {
            _avatar = GetComponent<TurtleAvatar>();
            if (_avatar.body != null) _bodyRest = _avatar.body.localPosition;
            if (_avatar.head != null) _headRest = _avatar.head.localPosition;
            if (_avatar.leftFlipper != null) { _leftRest = _avatar.leftFlipper.localPosition; _leftRot = _avatar.leftFlipper.localRotation; }
            if (_avatar.rightFlipper != null) { _rightRest = _avatar.rightFlipper.localPosition; _rightRot = _avatar.rightFlipper.localRotation; }
            _lastPos = transform.position;
        }

        void Update()
        {
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            Vector3 delta = transform.position - _lastPos;
            _lastPos = transform.position;
            float speed = new Vector2(delta.x, delta.z).magnitude / dt;
            _speed = Mathf.Lerp(_speed, speed, 1f - Mathf.Exp(-dt * 8f));
            float move = Mathf.Clamp01(_speed / 2.5f);
            _phase += dt * stepRate * (0.4f + move);

            float bob = Mathf.Abs(Mathf.Sin(_phase)) * bobHeight * move;
            if (_avatar.body != null) _avatar.body.localPosition = _bodyRest + Vector3.up * bob;
            if (_avatar.head != null)
                _avatar.head.localPosition = _headRest + Vector3.up * (bob * 1.2f + Mathf.Sin(Time.time * 1.7f) * 0.01f);

            float swing = Mathf.Sin(_phase) * armSwing * move;
            if (flap)
            {
                float f = Mathf.Sin(_phase * 1.6f) * 0.35f * move;
                Swing(_avatar.leftFlipper, _leftRest + new Vector3(0f, f + 0.1f * move, swing), _leftRot);
                Swing(_avatar.rightFlipper, _rightRest + new Vector3(0f, f + 0.1f * move, -swing), _rightRot);
            }
            else
            {
                Swing(_avatar.leftFlipper, _leftRest + new Vector3(0f, Mathf.Abs(swing) * 0.3f, swing), _leftRot);
                Swing(_avatar.rightFlipper, _rightRest + new Vector3(0f, Mathf.Abs(swing) * 0.3f, -swing), _rightRot);
            }
        }

        static void Swing(Transform t, Vector3 pos, Quaternion rot)
        {
            if (t == null) return;
            t.localPosition = pos;
            t.localRotation = rot;
        }
    }
}
