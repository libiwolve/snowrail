// =============================================================================
//  PlayerWalker.cs — Walk the player character through the carriages and pick what to interact with
//  Owner: Interior3D.
//
//  WASD / arrow keys move (old Input Manager axes), E interacts.
//  Movement is in world axes, which match the fixed interior camera.
// =============================================================================
using UnityEngine;

namespace Snowrail.Interior3D
{
    [RequireComponent(typeof(CharacterController))]
    public class PlayerWalker : MonoBehaviour
    {
        [SerializeField] private Interior3DSystem _interior;
        [SerializeField, Tooltip("m/s")] private float _speed = 3.2f;
        [SerializeField, Tooltip("deg/s")] private float _turnSpeed = 720f;
        [SerializeField] private KeyCode _interactKey = KeyCode.E;

        private CharacterController _controller;
        private float _fallSpeed;

        /// <summary>Nearest interactable in range, or null. Interior3DSystem shows its prompt.</summary>
        public Interactable3D Current { get; private set; }

        private void Awake() => _controller = GetComponent<CharacterController>();

        private void Update()
        {
            var input = new Vector3(Input.GetAxisRaw("Horizontal"), 0f, Input.GetAxisRaw("Vertical"));
            Move(Vector3.ClampMagnitude(input, 1f), Time.deltaTime);

            Current = FindNearest();
            if (Current != null && Input.GetKeyDown(_interactKey) && _interior != null) _interior.Interact(Current);
        }

        /// <summary>Moves along the floor; also used by tests and future click-to-move.</summary>
        public void Move(Vector3 direction, float deltaTime)
        {
            _fallSpeed = _controller.isGrounded ? -1f : _fallSpeed + Physics.gravity.y * deltaTime;
            _controller.Move((direction * _speed + Vector3.up * _fallSpeed) * deltaTime);

            if (direction.sqrMagnitude > 0.01f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation,
                    Quaternion.LookRotation(direction), _turnSpeed * deltaTime);
        }

        /// <summary>Teleports without the CharacterController fighting the move.</summary>
        public void Warp(Vector3 position, Quaternion rotation)
        {
            _controller.enabled = false;
            transform.SetPositionAndRotation(position, rotation);
            _controller.enabled = true;
        }

        private Interactable3D FindNearest()
        {
            Interactable3D best = null;
            float bestSqr = float.MaxValue;
            Vector3 here = transform.position;
            foreach (var item in Interactable3D.All)
            {
                Vector3 offset = item.transform.position - here;
                offset.y = 0f; // furniture height shouldn't matter
                float sqr = offset.sqrMagnitude;
                if (sqr <= item.Radius * item.Radius && sqr < bestSqr) { best = item; bestSqr = sqr; }
            }
            return best;
        }
    }
}
