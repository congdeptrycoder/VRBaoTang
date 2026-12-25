using GaussianSplatting.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(XRGrabInteractable))]
public class RongThapPartInteractable : MonoBehaviour
{
    [Header("Nhận diện bộ phận")]
    public string partDisplayName = "Mái nhà Rông";
    [Tooltip("Bật cho bộ phận có hiệu ứng vật cứng rơi xuống bàn - bật ra - rơi xuống sàn (mai & than)")]
    public bool isRoofWithBouncePhysics = false;
    public bool enableTableBounce = true;
    public RongThapAssemblyController controller;
    public GaussianSplatRenderer splatRenderer;
    public Collider PartCollider;

    [Header("Tương tác Desktop (Chuột & Bàn phím)")]
    public float maxInteractDistance = 12f;
    public float minGrabDistance = 0.7f;
    public float maxGrabDistance = 6.5f;
    public float scrollZoomSpeed = 0.35f;
    public float dragFollowSmooth = 20f;
    public float rotateKeySpeed = 90f;
    public float shiftRotateSensitivity = 0.35f;
    public float dragStartPixels = 6f;
    public float tapMaxDuration = 0.28f;
    public float floorClampY = 0.0f;

    [Header("Hiệu ứng vật cứng khi thả (rơi xuống bàn -> bật ra -> rơi xuống sàn)")]
    public float partMass = 1.6f;
    public float maxReleaseSpeed = 4.5f;
    public float tableBounceHeightBoost = 1.65f;
    public float tableBounceOutwardSpeed = 1.85f;
    public float tableBounceSpinSpeed = 3.2f;
    public float minTableHitSpeedForBounce = 0.6f;

    [Header("Lực hút nhẹ đặt lại vị trí cũ (Magnetic Snap)")]
    public bool enableMagnetSnap = true;
    [Tooltip("Bán kính bắt đầu hút nhẹ khi người dùng đưa bộ phận lại gần vị trí gốc")]
    public float magnetPullRadius = 0.56f;
    [Tooltip("Bán kính tự động hút khớp hoàn toàn khi thả tay")]
    public float magnetReleaseRadius = 0.48f;
    [Range(0.05f, 1f)]
    public float magnetPullStrength = 0.55f;
    public float magnetSnapDuration = 0.22f;

    [Header("Phản hồi thị giác")]
    public bool showBoundsOutline = true;
    public Color hoverOutlineColor = new Color(0.95f, 0.78f, 0.36f, 0.78f);
    public Color grabOutlineColor = new Color(1.0f, 0.89f, 0.56f, 0.98f);
    public Color magnetOutlineColor = new Color(0.38f, 0.96f, 0.84f, 0.98f);
    public float outlineWidth = 0.008f;
    public float touchPulseScale = 1.05f;
    public float touchPulseDuration = 0.2f;

    [Header("Gợi ý khi trỏ vào (World-Space UI)")]
    public bool showHoverHint = true;
    public Font uiFont;
    public float hintWorldScale = 0.0010f;

    [Header("An toàn")]
    public float resetIfBelowY = -2.0f;

    public Rigidbody PartRigidbody { get; private set; }
    public XRGrabInteractable GrabInteractable { get; private set; }
    public bool IsHovered => _isXRHovered || _isDesktopHovered;
    public bool IsGrabbed => _isXRGrabbed || _isDesktopGrabbed;
    public bool IsPhysicsReleased => _isPhysicsReleased;
    public bool IsInMagnetZone => _inMagnetZone;

    private Camera _mainCam;
    private Vector3 _homeWorldPos;
    private Quaternion _homeWorldRot;
    private Vector3 _homeLocalScale;
    private bool _homeCached;

    private float _baseOpacity = 1f;
    private bool _isXRHovered;
    private bool _isXRGrabbed;
    private bool _isDesktopHovered;
    private bool _isPointerDown;
    private bool _isDesktopGrabbed;
    private bool _isPhysicsReleased;
    private bool _resetting;
    private bool _inMagnetZone;
    private bool _awaitingTableBounce;
    private int _tableBounceCount;

    private float _pointerDownTime;
    private Vector2 _pointerDownScreenPos;
    private Vector2 _lastMouseScreenPos;
    private float _grabDistance;
    private Vector3 _grabWorldOffset;
    private Quaternion _desktopGrabTargetRot;

    private Vector3 _lastFramePos;
    private Vector3 _smoothedVelocity;
    private Quaternion _lastTransformRot;
    private Vector3 _lastTransformPos;

    private float _touchPulseTimer;
    private float _resetTimer;
    private float _resetDuration = 0.35f;
    private Vector3 _resetStartPos;
    private Quaternion _resetStartRot;

    private GameObject _outlineRoot;
    private LineRenderer[] _edgeLines;
    private Material _outlineMaterial;
    private GameObject _hintRoot;
    private Text _hintLabel;

    private void Awake()
    {
        PartRigidbody = GetComponent<Rigidbody>();
        GrabInteractable = GetComponent<XRGrabInteractable>();
        if (PartCollider == null)
            PartCollider = GetComponent<Collider>();
        if (splatRenderer == null)
            splatRenderer = GetComponentInChildren<GaussianSplatRenderer>(true);
        if (controller == null)
            controller = GetComponentInParent<RongThapAssemblyController>();

        if (!_homeCached)
            SetHomePose(transform.position, transform.rotation);

        _lastFramePos = transform.position;
        _lastTransformPos = transform.position;
        _lastTransformRot = transform.rotation;

        ConfigurePhysics(isDynamic: false);
        ConfigureXRGrab();
    }

    private void Start()
    {
        BuildBoundsOutline();
        if (showHoverHint)
            BuildHoverHint();
    }

    private void OnEnable()
    {
        if (GrabInteractable != null)
        {
            GrabInteractable.hoverEntered.AddListener(OnXRHoverEntered);
            GrabInteractable.hoverExited.AddListener(OnXRHoverExited);
            GrabInteractable.selectEntered.AddListener(OnXRSelectEntered);
            GrabInteractable.selectExited.AddListener(OnXRSelectExited);
            GrabInteractable.activated.AddListener(OnXRActivated);
        }
    }

    private void OnDisable()
    {
        if (GrabInteractable != null)
        {
            GrabInteractable.hoverEntered.RemoveListener(OnXRHoverEntered);
            GrabInteractable.hoverExited.RemoveListener(OnXRHoverExited);
            GrabInteractable.selectEntered.RemoveListener(OnXRSelectEntered);
            GrabInteractable.selectExited.RemoveListener(OnXRSelectExited);
            GrabInteractable.activated.RemoveListener(OnXRActivated);
        }

        if (_hintRoot != null) _hintRoot.SetActive(false);
        if (_outlineRoot != null) _outlineRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_hintRoot != null) Destroy(_hintRoot);
        if (_outlineRoot != null) Destroy(_outlineRoot);
        if (_outlineMaterial != null) Destroy(_outlineMaterial);
    }

    public void SetHomePose(Vector3 worldPos, Quaternion worldRot)
    {
        _homeWorldPos = worldPos;
        _homeWorldRot = worldRot;
        _homeLocalScale = transform.localScale;
        _homeCached = true;
    }

    public void SetBaseOpacity(float opacity)
    {
        _baseOpacity = opacity;
        if (splatRenderer != null)
        {
            splatRenderer.m_OpacityScale = opacity;
            splatRenderer.InvalidateTemporalHistory();
        }
    }

    private void ConfigurePhysics(bool isDynamic)
    {
        if (PartRigidbody == null)
            return;

        PartRigidbody.mass = partMass;
        PartRigidbody.linearDamping = isRoofWithBouncePhysics ? 0.08f : 0.14f;
        PartRigidbody.angularDamping = isRoofWithBouncePhysics ? 0.25f : 0.35f;
        PartRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        PartRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        if (!isDynamic && !PartRigidbody.isKinematic)
        {
            PartRigidbody.linearVelocity = Vector3.zero;
            PartRigidbody.angularVelocity = Vector3.zero;
        }

        PartRigidbody.isKinematic = !isDynamic;
        PartRigidbody.useGravity = isDynamic;
    }

    private void ConfigureXRGrab()
    {
        if (GrabInteractable == null)
            return;

        if (PartCollider != null && !GrabInteractable.colliders.Contains(PartCollider))
            GrabInteractable.colliders.Add(PartCollider);

        GrabInteractable.useDynamicAttach = true;
        GrabInteractable.matchAttachPosition = true;
        GrabInteractable.matchAttachRotation = true;
        GrabInteractable.trackPosition = true;
        GrabInteractable.trackRotation = true;
        GrabInteractable.trackScale = true;
        GrabInteractable.smoothPosition = true;
        GrabInteractable.smoothPositionAmount = 14f;
        GrabInteractable.smoothRotation = true;
        GrabInteractable.smoothRotationAmount = 14f;
        // VelocityTracking: giúp PhysX chặn va chạm với bàn, tường, sàn khi cầm trên VR
        GrabInteractable.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        GrabInteractable.velocityDamping = 1f;
        GrabInteractable.velocityScale = 1f;
        GrabInteractable.angularVelocityDamping = 1f;
        GrabInteractable.angularVelocityScale = 1f;
        GrabInteractable.selectMode = InteractableSelectMode.Multiple;
        GrabInteractable.throwOnDetach = true;
        GrabInteractable.forceGravityOnDetach = true;
    }

    private void Update()
    {
        if (_mainCam == null)
            _mainCam = Camera.main;

        if (Time.deltaTime > 0.0001f)
        {
            Vector3 instVel = (transform.position - _lastFramePos) / Time.deltaTime;
            _smoothedVelocity = Vector3.Lerp(_smoothedVelocity, instVel, 1f - Mathf.Exp(-14f * Time.deltaTime));
        }
        _lastFramePos = transform.position;

        UpdateResetAnimation();

        if (_isXRGrabbed)
        {
            if (_isDesktopGrabbed || _isPointerDown)
                CancelDesktopGrab();

            // Cập nhật trạng thái vùng hút nam châm khi cầm VR
            _inMagnetZone = CanUseMagnetNow() && Vector3.Distance(transform.position, _homeWorldPos) <= magnetPullRadius;
        }
        else
        {
            HandleDesktopInteraction();
        }

        UpdateVisualFeedback();
        UpdateBoundsOutline();
        UpdateHoverHint();
        CheckOutOfBounds();
        SyncTemporalHistoryIfMoved();
    }

    private bool CanUseMagnetNow()
    {
        if (!enableMagnetSnap || !_homeCached)
            return false;

        return controller == null || controller.CanMagnetSnap(this);
    }

    private void HandleDesktopInteraction()
    {
        if (_mainCam == null)
            return;

        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        Vector2 mousePos = mouse.position.ReadValue();
        bool overUI = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();
        bool rightMouseHeld = mouse.rightButton.isPressed;

        if (!_isDesktopGrabbed && !_isPointerDown)
        {
            _inMagnetZone = false;

            if (overUI || rightMouseHeld)
            {
                _isDesktopHovered = false;
                return;
            }

            Ray ray = _mainCam.ScreenPointToRay(mousePos);
            _isDesktopHovered = RaycastHitsThisPart(ray, out RaycastHit hit);

            if (_isDesktopHovered && mouse.leftButton.wasPressedThisFrame)
            {
                _isPointerDown = true;
                _pointerDownTime = Time.time;
                _pointerDownScreenPos = mousePos;
                _lastMouseScreenPos = mousePos;
                _resetting = false;
                _grabDistance = Mathf.Clamp(hit.distance, minGrabDistance, maxGrabDistance);
                _grabWorldOffset = transform.position - hit.point;
                _desktopGrabTargetRot = transform.rotation;
            }
            return;
        }

        if (_isPointerDown && !_isDesktopGrabbed)
        {
            if (mouse.leftButton.isPressed)
            {
                float moved = Vector2.Distance(mousePos, _pointerDownScreenPos);
                float held = Time.time - _pointerDownTime;
                if (moved >= dragStartPixels || held >= tapMaxDuration)
                {
                    BeginDesktopGrab(mousePos);
                }
            }
            else
            {
                _isPointerDown = false;
                TriggerTouchPulse();
                controller?.ToggleInfoPanel();
            }
            return;
        }

        if (_isDesktopGrabbed)
        {
            if (!mouse.leftButton.isPressed)
            {
                EndDesktopGrab();
                return;
            }

            UpdateDesktopGrab(mouse, mousePos);
        }
    }

    private void BeginDesktopGrab(Vector2 mousePos)
    {
        _isDesktopGrabbed = true;
        _isPhysicsReleased = false;
        _inMagnetZone = false;
        _awaitingTableBounce = false;
        _tableBounceCount = 0;
        _lastMouseScreenPos = mousePos;
        _desktopGrabTargetRot = transform.rotation;
        _smoothedVelocity = Vector3.zero;

        ConfigurePhysics(isDynamic: false);
        controller?.NotifyPartGrabStarted(this);
        TriggerTouchPulse();
    }

    private void UpdateDesktopGrab(Mouse mouse, Vector2 mousePos)
    {
        Keyboard kb = Keyboard.current;
        Vector2 delta = mousePos - _lastMouseScreenPos;
        _lastMouseScreenPos = mousePos;

        float scrollY = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scrollY) > 0.01f)
        {
            float normalizedScroll = Mathf.Clamp(scrollY / 120f, -2f, 2f);
            _grabDistance = Mathf.Clamp(_grabDistance + normalizedScroll * scrollZoomSpeed, minGrabDistance, maxGrabDistance);
        }

        if (kb != null)
        {
            float yawInput = 0f;
            if (kb.qKey.isPressed) yawInput += 1f;
            if (kb.eKey.isPressed) yawInput -= 1f;
            if (Mathf.Abs(yawInput) > 0.01f)
            {
                _desktopGrabTargetRot = Quaternion.AngleAxis(yawInput * rotateKeySpeed * Time.deltaTime, Vector3.up) * _desktopGrabTargetRot;
            }
        }

        bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        Vector3 desiredPos = transform.position;
        Quaternion desiredRot = _desktopGrabTargetRot;

        if (shiftHeld)
        {
            Quaternion yawRot = Quaternion.AngleAxis(-delta.x * shiftRotateSensitivity, Vector3.up);
            Quaternion pitchRot = Quaternion.AngleAxis(delta.y * shiftRotateSensitivity, _mainCam.transform.right);
            _desktopGrabTargetRot = yawRot * pitchRot * _desktopGrabTargetRot;
            desiredRot = _desktopGrabTargetRot;
        }
        else
        {
            Ray ray = _mainCam.ScreenPointToRay(mousePos);
            desiredPos = ray.GetPoint(_grabDistance) + _grabWorldOffset;
        }

        // Lực hút nhẹ về vị trí cũ (CHỈ kích hoạt cho mái khi thân đang nằm đúng trên bàn!)
        _inMagnetZone = false;
        Collider ignoreCol = null;
        if (CanUseMagnetNow())
        {
            float distToHome = Vector3.Distance(desiredPos, _homeWorldPos);
            if (distToHome <= magnetPullRadius)
            {
                _inMagnetZone = true;
                float proximity = 1f - Mathf.Clamp01(distToHome / Mathf.Max(0.01f, magnetPullRadius));
                float pullFactor = Mathf.SmoothStep(0f, 1f, proximity) * magnetPullStrength;
                desiredPos = Vector3.Lerp(desiredPos, _homeWorldPos, pullFactor);
                desiredRot = Quaternion.Slerp(desiredRot, _homeWorldRot, pullFactor * 0.85f);
                ignoreCol = controller != null ? controller.GetSnapIgnoreCollider(this) : null;
            }
        }

        float t = 1f - Mathf.Exp(-dragFollowSmooth * Time.deltaTime);
        Vector3 nextPos = Vector3.Lerp(transform.position, desiredPos, t);
        Quaternion nextRot = Quaternion.Slerp(transform.rotation, desiredRot, t);

        // Ngăn tuyệt đối xuyên qua bàn (Model_*, Model_Top_*), tường (Wall*, Entrance_*), sàn (Floor_*), trần...
        Vector3 safePos = GaussianSplatCollisionHelper.MoveWithoutPenetration(
            PartCollider,
            transform.position,
            nextPos,
            nextRot,
            floorClampY,
            ignoreCol
        );

        transform.SetPositionAndRotation(safePos, nextRot);
    }

    private void EndDesktopGrab()
    {
        _isPointerDown = false;
        _isDesktopGrabbed = false;

        // Nếu thả tay khi đang ở gần vị trí gốc VÀ điều kiện hút nam châm hợp lệ -> hút khớp mượt mà!
        if (CanUseMagnetNow() && Vector3.Distance(transform.position, _homeWorldPos) <= magnetReleaseRadius)
        {
            StartSmoothSnapToHome(magnetSnapDuration);
            return;
        }

        _inMagnetZone = false;
        ReleaseWithPhysics(_smoothedVelocity);
    }

    private void CancelDesktopGrab()
    {
        _isPointerDown = false;
        _isDesktopGrabbed = false;
        _inMagnetZone = false;
    }

    private void ReleaseWithPhysics(Vector3 releaseVelocity)
    {
        _isPhysicsReleased = true;
        _awaitingTableBounce = enableTableBounce;
        _tableBounceCount = 0;

        ConfigurePhysics(isDynamic: true);

        // Đảm bảo không đang kẹt trong vật cản khi chuyển sang dynamic Rigidbody
        Vector3 safePos = GaussianSplatCollisionHelper.ResolvePenetrationsAtPose(
            PartCollider,
            transform.position,
            transform.rotation,
            floorClampY
        );
        transform.position = safePos;

        Vector3 clampedVel = Vector3.ClampMagnitude(releaseVelocity, maxReleaseSpeed);
        PartRigidbody.linearVelocity = clampedVel;
        if (isRoofWithBouncePhysics)
        {
            PartRigidbody.angularVelocity = new Vector3(
                Random.Range(-1.4f, 1.4f),
                Random.Range(-0.8f, 0.8f),
                Random.Range(-1.8f, 1.8f)
            );
        }
        else
        {
            PartRigidbody.angularVelocity = new Vector3(
                Random.Range(-0.8f, 0.8f),
                Random.Range(-0.5f, 0.5f),
                Random.Range(-0.9f, 0.9f)
            );
        }
        PartRigidbody.WakeUp();
    }

    public void TriggerLiftAndDropDemo()
    {
        if (!_homeCached)
            SetHomePose(transform.position, transform.rotation);

        CancelDesktopGrab();
        _resetting = false;
        _isPhysicsReleased = true;
        _awaitingTableBounce = true;
        _tableBounceCount = 0;

        Vector3 outward = _mainCam != null ? (_mainCam.transform.position - _homeWorldPos) : Vector3.back;
        outward.y = 0f;
        if (outward.sqrMagnitude < 0.001f)
            outward = Vector3.back;
        outward.Normalize();

        ConfigurePhysics(isDynamic: false);
        transform.position = _homeWorldPos + Vector3.up * 0.65f + outward * 0.22f;
        transform.rotation = _homeWorldRot * Quaternion.Euler(14f, 8f, -18f);

        ConfigurePhysics(isDynamic: true);
        PartRigidbody.linearVelocity = outward * 0.45f + Vector3.down * 0.35f;
        PartRigidbody.angularVelocity = new Vector3(1.1f, 0.5f, -1.6f);
        PartRigidbody.WakeUp();
        TriggerTouchPulse();
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.relativeVelocity.magnitude > 0.35f)
            TriggerTouchPulse();

        if (!enableTableBounce || !_isPhysicsReleased || !_awaitingTableBounce || _tableBounceCount >= 1)
            return;

        if (collision.gameObject == null)
            return;

        string hitName = collision.gameObject.name;
        bool hitTable = hitName.Contains("Model_Top") || hitName.Contains("Model_2") || hitName.Contains("Than");
        if (!hitTable)
            return;

        float impactSpeed = collision.relativeVelocity.magnitude;
        if (impactSpeed < minTableHitSpeedForBounce)
            return;

        _tableBounceCount++;
        _awaitingTableBounce = false;

        Vector3 horizVel = PartRigidbody.linearVelocity;
        horizVel.y = 0f;

        Vector3 outwardDir;
        if (horizVel.sqrMagnitude > 0.25f)
        {
            outwardDir = horizVel.normalized;
        }
        else if (_mainCam != null)
        {
            outwardDir = _mainCam.transform.position - transform.position;
            outwardDir.y = 0f;
            outwardDir = outwardDir.sqrMagnitude > 0.01f ? outwardDir.normalized : Vector3.back;
        }
        else
        {
            outwardDir = Vector3.back;
        }

        Vector3 side = Vector3.Cross(Vector3.up, outwardDir);
        outwardDir = (outwardDir + side * Random.Range(-0.35f, 0.35f)).normalized;

        Vector3 bounceVel = outwardDir * Mathf.Max(tableBounceOutwardSpeed, horizVel.magnitude * 1.1f)
                            + Vector3.up * Mathf.Max(tableBounceHeightBoost, Mathf.Abs(PartRigidbody.linearVelocity.y));
        PartRigidbody.linearVelocity = bounceVel;

        Vector3 tumbleAxis = Vector3.Cross(Vector3.up, outwardDir).normalized;
        PartRigidbody.angularVelocity = tumbleAxis * tableBounceSpinSpeed + Random.insideUnitSphere * 1.1f;
    }

    public void ResetToHome()
    {
        StartSmoothSnapToHome(0.35f);
    }

    private void StartSmoothSnapToHome(float duration)
    {
        if (!_homeCached)
            return;

        CancelDesktopGrab();
        _isPhysicsReleased = false;
        _inMagnetZone = false;
        _awaitingTableBounce = false;
        _tableBounceCount = 0;

        ConfigurePhysics(isDynamic: false);

        _resetting = true;
        _resetTimer = 0f;
        _resetDuration = Mathf.Max(0.08f, duration);
        _resetStartPos = transform.position;
        _resetStartRot = transform.rotation;
        TriggerTouchPulse();
    }

    private void UpdateResetAnimation()
    {
        if (!_resetting)
            return;

        _resetTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(_resetTimer / _resetDuration);
        float eased = 1f - Mathf.Pow(1f - progress, 3f);

        transform.position = Vector3.Lerp(_resetStartPos, _homeWorldPos, eased);
        transform.rotation = Quaternion.Slerp(_resetStartRot, _homeWorldRot, eased);
        transform.localScale = Vector3.Lerp(transform.localScale, _homeLocalScale, eased);

        if (progress >= 1f)
        {
            _resetting = false;
            transform.position = _homeWorldPos;
            transform.rotation = _homeWorldRot;
            transform.localScale = _homeLocalScale;
            ConfigurePhysics(isDynamic: false);
            controller?.NotifyPartSnappedOrReset(this);
        }
    }

    public void TriggerTouchPulse()
    {
        _touchPulseTimer = touchPulseDuration;
    }

    private void OnXRHoverEntered(HoverEnterEventArgs args)
    {
        _isXRHovered = true;
        TriggerTouchPulse();
    }

    private void OnXRHoverExited(HoverExitEventArgs args)
    {
        _isXRHovered = GrabInteractable != null && GrabInteractable.isHovered;
    }

    private void OnXRSelectEntered(SelectEnterEventArgs args)
    {
        _isXRGrabbed = true;
        _isPhysicsReleased = false;
        _inMagnetZone = false;
        _awaitingTableBounce = false;
        _tableBounceCount = 0;
        _resetting = false;

        if (PartRigidbody != null)
        {
            PartRigidbody.isKinematic = false;
            PartRigidbody.useGravity = false;
        }

        controller?.NotifyPartGrabStarted(this);
        TriggerTouchPulse();
    }

    private void OnXRSelectExited(SelectExitEventArgs args)
    {
        _isXRGrabbed = GrabInteractable != null && GrabInteractable.isSelected;
        if (!_isXRGrabbed)
        {
            // Kiểm tra hút nhẹ khi thả trên VR (chỉ hút mái nếu thân đang ở trên bàn)
            if (CanUseMagnetNow() && Vector3.Distance(transform.position, _homeWorldPos) <= magnetReleaseRadius)
            {
                StartSmoothSnapToHome(magnetSnapDuration);
                return;
            }

            _inMagnetZone = false;
            _isPhysicsReleased = true;
            _awaitingTableBounce = enableTableBounce;
            _tableBounceCount = 0;
            if (PartRigidbody != null)
            {
                PartRigidbody.isKinematic = false;
                PartRigidbody.useGravity = true;
                PartRigidbody.WakeUp();
            }
        }
    }

    private void OnXRActivated(ActivateEventArgs args)
    {
        controller?.ToggleInfoPanel();
    }

    private bool RaycastHitsThisPart(Ray ray, out RaycastHit bestHit)
    {
        bestHit = default;
        RaycastHit[] hits = Physics.RaycastAll(ray, maxInteractDistance);
        if (hits == null || hits.Length == 0)
            return false;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger)
                continue;

            bool isOurs = hit.collider.gameObject == gameObject || hit.collider.transform.IsChildOf(transform);
            if (isOurs)
            {
                bestHit = hit;
                return true;
            }
            return false;
        }

        return false;
    }

    private void UpdateVisualFeedback()
    {
        if (splatRenderer == null)
            return;

        bool visibleLayer = _baseOpacity > 0.01f;
        float targetOpacity = 0f;
        float targetScale = 1f;

        if (visibleLayer)
        {
            targetOpacity = IsGrabbed ? _baseOpacity * 1.25f : (IsHovered ? _baseOpacity * 1.15f : _baseOpacity);
        }

        if (_touchPulseTimer > 0f)
        {
            _touchPulseTimer = Mathf.Max(0f, _touchPulseTimer - Time.deltaTime);
            if (visibleLayer)
            {
                float phase = 1f - (_touchPulseTimer / Mathf.Max(0.01f, touchPulseDuration));
                float pulse = Mathf.Sin(phase * Mathf.PI);
                targetScale = Mathf.Lerp(1f, touchPulseScale, pulse);
                targetOpacity += 0.1f * pulse;
            }
        }

        if (!visibleLayer)
        {
            if (Mathf.Abs(splatRenderer.m_OpacityScale) > 0.0001f)
            {
                splatRenderer.m_OpacityScale = 0f;
                splatRenderer.m_SplatScale = 1f;
                splatRenderer.InvalidateTemporalHistory();
            }
            return;
        }

        float newOpacity = Mathf.Lerp(splatRenderer.m_OpacityScale, targetOpacity, Time.deltaTime * 12f);
        float newScale = Mathf.Lerp(splatRenderer.m_SplatScale, targetScale, Time.deltaTime * 12f);
        if (Mathf.Abs(newOpacity - splatRenderer.m_OpacityScale) > 0.0008f ||
            Mathf.Abs(newScale - splatRenderer.m_SplatScale) > 0.0008f)
        {
            splatRenderer.m_OpacityScale = newOpacity;
            splatRenderer.m_SplatScale = newScale;
            splatRenderer.InvalidateTemporalHistory();
        }
    }

    private void CheckOutOfBounds()
    {
        if (!_resetting && !IsGrabbed && transform.position.y < resetIfBelowY)
        {
            ResetToHome();
        }
    }

    private void SyncTemporalHistoryIfMoved()
    {
        if (splatRenderer == null)
            return;

        bool moved =
            (transform.position - _lastTransformPos).sqrMagnitude > 0.000001f ||
            Quaternion.Angle(transform.rotation, _lastTransformRot) > 0.05f;

        if (moved)
        {
            _lastTransformPos = transform.position;
            _lastTransformRot = transform.rotation;
            splatRenderer.InvalidateTemporalHistory();
        }
    }

    private void BuildBoundsOutline()
    {
        if (!showBoundsOutline || _outlineRoot != null)
            return;

        _outlineRoot = new GameObject($"_Outline_{gameObject.name}");
        _outlineRoot.transform.SetParent(transform, false);

        Shader shader = Shader.Find("Sprites/Default");
        if (shader == null)
            shader = Shader.Find("Universal Render Pipeline/Unlit");

        _outlineMaterial = new Material(shader);
        _edgeLines = new LineRenderer[12];

        for (int i = 0; i < 12; i++)
        {
            GameObject edgeObj = new GameObject($"Edge_{i}");
            edgeObj.transform.SetParent(_outlineRoot.transform, false);
            LineRenderer lr = edgeObj.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.startWidth = outlineWidth;
            lr.endWidth = outlineWidth;
            lr.material = _outlineMaterial;
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            lr.receiveShadows = false;
            _edgeLines[i] = lr;
        }

        _outlineRoot.SetActive(false);
    }

    private void UpdateBoundsOutline()
    {
        if (_outlineRoot == null || _edgeLines == null || PartCollider == null)
            return;

        bool show = showBoundsOutline && (IsHovered || IsGrabbed);
        if (_outlineRoot.activeSelf != show)
            _outlineRoot.SetActive(show);
        if (!show)
            return;

        Bounds lb;
        if (PartCollider is BoxCollider bc)
        {
            lb = new Bounds(bc.center, bc.size);
        }
        else if (PartCollider is MeshCollider mc && mc.sharedMesh != null)
        {
            lb = mc.sharedMesh.bounds;
        }
        else
        {
            lb = new Bounds(Vector3.zero, Vector3.one * 0.6f);
        }

        Vector3 c = lb.center;
        Vector3 e = lb.extents;
        Vector3[] corners =
        {
            c + new Vector3(-e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y, -e.z),
            c + new Vector3( e.x, -e.y,  e.z),
            c + new Vector3(-e.x, -e.y,  e.z),
            c + new Vector3(-e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y, -e.z),
            c + new Vector3( e.x,  e.y,  e.z),
            c + new Vector3(-e.x,  e.y,  e.z),
        };
        int[,] edges =
        {
            {0,1},{1,2},{2,3},{3,0},
            {4,5},{5,6},{6,7},{7,4},
            {0,4},{1,5},{2,6},{3,7}
        };

        Color col = _inMagnetZone ? magnetOutlineColor : (IsGrabbed ? grabOutlineColor : hoverOutlineColor);
        for (int i = 0; i < 12; i++)
        {
            LineRenderer lr = _edgeLines[i];
            lr.startColor = col;
            lr.endColor = col;
            lr.SetPosition(0, corners[edges[i, 0]]);
            lr.SetPosition(1, corners[edges[i, 1]]);
        }
    }

    private void BuildHoverHint()
    {
        if (_hintRoot != null)
            Destroy(_hintRoot);

        _hintRoot = new GameObject($"_PartHint_{gameObject.name}");
        Canvas canvas = _hintRoot.AddComponent<Canvas>();
        canvas.renderMode = UnityEngine.RenderMode.WorldSpace;
        canvas.sortingOrder = 46;

        RectTransform rect = _hintRoot.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(460f, 84f);
        rect.localScale = Vector3.one * hintWorldScale;

        _hintRoot.AddComponent<Image>().color = new Color32(216, 168, 91, 240);

        GameObject inner = new GameObject("Inner", typeof(RectTransform));
        inner.transform.SetParent(_hintRoot.transform, false);
        RectTransform innerRect = inner.GetComponent<RectTransform>();
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(3f, 3f);
        innerRect.offsetMax = new Vector2(-3f, -3f);
        inner.AddComponent<Image>().color = new Color32(36, 22, 15, 232);

        GameObject textObj = new GameObject("Label", typeof(RectTransform));
        textObj.transform.SetParent(inner.transform, false);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(12f, 6f);
        textRect.offsetMax = new Vector2(-12f, -6f);

        Font font = uiFont != null ? uiFont : (controller != null && controller.uiFont != null
            ? controller.uiFont
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"));

        _hintLabel = textObj.AddComponent<Text>();
        _hintLabel.font = font;
        _hintLabel.fontSize = 20;
        _hintLabel.fontStyle = FontStyle.Bold;
        _hintLabel.alignment = TextAnchor.MiddleCenter;
        _hintLabel.color = new Color32(246, 220, 158, 255);
        _hintLabel.supportRichText = true;
        _hintLabel.text = BuildDefaultHintText();

        _hintRoot.SetActive(false);
    }

    private string BuildDefaultHintText()
    {
        return $"{partDisplayName}\n<size=14><color=#EFE6D8>Giữ chuột trái / Grip để nhấc & thả rơi • Click xem thông tin</color></size>";
    }

    private void UpdateHoverHint()
    {
        if (_hintRoot == null)
            return;

        bool show = showHoverHint && ((IsHovered && !IsGrabbed) || (IsGrabbed && _inMagnetZone));
        if (_hintRoot.activeSelf != show)
            _hintRoot.SetActive(show);
        if (!show || _mainCam == null || PartCollider == null)
            return;

        if (_hintLabel != null)
        {
            _hintLabel.text = _inMagnetZone
                ? $"{partDisplayName}\n<size=14><color=#7CF5D8>Thả ra để hút khớp về vị trí ban đầu</color></size>"
                : BuildDefaultHintText();
        }

        Bounds b = PartCollider.bounds;
        Vector3 anchor = new Vector3(b.center.x, b.max.y + 0.14f, b.center.z);
        Vector3 toCam = _mainCam.transform.position - anchor;
        toCam.y = 0f;
        if (toCam.sqrMagnitude > 0.001f)
        {
            Vector3 dir = toCam.normalized;
            _hintRoot.transform.position = anchor + dir * 0.12f;
            _hintRoot.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
        }
        else
        {
            _hintRoot.transform.position = anchor;
        }
    }
}
