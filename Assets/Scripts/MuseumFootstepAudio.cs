using UnityEngine;
using UnityEngine.InputSystem;

[RequireComponent(typeof(CharacterController))]
public class MuseumFootstepAudio : MonoBehaviour
{
    [Header("Âm thanh bước chân")]
    public AudioSource footstepSource;
    public AudioClip[] footstepClips;

    [Header("Tốc độ & Âm lượng")]
    [Range(0f, 1f)] public float walkVolume = 0.85f;
    [Range(0f, 1f)] public float runVolume = 1.0f;
    [Tooltip("Tốc độ phát khi đi bình thường (W A S D)")]
    public float walkPitch = 1.0f;
    [Tooltip("Tốc độ phát khi chạy nhanh (Shift + W A S D)")]
    public float runPitch = 1.5f;

    [Header("Kiểm tra chạm đất")]
    public float groundCheckDistance = 0.25f;

    private CharacterController _controller;
    private Transform _headCam;

    private void Awake()
    {
        _controller = GetComponent<CharacterController>();
        Camera cam = GetComponentInChildren<Camera>(true);
        _headCam = cam != null ? cam.transform : transform;

        if (footstepSource == null)
        {
            footstepSource = gameObject.AddComponent<AudioSource>();
            footstepSource.playOnAwake = false;
            footstepSource.loop = false;
            footstepSource.spatialBlend = 0f;
        }
        else
        {
            footstepSource.playOnAwake = false;
            footstepSource.loop = false;
        }
    }

    private void Update()
    {
        if (footstepClips == null || footstepClips.Length == 0 || footstepSource == null)
            return;

        Keyboard kb = Keyboard.current;
        if (kb == null)
            return;

        bool anyJustPressed =
            kb.wKey.wasPressedThisFrame || kb.aKey.wasPressedThisFrame ||
            kb.sKey.wasPressedThisFrame || kb.dKey.wasPressedThisFrame;

        bool anyHeld =
            kb.wKey.isPressed || kb.aKey.isPressed ||
            kb.sKey.isPressed || kb.dKey.isPressed;

        if (!anyJustPressed && !anyHeld)
            return;

        if (!IsGrounded())
            return;

        bool isSprinting = kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed;
        footstepSource.pitch = isSprinting ? runPitch : walkPitch;
        footstepSource.volume = isSprinting ? runVolume : walkVolume;

        // Phát khi chưa có tiếng nào đang chạy (không bao giờ đè lên nhau)
        if (!footstepSource.isPlaying)
        {
            PlayStep();
        }
    }

    private void PlayStep()
    {
        AudioClip clip = footstepClips[Random.Range(0, footstepClips.Length)];
        if (clip == null) return;

        footstepSource.clip = clip;
        footstepSource.Play();
    }

    private bool IsGrounded()
    {
        if (_controller != null && _controller.isGrounded)
            return true;

        Vector3 basePos = _headCam != null ? _headCam.position : transform.position;
        Vector3 origin = new Vector3(basePos.x, transform.position.y, basePos.z) + (_controller != null ? _controller.center : Vector3.up * 0.9f);
        float rayLength = (_controller != null ? (_controller.height * 0.5f + _controller.skinWidth) : 0.9f) + groundCheckDistance;
        return Physics.Raycast(origin, Vector3.down, rayLength, ~0, QueryTriggerInteraction.Ignore);
    }
}
