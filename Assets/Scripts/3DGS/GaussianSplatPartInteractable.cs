using System.Collections.Generic;
using GaussianSplatting.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

[RequireComponent(typeof(GaussianSplatRenderer))]
public class GaussianSplatPartInteractable : MonoBehaviour
{
    [Header("Thông tin hiển thị")]
    public string partTitle = "Bộ phận";
    [TextArea(3, 8)]
    public string partDescription = "Nhập nội dung thuyết minh cho bộ phận này trong Inspector.";

    [Header("Tự động tạo vùng click (BoxCollider)")]
    public bool autoFitColliderToBounds = true;
    public float colliderPadding = 0.02f;
    public float minColliderSize = 0.08f;

    [Header("Button hiển thị khi trỏ tia vào bộ phận")]
    public bool showHoverButton = true;
    public bool hideHoverButtonWhenSelected = true;
    public float hoverButtonWorldScale = 0.0012f;
    [Tooltip("Đẩy nhẹ button về phía camera từ tâm bộ phận để không bị splat che khuất")]
    public float hoverButtonPullTowardsCamera = 0.12f;
    public float hoverHideDelay = 0.15f;

    public GaussianSplatRenderer SplatRenderer { get; private set; }
    public BoxCollider PartCollider { get; private set; }

    private GaussianSplatExhibitController _controller;
    private XRSimpleInteractable _xrInteractable;
    private readonly HashSet<XRBaseInputInteractor> _hoveringInteractors = new HashSet<XRBaseInputInteractor>();

    private GameObject _hoverButtonRoot;
    private Text _hoverButtonText;
    private Camera _mainCam;

    private bool _boundsFitted;
    private bool _isSelected;
    private bool _isXRHovered;
    private bool _isDesktopHovered;
    private bool _isButtonHovered;
    private float _lastHoveredTime = -10f;

    private float _targetOpacity = 1f;
    private float _targetScale = 1f;
    private float _lastSelectTime = -10f;

    private void Awake()
    {
        SplatRenderer = GetComponent<GaussianSplatRenderer>();
        PartCollider = GetComponent<BoxCollider>();
        if (PartCollider == null)
            PartCollider = gameObject.AddComponent<BoxCollider>();

        _controller = GetComponentInParent<GaussianSplatExhibitController>();
        SetupXRInteractable();
    }

    private void Start()
    {
        if (_controller == null)
            _controller = GetComponentInParent<GaussianSplatExhibitController>();

        BuildHoverButton();
        UpdateHoverButtonVisibility(forceImmediate: true);
    }

    private void OnEnable()
    {
        _boundsFitted = false;
        if (_controller == null)
            _controller = GetComponentInParent<GaussianSplatExhibitController>();
        _controller?.RegisterPart(this);
    }

    private void OnDisable()
    {
        _hoveringInteractors.Clear();
        _isXRHovered = false;
        _isDesktopHovered = false;
        _isButtonHovered = false;
        if (_hoverButtonRoot != null)
            _hoverButtonRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_hoverButtonRoot != null)
            Destroy(_hoverButtonRoot);
    }

    private void Update()
    {
        if (_mainCam == null)
            _mainCam = Camera.main;

        if (autoFitColliderToBounds && !_boundsFitted && SplatRenderer != null && SplatRenderer.HasValidRenderSetup)
        {
            FitColliderToSplatBounds();
        }

        // Hỗ trợ nhấn nút Trigger trên tay cầm VR khi đang trỏ tia vào bộ phận
        foreach (XRBaseInputInteractor interactor in _hoveringInteractors)
        {
            if (interactor != null && interactor.activateInput != null && interactor.activateInput.ReadWasPerformedThisFrame())
            {
                TriggerSelect();
                break;
            }
        }

        // Cập nhật ẩn/hiện và vị trí của Button ngay giữa bộ phận
        UpdateHoverButtonVisibility(forceImmediate: false);
        UpdateHoverButtonTransform();

        // Chuyển đổi mượt opacity và scale của Gaussian Splat
        if (SplatRenderer != null)
        {
            float speed = _controller != null ? _controller.highlightTransitionSpeed : 8f;
            float newOpacity = Mathf.Lerp(SplatRenderer.m_OpacityScale, _targetOpacity, Time.deltaTime * speed);
            float newScale = Mathf.Lerp(SplatRenderer.m_SplatScale, _targetScale, Time.deltaTime * speed);

            if (Mathf.Abs(newOpacity - SplatRenderer.m_OpacityScale) > 0.0005f ||
                Mathf.Abs(newScale - SplatRenderer.m_SplatScale) > 0.0005f)
            {
                SplatRenderer.m_OpacityScale = newOpacity;
                SplatRenderer.m_SplatScale = newScale;
                SplatRenderer.InvalidateTemporalHistory();
            }
        }
    }

    public void SetVisualState(bool selected, float targetOpacity, float targetScale)
    {
        _isSelected = selected;
        _targetOpacity = targetOpacity;
        _targetScale = targetScale;
        UpdateHoverButtonVisibility(forceImmediate: true);
    }

    public void SetDesktopHovered(bool hovered)
    {
        _isDesktopHovered = hovered;
        if (hovered)
            _lastHoveredTime = Time.time;
    }

    public void TriggerSelect()
    {
        if (Time.time - _lastSelectTime < 0.2f)
            return;

        _lastSelectTime = Time.time;
        if (_controller == null)
            _controller = GetComponentInParent<GaussianSplatExhibitController>();
        _controller?.TogglePartSelection(this);
    }

    public Bounds GetWorldBounds()
    {
        if (PartCollider != null)
            return PartCollider.bounds;
        return new Bounds(transform.position, Vector3.one * 0.5f);
    }

    private void FitColliderToSplatBounds()
    {
        Bounds b = SplatRenderer.localBounds;
        if (b.size.sqrMagnitude <= 0.000001f)
            return;

        Vector3 size = b.size + Vector3.one * (colliderPadding * 2f);
        size.x = Mathf.Max(size.x, minColliderSize);
        size.y = Mathf.Max(size.y, minColliderSize);
        size.z = Mathf.Max(size.z, minColliderSize);

        PartCollider.center = b.center;
        PartCollider.size = size;
        _boundsFitted = true;
    }

    private void SetupXRInteractable()
    {
        _xrInteractable = GetComponent<XRSimpleInteractable>();
        if (_xrInteractable == null)
            _xrInteractable = gameObject.AddComponent<XRSimpleInteractable>();

        if (!_xrInteractable.colliders.Contains(PartCollider))
            _xrInteractable.colliders.Add(PartCollider);

        _xrInteractable.selectEntered.RemoveListener(OnXRSelect);
        _xrInteractable.selectEntered.AddListener(OnXRSelect);
        _xrInteractable.activated.RemoveListener(OnXRActivate);
        _xrInteractable.activated.AddListener(OnXRActivate);
        _xrInteractable.hoverEntered.RemoveListener(OnXRHoverEnter);
        _xrInteractable.hoverEntered.AddListener(OnXRHoverEnter);
        _xrInteractable.hoverExited.RemoveListener(OnXRHoverExit);
        _xrInteractable.hoverExited.AddListener(OnXRHoverExit);
    }

    private void OnXRSelect(SelectEnterEventArgs args) => TriggerSelect();
    private void OnXRActivate(ActivateEventArgs args) => TriggerSelect();

    private void OnXRHoverEnter(HoverEnterEventArgs args)
    {
        if (args.interactorObject is XRBaseInputInteractor inputInteractor)
            _hoveringInteractors.Add(inputInteractor);

        _isXRHovered = true;
        _lastHoveredTime = Time.time;
    }

    private void OnXRHoverExit(HoverExitEventArgs args)
    {
        if (args.interactorObject is XRBaseInputInteractor inputInteractor)
            _hoveringInteractors.Remove(inputInteractor);

        _isXRHovered = _hoveringInteractors.Count > 0;
        if (!_isXRHovered)
            _lastHoveredTime = Time.time;
    }

    private void BuildHoverButton()
    {
        if (_hoverButtonRoot != null)
            Destroy(_hoverButtonRoot);

        // Không gắn làm con của model để tránh bị lật/biến dạng khi người dùng scale hoặc xoay ngược model 3DGS
        _hoverButtonRoot = new GameObject($"_PartHoverButton_{gameObject.name}");

        Canvas canvas = _hoverButtonRoot.AddComponent<Canvas>();
        canvas.renderMode = UnityEngine.RenderMode.WorldSpace;
        canvas.sortingOrder = 45;

        RectTransform canvasRect = _hoverButtonRoot.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(300f, 76f);
        canvasRect.localScale = Vector3.one * hoverButtonWorldScale;

        _hoverButtonRoot.AddComponent<GraphicRaycaster>();
        _hoverButtonRoot.AddComponent<TrackedDeviceGraphicRaycaster>();

        // Viền vàng đồng
        Image borderImg = _hoverButtonRoot.AddComponent<Image>();
        borderImg.color = new Color32(216, 168, 91, 245);

        // Nút bấm bên trong (nền nâu espresso bảo tàng)
        GameObject btnObj = new GameObject("Button", typeof(RectTransform));
        btnObj.transform.SetParent(_hoverButtonRoot.transform, false);
        RectTransform btnRect = btnObj.GetComponent<RectTransform>();
        btnRect.anchorMin = Vector2.zero;
        btnRect.anchorMax = Vector2.one;
        btnRect.offsetMin = new Vector2(3f, 3f);
        btnRect.offsetMax = new Vector2(-3f, -3f);

        Image btnBg = btnObj.AddComponent<Image>();
        btnBg.color = new Color32(36, 22, 15, 238);

        Button btn = btnObj.AddComponent<Button>();
        ColorBlock colors = btn.colors;
        colors.normalColor = Color.white;
        colors.highlightedColor = new Color(1.18f, 1.1f, 0.95f, 1f);
        colors.pressedColor = new Color(0.88f, 0.78f, 0.62f, 1f);
        btn.colors = colors;
        btn.onClick.AddListener(TriggerSelect);

        // Giữ button không bị tắt khi tia/chuột đang nằm trên chính button
        EventTrigger trigger = btnObj.AddComponent<EventTrigger>();
        var enterEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        enterEntry.callback.AddListener(_ =>
        {
            _isButtonHovered = true;
            _lastHoveredTime = Time.time;
        });
        trigger.triggers.Add(enterEntry);

        var exitEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerExit };
        exitEntry.callback.AddListener(_ =>
        {
            _isButtonHovered = false;
            _lastHoveredTime = Time.time;
        });
        trigger.triggers.Add(exitEntry);

        // Nội dung chữ tên bộ phận
        GameObject textObj = new GameObject("Label", typeof(RectTransform));
        textObj.transform.SetParent(btnObj.transform, false);
        RectTransform textRect = textObj.GetComponent<RectTransform>();
        textRect.anchorMin = Vector2.zero;
        textRect.anchorMax = Vector2.one;
        textRect.offsetMin = new Vector2(16f, 6f);
        textRect.offsetMax = new Vector2(-16f, -6f);

        Font font = (_controller != null && _controller.uiFont != null)
            ? _controller.uiFont
            : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        _hoverButtonText = textObj.AddComponent<Text>();
        _hoverButtonText.font = font;
        _hoverButtonText.fontSize = 26;
        _hoverButtonText.fontStyle = FontStyle.Bold;
        _hoverButtonText.alignment = TextAnchor.MiddleCenter;
        _hoverButtonText.horizontalOverflow = HorizontalWrapMode.Overflow;
        _hoverButtonText.color = new Color32(246, 220, 158, 255);
        _hoverButtonText.text = string.IsNullOrWhiteSpace(partTitle) ? gameObject.name : partTitle;

        // Tự co giãn chiều rộng theo độ dài tên bộ phận
        float preferredW = Mathf.Clamp(_hoverButtonText.preferredWidth + 56f, 200f, 520f);
        canvasRect.sizeDelta = new Vector2(preferredW, 74f);

        _hoverButtonRoot.SetActive(false);
    }

    private void UpdateHoverButtonVisibility(bool forceImmediate)
    {
        if (_hoverButtonRoot == null)
            return;

        bool canShow = showHoverButton && _boundsFitted && !(hideHoverButtonWhenSelected && _isSelected);
        bool activelyHovered = _isXRHovered || _isDesktopHovered || _isButtonHovered;

        if (activelyHovered)
            _lastHoveredTime = Time.time;

        bool shouldShow = canShow && (activelyHovered || (!forceImmediate && Time.time - _lastHoveredTime <= hoverHideDelay));

        if (_hoverButtonRoot.activeSelf != shouldShow)
        {
            if (shouldShow && _hoverButtonText != null)
            {
                string label = string.IsNullOrWhiteSpace(partTitle) ? gameObject.name : partTitle;
                if (_hoverButtonText.text != label)
                {
                    _hoverButtonText.text = label;
                    float preferredW = Mathf.Clamp(_hoverButtonText.preferredWidth + 56f, 200f, 520f);
                    _hoverButtonRoot.GetComponent<RectTransform>().sizeDelta = new Vector2(preferredW, 74f);
                }
            }

            _hoverButtonRoot.SetActive(shouldShow);
            if (shouldShow)
                UpdateHoverButtonTransform();
        }
    }

    private void UpdateHoverButtonTransform()
    {
        if (_hoverButtonRoot == null || !_hoverButtonRoot.activeSelf || _mainCam == null)
            return;

        Bounds b = GetWorldBounds();
        Vector3 center = b.center;
        Vector3 toCam = _mainCam.transform.position - center;

        if (toCam.sqrMagnitude > 0.0001f)
        {
            Vector3 dir = toCam.normalized;
            // Đẩy nút từ tâm ra sát mặt hướng về camera một chút để nằm ngay giữa góc nhìn mà không bị splat che
            Vector3 absDir = new Vector3(Mathf.Abs(dir.x), Mathf.Abs(dir.y), Mathf.Abs(dir.z));
            float projectedHalfDepth = Vector3.Dot(b.extents, absDir);
            _hoverButtonRoot.transform.position = center + dir * (projectedHalfDepth * 0.55f + hoverButtonPullTowardsCamera);
            _hoverButtonRoot.transform.rotation = Quaternion.LookRotation(-dir, Vector3.up);
        }
        else
        {
            _hoverButtonRoot.transform.position = center;
        }
    }
}
