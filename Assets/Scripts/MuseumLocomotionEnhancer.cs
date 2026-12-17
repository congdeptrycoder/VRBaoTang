using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Gravity;
using UnityEngine.XR.Interaction.Toolkit.Locomotion.Movement;

[RequireComponent(typeof(CharacterController))]
public class MuseumLocomotionEnhancer : MonoBehaviour
{
    [Header("Player Height & Collision")]
    public float playerHeight = 1.8f;
    public float playerRadius = 0.3f;
    public float maxStepOffset = 0.25f;

    [Header("Sprint (Shift + W)")]
    public float normalMoveSpeed = 2.5f;
    public float sprintMoveSpeed = 6.0f;

    [Header("Jump (Space)")]
    public float jumpHeight = 1.2f;
    public float gravity = 15.0f;
    public float groundCheckDistance = 0.25f;

    private CharacterController _controller;
    private ContinuousMoveProvider _moveProvider;
    private GravityProvider _gravityProvider;
    private Transform _headCamera;

    private float _verticalVelocity;
    private bool _isJumping;
    private bool _gravityWasEnabled;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        _moveProvider = GetComponentInChildren<ContinuousMoveProvider>(true);
        _gravityProvider = GetComponentInChildren<GravityProvider>(true);

        Camera cam = GetComponentInChildren<Camera>(true);
        _headCamera = cam != null ? cam.transform : transform;

        if (_controller != null)
        {
            _controller.height = playerHeight;
            _controller.radius = playerRadius;
            _controller.stepOffset = maxStepOffset;
            _controller.center = new Vector3(0f, playerHeight * 0.5f, 0f);
        }

        Transform camOffset = transform.Find("Camera Offset");
        if (camOffset != null)
        {
            Vector3 p = camOffset.localPosition;
            p.y = playerHeight;
            camOffset.localPosition = p;
        }

        if (_moveProvider != null)
            normalMoveSpeed = _moveProvider.moveSpeed;
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null)
            return;

        HandleSprint(kb);
        HandleJump(kb);
    }

    private void HandleSprint(Keyboard kb)
    {
        bool shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        bool wHeld = kb.wKey.isPressed;
        bool isSprinting = shiftHeld && wHeld;

        if (_moveProvider != null)
        {
            _moveProvider.moveSpeed = isSprinting ? sprintMoveSpeed : normalMoveSpeed;
        }

        if (isSprinting && _controller != null && _controller.enabled)
        {
            Vector3 forward = _headCamera != null ? _headCamera.forward : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f)
            {
                forward.Normalize();
                _controller.Move(forward * (sprintMoveSpeed * Time.deltaTime));
            }
        }
    }

    private void HandleJump(Keyboard kb)
    {
        if (_controller == null || !_controller.enabled)
            return;

        if (!_isJumping && kb.spaceKey.wasPressedThisFrame && IsGrounded())
        {
            _isJumping = true;
            _verticalVelocity = Mathf.Sqrt(2f * gravity * jumpHeight);

            if (_gravityProvider != null)
            {
                _gravityWasEnabled = _gravityProvider.enabled;
                _gravityProvider.enabled = false;
            }
        }

        if (_isJumping)
        {
            _verticalVelocity -= gravity * Time.deltaTime;
            CollisionFlags flags = _controller.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));

            if (_verticalVelocity <= 0f && ((flags & CollisionFlags.Below) != 0 || _controller.isGrounded))
            {
                _isJumping = false;
                _verticalVelocity = 0f;

                if (_gravityProvider != null)
                    _gravityProvider.enabled = _gravityWasEnabled;
            }
        }
    }

    private bool IsGrounded()
    {
        if (_controller.isGrounded)
            return true;

        Vector3 origin = transform.position + _controller.center;
        float rayLength = (_controller.height * 0.5f) + _controller.skinWidth + groundCheckDistance;
        return Physics.Raycast(origin, Vector3.down, rayLength, ~0, QueryTriggerInteraction.Ignore);
    }
}
