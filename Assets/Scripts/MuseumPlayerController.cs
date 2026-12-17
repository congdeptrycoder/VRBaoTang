using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class MuseumPlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 3.5f;

    [Header("Mouse Look")]
    public Transform cameraPivot;
    public float lookSensitivity = 0.15f;
    public float minPitch = -80f;
    public float maxPitch = 80f;

    private CharacterController _controller;
    private float _pitch;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        if (cameraPivot == null)
        {
            Transform offset = transform.Find("Camera Offset");
            cameraPivot = offset != null ? offset : transform;
        }
    }

    private void Update()
    {
        HandleLook();
        HandleMove();
    }

    private void HandleLook()
    {
        Mouse mouse = Mouse.current;
        if (mouse == null || !mouse.rightButton.isPressed)
            return;

        Vector2 delta = mouse.delta.ReadValue() * lookSensitivity;

        // Xoay trái / phải theo thân người chơi (XR Origin)
        transform.Rotate(0f, delta.x, 0f, Space.World);

        // Ngẩng đầu / cúi đầu theo Camera Offset (giới hạn góc nhìn)
        if (cameraPivot != transform)
        {
            _pitch = Mathf.Clamp(_pitch - delta.y, minPitch, maxPitch);
            cameraPivot.localRotation = Quaternion.Euler(_pitch, 0f, 0f);
        }
    }

    private void HandleMove()
    {
        Keyboard kb = Keyboard.current;
        Vector2 input = Vector2.zero;
        if (kb != null)
        {
            if (kb.wKey.isPressed || kb.upArrowKey.isPressed) input.y += 1f;
            if (kb.sKey.isPressed || kb.downArrowKey.isPressed) input.y -= 1f;
            if (kb.dKey.isPressed || kb.rightArrowKey.isPressed) input.x += 1f;
            if (kb.aKey.isPressed || kb.leftArrowKey.isPressed) input.x -= 1f;
        }

        Vector3 forward = transform.forward;
        Vector3 right = transform.right;
        forward.y = 0f;
        right.y = 0f;
        forward.Normalize();
        right.Normalize();

        Vector3 move = (forward * input.y + right * input.x).normalized * moveSpeed;

        // SimpleMove tự áp dụng trọng lực, bám sàn và chặn va chạm với mọi Collider
        _controller.SimpleMove(move);
    }
}
