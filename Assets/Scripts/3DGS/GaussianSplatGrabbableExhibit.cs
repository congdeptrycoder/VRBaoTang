using GaussianSplatting.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.UI;

[RequireComponent(typeof(Rigidbody))]
[RequireComponent(typeof(BoxCollider))]
[RequireComponent(typeof(XRGrabInteractable))]
public class GaussianSplatGrabbableExhibit : MonoBehaviour
{
    [Header("Thông tin hiện vật")]
    public string exhibitTitle = "Mô hình Nhà sàn (3DGS)";
    [TextArea(3, 8)]
    public string exhibitDescription =
        "Mô hình nhà sàn truyền thống tái tạo bằng công nghệ 3D Gaussian Splatting (3DGS).\n\n" +
        "• VR: Chỉ tia hoặc chạm tay để chọn, bóp Grip để nhấc, xoay và di chuyển.\n" +
        "• Chuột: Giữ chuột trái kéo để nhấc & di chuyển, cuộn chuột để đẩy gần/xa, " +
        "giữ Shift + kéo (hoặc Q/E) để xoay, nhấn nhanh để xem thông tin, nhấn R để đặt lại.";

    [Header("Tham chiếu mô hình 3DGS")]
    public GaussianSplatRenderer splatRenderer;

    [Header("Tương tác Desktop (Chuột & Bàn phím)")]
    public float maxInteractDistance = 12f;
    public float minGrabDistance = 0.8f;
    public float maxGrabDistance = 6.5f;
    public float scrollZoomSpeed = 0.35f;
    public float dragFollowSmooth = 18f;
    public float rotateKeySpeed = 85f;
    public float shiftRotateSensitivity = 0.35f;
    public float dragStartPixels = 6f;
    public float tapMaxDuration = 0.28f;
    public float floorClampY = 0.0f;

    [Header("Phản hồi chạm / nhấn")]
    [Range(0.5f, 3f)]
    public float baseOpacity = 1.0f;
    [Range(0.5f, 3f)]
    public float hoverOpacity = 1.18f;
    [Range(0.5f, 3f)]
    public float activeOpacity = 1.3f;
    public float visualLerpSpeed = 10f;
    public float touchPulseScale = 1.06f;
    public float touchPulseDuration = 0.22f;
    public bool showBoundsOutline = true;
    public Color hoverOutlineColor = new Color(0.95f, 0.78f, 0.36f, 0.78f);
    public Color grabOutlineColor = new Color(1.0f, 0.89f, 0.56f, 0.98f);
    public float outlineWidth = 0.01f;

    [Header("An toàn & Đặt lại vị trí")]
    public float resetIfBelowY = -1.5f;
    public float resetNearbyDistance = 5.5f;
    public bool allowGravityWhenReleased = true;

    [Header("Giao diện nổi (World-Space UI)")]
    public bool showHoverHint = true;
    public bool autoCreateWorldInfoPanel = true;
    public Font uiFont;
    public float hintWorldScale = 0.0011f;
    public float panelWorldScale = 0.0013f;
    public Vector3 panelOffsetFromBoundsTop = new Vector3(0f, 0.22f, 0f);
    public float panelPullTowardsCamera = 0.28f;

    public Rigidbody ExhibitRigidbody { get; private set; }
    public BoxCollider ExhibitCollider { get; private set; }
    public XRGrabInteractable GrabInteractable { get; private set; }

    private Camera _mainCam;
    private Vector3 _initialPosition;
    private Quaternion _initialRotation;
    private Vector3 _initialLocalScale;
    private Vector3 _lastTransformPos;
    private Quaternion _lastTransformRot;
    private Vector3 _lastTransformScale;

    private bool _isXRHovered;
    private bool _isXRGrabbed;
    private bool _isDesktopHovered;
    private bool _isPointerDown;
    private bool _isDesktopGrabbed;
    private bool _isInfoOpen;
    private bool _resetting;

    private float _pointerDownTime;
    private Vector2 _pointerDownScreenPos;
    private Vector2 _lastMouseScreenPos;
    private float _grabDistance;
    private Vector3 _grabWorldOffset;
    private Quaternion _desktopGrabTargetRot;

    private float _touchPulseTimer;
    private float _resetTimer;
    private Vector3 _resetStartPos;
    private Quaternion _resetStartRot;
    private float _externalOpacityMultiplier = 1f;

    public void SetExternalOpacityMultiplier(float mult)
    {
        _externalOpacityMultiplier = Mathf.Clamp(mult, 0.05f, 3f);
    }

    // Outline wireframe (12 edges of BoxCollider)
    private LineRenderer[] _edgeLines;
    private Material _outlineMaterial;
    private GameObject _outlineRoot;

    // World-space UI
    private GameObject _hintRoot;
    private GameObject _panelRoot;

    private void Awake()
    {
        ExhibitRigidbody = GetComponent<Rigidbody>();
        ExhibitCollider = GetComponent<BoxCollider>();
        GrabInteractable = GetComponent<XRGrabInteractable>();

        if (splatRenderer == null)
            splatRenderer = GetComponentInChildren<GaussianSplatRenderer>(true);

        _initialPosition = transform.position;
        _initialRotation = transform.rotation;
        _initialLocalScale = transform.localScale;
        _lastTransformPos = transform.position;
        _lastTransformRot = transform.rotation;
        _lastTransformScale = transform.localScale;

        ConfigurePhysics();
        ConfigureXRGrab();
    }

    private void Start()
    {
        BuildBoundsOutline();
        if (showHoverHint)
            BuildHoverHint();
        if (autoCreateWorldInfoPanel)
            BuildWorldInfoPanel();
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
        if (_panelRoot != null) _panelRoot.SetActive(false);
        if (_outlineRoot != null) _outlineRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_hintRoot != null) Destroy(_hintRoot);
        if (_panelRoot != null) Destroy(_panelRoot);
        if (_outlineRoot != null) Destroy(_outlineRoot);
        if (_outlineMaterial != null) Destroy(_outlineMaterial);
    }

    private void ConfigurePhysics()
    {
        ExhibitRigidbody.mass = 1.5f;
        ExhibitRigidbody.linearDamping = 1.5f;
        ExhibitRigidbody.angularDamping = 2.5f;
        ExhibitRigidbody.useGravity = allowGravityWhenReleased;
        ExhibitRigidbody.isKinematic = false;
        ExhibitRigidbody.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        ExhibitRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
    }

    private void ConfigureXRGrab()
    {
        if (!GrabInteractable.colliders.Contains(ExhibitCollider))
            GrabInteractable.colliders.Add(ExhibitCollider);

        GrabInteractable.useDynamicAttach = true;
        GrabInteractable.matchAttachPosition = true;
        GrabInteractable.matchAttachRotation = true;
        GrabInteractable.trackPosition = true;
        GrabInteractable.trackRotation = true;
        GrabInteractable.trackScale = true;
        GrabInteractable.smoothPosition = true;
        GrabInteractable.smoothPositionAmount = 12f;
        GrabInteractable.smoothRotation = true;
        GrabInteractable.smoothRotationAmount = 12f;
        GrabInteractable.movementType = XRBaseInteractable.MovementType.VelocityTracking;
        GrabInteractable.velocityDamping = 1f;
        GrabInteractable.velocityScale = 1f;
        GrabInteractable.angularVelocityDamping = 1f;
        GrabInteractable.angularVelocityScale = 1f;
        GrabInteractable.selectMode = InteractableSelectMode.Multiple;
        GrabInteractable.throwOnDetach = false;
        GrabInteractable.forceGravityOnDetach = allowGravityWhenReleased;
    }

    private void Update()
    {
        if (_mainCam == null)
            _mainCam = Camera.main;

        UpdateResetAnimation();

        // Nếu đang bị VR cầm thì nhường quyền hoàn toàn cho XRGrabInteractable
        if (_isXRGrabbed)
        {
            if (_isDesktopGrabbed || _isPointerDown)
                CancelDesktopGrab();
        }
        else
        {
            HandleDesktopInteraction();
        }

        HandleShortcuts();
        UpdateVisualFeedback();
        UpdateBoundsOutline();
        UpdateHoverHint();
        UpdateInfoPanel();
        CheckOutOfBounds();
        SyncTemporalHistoryIfMoved();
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
            if (overUI || rightMouseHeld)
            {
                _isDesktopHovered = false;
                return;
            }

            Ray hoverRay = _mainCam.ScreenPointToRay(mousePos);
            _isDesktopHovered = RaycastHitsThisExhibit(hoverRay);

            if (_isDesktopHovered && mouse.leftButton.wasPressedThisFrame)
            {
                _isPointerDown = true;
                _pointerDownTime = Time.time;
                _pointerDownScreenPos = mousePos;
                _lastMouseScreenPos = mousePos;
                _resetting = false;

                if (Physics.Raycast(hoverRay, out RaycastHit hit, maxInteractDistance) && IsPartOfThisExhibit(hit.collider))
                {
                    _grabDistance = Mathf.Clamp(hit.distance, minGrabDistance, maxGrabDistance);
                    _grabWorldOffset = transform.position - hit.point;
                }
                else
                {
                    _grabDistance = Mathf.Clamp(Vector3.Distance(_mainCam.transform.position, transform.position), minGrabDistance, maxGrabDistance);
                    _grabWorldOffset = Vector3.zero;
                }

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
                // Click nhanh: chạm hiện vật & bật/tắt bảng thông tin
                _isPointerDown = false;
                TriggerTouchPulse();
                ToggleInfoPanel();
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
        _lastMouseScreenPos = mousePos;
        _desktopGrabTargetRot = transform.rotation;

        if (!ExhibitRigidbody.isKinematic)
        {
            ExhibitRigidbody.linearVelocity = Vector3.zero;
            ExhibitRigidbody.angularVelocity = Vector3.zero;
        }
        ExhibitRigidbody.useGravity = false;
        ExhibitRigidbody.isKinematic = true;

        TriggerTouchPulse();
    }

    private void UpdateDesktopGrab(Mouse mouse, Vector2 mousePos)
    {
        Keyboard kb = Keyboard.current;
        Vector2 delta = mousePos - _lastMouseScreenPos;
        _lastMouseScreenPos = mousePos;

        // Cuộn chuột để kéo gần / đẩy xa
        float scrollY = mouse.scroll.ReadValue().y;
        if (Mathf.Abs(scrollY) > 0.01f)
        {
            float normalizedScroll = Mathf.Clamp(scrollY / 120f, -2f, 2f);
            _grabDistance = Mathf.Clamp(_grabDistance + normalizedScroll * scrollZoomSpeed, minGrabDistance, maxGrabDistance);
        }

        // Q / E xoay ngang quanh trục Y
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

        // Giữ Shift + di chuột để xoay tự do quanh mô hình
        bool shiftHeld = kb != null && (kb.leftShiftKey.isPressed || kb.rightShiftKey.isPressed);
        Vector3 desiredPos = transform.position;
        if (shiftHeld)
        {
            Quaternion yawRot = Quaternion.AngleAxis(-delta.x * shiftRotateSensitivity, Vector3.up);
            Quaternion pitchRot = Quaternion.AngleAxis(delta.y * shiftRotateSensitivity, _mainCam.transform.right);
            _desktopGrabTargetRot = yawRot * pitchRot * _desktopGrabTargetRot;
        }
        else
        {
            // Kéo di chuyển trong không gian 3D theo con trỏ chuột (có chặn xuyên bàn, tường, sàn)
            Ray ray = _mainCam.ScreenPointToRay(mousePos);
            desiredPos = ray.GetPoint(_grabDistance) + _grabWorldOffset;
        }

        float t = 1f - Mathf.Exp(-dragFollowSmooth * Time.deltaTime);
        Vector3 nextPos = Vector3.Lerp(transform.position, desiredPos, t);
        Quaternion nextRot = Quaternion.Slerp(transform.rotation, _desktopGrabTargetRot, t);

        Vector3 safePos = GaussianSplatCollisionHelper.MoveWithoutPenetration(
            ExhibitCollider,
            transform.position,
            nextPos,
            nextRot,
            floorClampY
        );
        transform.SetPositionAndRotation(safePos, nextRot);
    }

    private void EndDesktopGrab()
    {
        _isPointerDown = false;
        _isDesktopGrabbed = false;

        Vector3 safePos = GaussianSplatCollisionHelper.ResolvePenetrationsAtPose(
            ExhibitCollider,
            transform.position,
            transform.rotation,
            floorClampY
        );
        transform.position = safePos;

        ExhibitRigidbody.isKinematic = false;
        ExhibitRigidbody.useGravity = allowGravityWhenReleased;
        ExhibitRigidbody.linearVelocity = Vector3.zero;
        ExhibitRigidbody.angularVelocity = Vector3.zero;
        ExhibitRigidbody.WakeUp();
    }

    private void CancelDesktopGrab()
    {
        _isPointerDown = false;
        _isDesktopGrabbed = false;
    }

    private void HandleShortcuts()
    {
        Keyboard kb = Keyboard.current;
        if (kb == null)
            return;

        if (_isInfoOpen && kb.escapeKey.wasPressedThisFrame)
        {
            SetInfoPanelVisible(false);
        }

        if (kb.iKey.wasPressedThisFrame && IsUserFocusedOnExhibit())
        {
            ToggleInfoPanel();
        }

        if (kb.rKey.wasPressedThisFrame && IsUserFocusedOnExhibit())
        {
            ResetToTable();
        }
    }

    private bool IsUserFocusedOnExhibit()
    {
        if (_isDesktopHovered || _isDesktopGrabbed || _isXRHovered || _isXRGrabbed || _isInfoOpen)
            return true;

        if (_mainCam != null)
        {
            float distToCurrent = Vector3.Distance(_mainCam.transform.position, transform.position);
            float distToInitial = Vector3.Distance(_mainCam.transform.position, _initialPosition);
            return distToCurrent <= resetNearbyDistance || distToInitial <= resetNearbyDistance;
        }

        return false;
    }

    public void ResetToTable()
    {
        CancelDesktopGrab();
        _resetting = true;
        _resetTimer = 0f;
        _resetStartPos = transform.position;
        _resetStartRot = transform.rotation;

        if (!ExhibitRigidbody.isKinematic)
        {
            ExhibitRigidbody.linearVelocity = Vector3.zero;
            ExhibitRigidbody.angularVelocity = Vector3.zero;
        }
        ExhibitRigidbody.isKinematic = true;
        ExhibitRigidbody.useGravity = false;
        TriggerTouchPulse();
    }

    private void UpdateResetAnimation()
    {
        if (!_resetting)
            return;

        _resetTimer += Time.deltaTime;
        float progress = Mathf.Clamp01(_resetTimer / 0.35f);
        float eased = 1f - Mathf.Pow(1f - progress, 3f);

        transform.position = Vector3.Lerp(_resetStartPos, _initialPosition, eased);
        transform.rotation = Quaternion.Slerp(_resetStartRot, _initialRotation, eased);
        transform.localScale = Vector3.Lerp(transform.localScale, _initialLocalScale, eased);

        if (progress >= 1f)
        {
            _resetting = false;
            transform.position = _initialPosition;
            transform.rotation = _initialRotation;
            transform.localScale = _initialLocalScale;
            ExhibitRigidbody.isKinematic = false;
            ExhibitRigidbody.useGravity = allowGravityWhenReleased;
            ExhibitRigidbody.linearVelocity = Vector3.zero;
            ExhibitRigidbody.angularVelocity = Vector3.zero;
        }
    }

    public void ToggleInfoPanel()
    {
        SetInfoPanelVisible(!_isInfoOpen);
    }

    public void SetInfoPanelVisible(bool visible)
    {
        _isInfoOpen = visible;
        if (_panelRoot != null)
        {
            _panelRoot.SetActive(visible);
            if (visible)
                UpdateInfoPanel();
        }
    }

    public void TriggerTouchPulse()
    {
        _touchPulseTimer = touchPulseDuration;
    }

    private void OnCollisionEnter(Collision collision)
    {
        if (collision.relativeVelocity.magnitude > 0.45f)
            TriggerTouchPulse();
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
        _resetting = false;
        if (ExhibitRigidbody != null)
        {
            ExhibitRigidbody.isKinematic = false;
            ExhibitRigidbody.useGravity = false;
        }
        TriggerTouchPulse();
    }

    private void OnXRSelectExited(SelectExitEventArgs args)
    {
        _isXRGrabbed = GrabInteractable != null && GrabInteractable.isSelected;
        if (!_isXRGrabbed && allowGravityWhenReleased && ExhibitRigidbody != null)
        {
            ExhibitRigidbody.useGravity = true;
            ExhibitRigidbody.isKinematic = false;
        }
    }

    private void OnXRActivated(ActivateEventArgs args)
    {
        ToggleInfoPanel();
    }

    private bool RaycastHitsThisExhibit(Ray ray)
    {
        RaycastHit[] hits = Physics.RaycastAll(ray, maxInteractDistance);
        if (hits == null || hits.Length == 0)
            return false;

        System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
        foreach (RaycastHit hit in hits)
        {
            if (hit.collider == null || hit.collider.isTrigger)
                continue;

            return IsPartOfThisExhibit(hit.collider);
        }

        return false;
    }

    private bool IsPartOfThisExhibit(Collider col)
    {
        return col != null && (col.gameObject == gameObject || col.transform.IsChildOf(transform));
    }

    private void UpdateVisualFeedback()
    {
        if (splatRenderer == null)
            return;

        bool isActive = _isXRGrabbed || _isDesktopGrabbed || _isInfoOpen;
        bool isHovered = _isXRHovered || _isDesktopHovered;

        float targetOpacity = (isActive ? activeOpacity : (isHovered ? hoverOpacity : baseOpacity)) * _externalOpacityMultiplier;
        float targetSplatScale = 1f;

        if (_touchPulseTimer > 0f)
        {
            _touchPulseTimer = Mathf.Max(0f, _touchPulseTimer - Time.deltaTime);
            float phase = 1f - (_touchPulseTimer / Mathf.Max(0.01f, touchPulseDuration));
            float pulse = Mathf.Sin(phase * Mathf.PI);
            targetSplatScale = Mathf.Lerp(1f, touchPulseScale, pulse);
            targetOpacity += 0.12f * pulse;
        }

        float newOpacity = Mathf.Lerp(splatRenderer.m_OpacityScale, targetOpacity, Time.deltaTime * visualLerpSpeed);
        float newScale = Mathf.Lerp(splatRenderer.m_SplatScale, targetSplatScale, Time.deltaTime * visualLerpSpeed);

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
        if (!_resetting && !_isXRGrabbed && !_isDesktopGrabbed && transform.position.y < resetIfBelowY)
        {
            ResetToTable();
        }
    }

    private void SyncTemporalHistoryIfMoved()
    {
        if (splatRenderer == null)
            return;

        bool moved =
            (transform.position - _lastTransformPos).sqrMagnitude > 0.000001f ||
            Quaternion.Angle(transform.rotation, _lastTransformRot) > 0.05f ||
            (transform.localScale - _lastTransformScale).sqrMagnitude > 0.000001f;

        if (moved)
        {
            _lastTransformPos = transform.position;
            _lastTransformRot = transform.rotation;
            _lastTransformScale = transform.localScale;
            splatRenderer.InvalidateTemporalHistory();
        }
    }

    private void BuildBoundsOutline()
    {
        if (!showBoundsOutline || _outlineRoot != null)
            return;

        _outlineRoot = new GameObject($"_BoundsOutline_{gameObject.name}");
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
        if (_outlineRoot == null || _edgeLines == null || ExhibitCollider == null)
            return;

        bool isActive = _isXRGrabbed || _isDesktopGrabbed;
        bool isHovered = _isXRHovered || _isDesktopHovered;
        bool shouldShow = showBoundsOutline && (isActive || isHovered);

        if (_outlineRoot.activeSelf != shouldShow)
            _outlineRoot.SetActive(shouldShow);

        if (!shouldShow)
            return;

        Vector3 c = ExhibitCollider.center;
        Vector3 e = ExhibitCollider.size * 0.5f;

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

        Color col = isActive ? grabOutlineColor : hoverOutlineColor;
        for (int i = 0; i < 12; i++)
        {
            LineRenderer lr = _edgeLines[i];
            lr.startColor = col;
            lr.endColor = col;
            lr.SetPosition(0, corners[edges[i, 0]]);
            lr.SetPosition(1, corners[edges[i, 1]]);
        }
    }

    private Font ResolveFont()
    {
        return uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
    }

    private void BuildHoverHint()
    {
        if (_hintRoot != null)
            Destroy(_hintRoot);

        _hintRoot = new GameObject($"_ExhibitHint_{gameObject.name}");
        Canvas canvas = _hintRoot.AddComponent<Canvas>();
        canvas.renderMode = UnityEngine.RenderMode.WorldSpace;
        canvas.sortingOrder = 44;

        RectTransform rect = _hintRoot.GetComponent<RectTransform>();
        rect.sizeDelta = new Vector2(460f, 82f);
        rect.localScale = Vector3.one * hintWorldScale;

        Image border = _hintRoot.AddComponent<Image>();
        border.color = new Color32(216, 168, 91, 240);

        GameObject inner = CreateUIObject("Inner", _hintRoot.transform);
        RectTransform innerRect = inner.GetComponent<RectTransform>();
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(3f, 3f);
        innerRect.offsetMax = new Vector2(-3f, -3f);
        Image bg = inner.AddComponent<Image>();
        bg.color = new Color32(36, 22, 15, 232);

        GameObject textObj = CreateUIObject("Label", inner.transform);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(14f, 6f);
        textRect.offsetMax = new Vector2(-14f, -6f);

        Text label = textObj.AddComponent<Text>();
        label.font = ResolveFont();
        label.fontSize = 20;
        label.fontStyle = FontStyle.Bold;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = new Color32(246, 220, 158, 255);
        label.text = $"{exhibitTitle}\n<size=15><color=#EFE6D8>Giữ chuột trái / Grip để nhấc • Click để xem</color></size>";
        label.supportRichText = true;

        _hintRoot.SetActive(false);
    }

    private void UpdateHoverHint()
    {
        if (_hintRoot == null)
            return;

        bool shouldShow = showHoverHint &&
                          (_isXRHovered || _isDesktopHovered) &&
                          !_isXRGrabbed &&
                          !_isDesktopGrabbed &&
                          !_isInfoOpen;

        if (_hintRoot.activeSelf != shouldShow)
            _hintRoot.SetActive(shouldShow);

        if (!shouldShow || _mainCam == null)
            return;

        Bounds b = ExhibitCollider.bounds;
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

    private void BuildWorldInfoPanel()
    {
        if (_panelRoot != null)
            Destroy(_panelRoot);

        _panelRoot = new GameObject($"_ExhibitInfoPanel_{gameObject.name}");
        Canvas canvas = _panelRoot.AddComponent<Canvas>();
        canvas.renderMode = UnityEngine.RenderMode.WorldSpace;
        canvas.sortingOrder = 52;

        RectTransform canvasRect = _panelRoot.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(580f, 360f);
        canvasRect.localScale = Vector3.one * panelWorldScale;

        _panelRoot.AddComponent<GraphicRaycaster>();
        _panelRoot.AddComponent<TrackedDeviceGraphicRaycaster>();

        Font font = ResolveFont();

        Image borderImg = _panelRoot.AddComponent<Image>();
        borderImg.color = new Color32(216, 168, 91, 245);

        GameObject inner = CreateUIObject("InnerBackground", _panelRoot.transform);
        RectTransform innerRect = inner.GetComponent<RectTransform>();
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(4f, 4f);
        innerRect.offsetMax = new Vector2(-4f, -4f);
        Image bgImg = inner.AddComponent<Image>();
        bgImg.color = new Color32(36, 22, 15, 240);

        GameObject titleObj = CreateUIObject("Title", inner.transform);
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(-28f, -18f);
        titleRect.sizeDelta = new Vector2(-96f, 52f);

        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = font;
        titleText.fontSize = 28;
        titleText.fontStyle = FontStyle.Bold;
        titleText.alignment = TextAnchor.MiddleLeft;
        titleText.color = new Color32(242, 207, 134, 255);
        titleText.text = exhibitTitle;

        GameObject divider = CreateUIObject("Divider", inner.transform);
        RectTransform divRect = divider.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0f, 1f);
        divRect.anchorMax = new Vector2(1f, 1f);
        divRect.pivot = new Vector2(0.5f, 1f);
        divRect.anchoredPosition = new Vector2(0f, -74f);
        divRect.sizeDelta = new Vector2(-48f, 2f);
        Image divImg = divider.AddComponent<Image>();
        divImg.color = new Color32(216, 168, 91, 165);

        GameObject descObj = CreateUIObject("Description", inner.transform);
        RectTransform descRect = descObj.GetComponent<RectTransform>();
        descRect.anchorMin = new Vector2(0f, 0f);
        descRect.anchorMax = new Vector2(1f, 1f);
        descRect.offsetMin = new Vector2(26f, 72f);
        descRect.offsetMax = new Vector2(-26f, -88f);

        Text descText = descObj.AddComponent<Text>();
        descText.font = font;
        descText.fontSize = 20;
        descText.lineSpacing = 1.25f;
        descText.alignment = TextAnchor.UpperLeft;
        descText.color = new Color32(245, 238, 228, 255);
        descText.text = exhibitDescription;

        // Nút Đặt lại vị trí
        GameObject resetObj = CreateUIObject("ResetButton", inner.transform);
        RectTransform resetRect = resetObj.GetComponent<RectTransform>();
        resetRect.anchorMin = new Vector2(0f, 0f);
        resetRect.anchorMax = new Vector2(0f, 0f);
        resetRect.pivot = new Vector2(0f, 0f);
        resetRect.anchoredPosition = new Vector2(24f, 18f);
        resetRect.sizeDelta = new Vector2(180f, 44f);
        Image resetBg = resetObj.AddComponent<Image>();
        resetBg.color = new Color32(106, 77, 42, 240);
        Button resetBtn = resetObj.AddComponent<Button>();
        resetBtn.onClick.AddListener(ResetToTable);

        GameObject resetLabelObj = CreateUIObject("Label", resetObj.transform);
        RectTransform resetLabelRect = resetLabelObj.GetComponent<RectTransform>();
        resetLabelRect.anchorMin = Vector2.zero;
        resetLabelRect.anchorMax = Vector2.one;
        resetLabelRect.offsetMin = Vector2.zero;
        resetLabelRect.offsetMax = Vector2.zero;
        Text resetLabel = resetLabelObj.AddComponent<Text>();
        resetLabel.font = font;
        resetLabel.fontSize = 20;
        resetLabel.fontStyle = FontStyle.Bold;
        resetLabel.alignment = TextAnchor.MiddleCenter;
        resetLabel.color = new Color32(252, 238, 204, 255);
        resetLabel.text = "Đặt lại vị trí (R)";

        // Nút Đóng (X)
        GameObject closeObj = CreateUIObject("CloseButton", inner.transform);
        RectTransform closeRect = closeObj.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-18f, -18f);
        closeRect.sizeDelta = new Vector2(46f, 46f);
        Image closeBg = closeObj.AddComponent<Image>();
        closeBg.color = new Color32(130, 52, 38, 240);
        Button closeBtn = closeObj.AddComponent<Button>();
        closeBtn.onClick.AddListener(() => SetInfoPanelVisible(false));

        GameObject closeLabelObj = CreateUIObject("Label", closeObj.transform);
        RectTransform closeLabelRect = closeLabelObj.GetComponent<RectTransform>();
        closeLabelRect.anchorMin = Vector2.zero;
        closeLabelRect.anchorMax = Vector2.one;
        closeLabelRect.offsetMin = Vector2.zero;
        closeLabelRect.offsetMax = Vector2.zero;
        Text closeText = closeLabelObj.AddComponent<Text>();
        closeText.font = font;
        closeText.fontSize = 24;
        closeText.fontStyle = FontStyle.Bold;
        closeText.alignment = TextAnchor.MiddleCenter;
        closeText.color = Color.white;
        closeText.text = "X";

        _panelRoot.SetActive(false);
    }

    private void UpdateInfoPanel()
    {
        if (_panelRoot == null || !_panelRoot.activeSelf || _mainCam == null)
            return;

        Bounds b = ExhibitCollider.bounds;
        Vector3 topAnchor = new Vector3(b.center.x, b.max.y, b.center.z) + panelOffsetFromBoundsTop;
        Vector3 toCam = _mainCam.transform.position - topAnchor;
        toCam.y = 0f;

        if (toCam.sqrMagnitude > 0.001f)
        {
            Vector3 dir = toCam.normalized;
            _panelRoot.transform.position = topAnchor + dir * panelPullTowardsCamera;
            _panelRoot.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
        }
        else
        {
            _panelRoot.transform.position = topAnchor;
        }
    }

    private static GameObject CreateUIObject(string objName, Transform parent)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }
}
