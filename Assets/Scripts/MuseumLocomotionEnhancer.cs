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

    [Header("Sprint (Shift + WASD / Mũi tên)")]
    public float normalMoveSpeed = 2.5f;
    public float sprintMoveSpeed = 6.0f;

    [Header("Crouch (Giữ Ctrl)")]
    public float crouchHeight = 1.05f;
    public float crouchMoveSpeed = 1.3f;
    public float crouchTransitionSpeed = 10f;

    [Header("Jump (Space)")]
    public float jumpHeight = 1.2f;
    public float gravity = 15.0f;
    public float groundCheckDistance = 0.25f;

    private CharacterController _controller;
    private ContinuousMoveProvider _moveProvider;
    private GravityProvider _gravityProvider;
    private Transform _headCamera;
    private Transform _cameraOffset;

    private float _currentHeight;
    private bool _isCrouching;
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
        _cameraOffset = transform.Find("Camera Offset");

        _currentHeight = playerHeight;

        if (_controller != null)
        {
            _controller.height = _currentHeight;
            _controller.radius = playerRadius;
            _controller.stepOffset = maxStepOffset;
            _controller.center = new Vector3(0f, _currentHeight * 0.5f, 0f);
        }

        if (_cameraOffset != null)
        {
            Vector3 p = _cameraOffset.localPosition;
            p.y = _currentHeight;
            _cameraOffset.localPosition = p;
        }

        if (_moveProvider != null)
            normalMoveSpeed = _moveProvider.moveSpeed;
    }

    private void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null)
            return;

        HandleCrouch(kb);
        HandleSprint(kb);
        HandleJump(kb);
    }

    private void HandleCrouch(Keyboard kb)
    {
        bool ctrlHeld = kb.leftCtrlKey.isPressed || kb.rightCtrlKey.isPressed;
        bool wantCrouch = ctrlHeld;

        if (!wantCrouch && _isCrouching && !CanStandUp())
            wantCrouch = true;

        _isCrouching = wantCrouch;
        float targetHeight = _isCrouching ? Mathf.Clamp(crouchHeight, 0.5f, playerHeight) : playerHeight;

        if (Mathf.Abs(_currentHeight - targetHeight) > 0.001f)
        {
            _currentHeight = Mathf.Lerp(_currentHeight, targetHeight, Time.deltaTime * crouchTransitionSpeed);
            if (Mathf.Abs(_currentHeight - targetHeight) <= 0.002f)
                _currentHeight = targetHeight;

            ApplyPlayerHeight(_currentHeight);
        }
    }

    private void ApplyPlayerHeight(float height)
    {
        if (_controller != null)
        {
            _controller.height = height;
            _controller.center = new Vector3(0f, height * 0.5f, 0f);
        }

        if (_cameraOffset != null)
        {
            Vector3 p = _cameraOffset.localPosition;
            p.y = height;
            _cameraOffset.localPosition = p;
        }
    }

    private bool CanStandUp()
    {
        if (_controller == null)
            return true;

        float extraHeight = playerHeight - _currentHeight;
        if (extraHeight <= 0.01f)
            return true;

        float radius = Mathf.Max(0.05f, _controller.radius * 0.9f);
        Vector3 headTop = transform.position + Vector3.up * (_currentHeight - radius);
        return !Physics.SphereCast(headTop, radius, Vector3.up, out _, extraHeight + 0.05f, ~0, QueryTriggerInteraction.Ignore);
    }

    private void HandleSprint(Keyboard kb)
    {
        bool shiftHeld = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;

        Vector2 moveInput = Vector2.zero;
        if (kb.wKey.isPressed || kb.upArrowKey.isPressed) moveInput.y += 1f;
        if (kb.sKey.isPressed || kb.downArrowKey.isPressed) moveInput.y -= 1f;
        if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) moveInput.x += 1f;
        if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) moveInput.x -= 1f;

        bool hasMoveInput = moveInput.sqrMagnitude > 0.0001f;
        bool isSprinting = shiftHeld && hasMoveInput && !_isCrouching;

        if (_moveProvider != null)
        {
            if (_isCrouching)
                _moveProvider.moveSpeed = crouchMoveSpeed;
            else
                _moveProvider.moveSpeed = isSprinting ? sprintMoveSpeed : normalMoveSpeed;
        }

        if (isSprinting && _controller != null && _controller.enabled)
        {
            Transform basis = _headCamera != null ? _headCamera : transform;
            Vector3 forward = basis.forward;
            Vector3 right = basis.right;
            forward.y = 0f;
            right.y = 0f;

            if (forward.sqrMagnitude > 0.0001f) forward.Normalize();
            if (right.sqrMagnitude > 0.0001f) right.Normalize();

            Vector3 moveDir = (forward * moveInput.y + right * moveInput.x);
            if (moveDir.sqrMagnitude > 0.0001f)
            {
                moveDir.Normalize();
                _controller.Move(moveDir * (sprintMoveSpeed * Time.deltaTime));
            }
        }
    }

    private void HandleJump(Keyboard kb)
    {
        if (_controller == null || !_controller.enabled)
            return;

        if (!_isJumping && !_isCrouching && kb.spaceKey.wasPressedThisFrame && IsGrounded())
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
