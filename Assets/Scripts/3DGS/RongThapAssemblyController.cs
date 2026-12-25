using GaussianSplatting.Runtime;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public class RongThapAssemblyController : MonoBehaviour
{
    [Header("Thông tin hiện vật")]
    public string exhibitTitle = "Mô hình Nhà Rông thấp (3DGS)";
    [TextArea(4, 10)]
    public string exhibitDescription =
        "Mô hình nhà Rông thấp truyền thống tái tạo bằng công nghệ 3D Gaussian Splatting (3DGS), " +
        "gồm phần tổng thể (rong_thap) và hai bộ phận tách rời: mái nhà (mai) và thân/sàn (than).\n\n" +
        "• Nhấc mái hoặc thân ra: rong_thap tự động ẩn để nhìn rõ cấu trúc bên trong.\n" +
        "• Thả mái/thân: hiệu ứng vật cứng rơi xuống bàn → bật ra → rơi xuống sàn.\n" +
        "• Đặt lại: đưa thân lại gần bàn Model_Top_2 để hút nhẹ vào đúng chỗ; sau đó đưa mái lại gần thân để hút khớp (không hút nếu thân đang dưới đất).\n" +
        "• VR: Bóp Grip để nhấc/xoay/di chuyển. Chuột: Giữ trái kéo, cuộn đẩy gần/xa, Shift+kéo (Q/E) xoay, R đặt lại, T ẩn/hiện rong_thap.";

    [Header("Tham chiếu các bộ phận")]
    public GaussianSplatRenderer rongThapRenderer;
    public RongThapPartInteractable maiPart;
    public RongThapPartInteractable thanPart;

    [Header("Tách rời & Ẩn/Hiện rong_thap")]
    [Tooltip("Khoảng cách (m) bộ phận dịch chuyển khỏi vị trí gốc để coi như đã nhấc ra")]
    public float detachDistanceThreshold = 0.06f;
    [Tooltip("Góc xoay (độ) bộ phận lệch khỏi vị trí gốc để coi như đã nhấc ra")]
    public float detachAngleThreshold = 8f;
    [Tooltip("Khoảng cách tối đa từ camera để dùng phím tắt R / T / I")]
    public float shortcutNearbyDistance = 6.0f;

    [Header("Bảng thông tin 3D (World-Space UI)")]
    public bool autoCreateWorldInfoPanel = true;
    public Font uiFont;
    public float panelWorldScale = 0.0013f;
    public Vector3 panelOffsetFromTop = new Vector3(0f, 0.24f, 0f);
    public float panelPullTowardsCamera = 0.30f;

    [Header("Nổi bật / làm mờ bộ phận khi xem từ bảng điều khiển")]
    public float highlightPartOpacity = 1.3f;
    public float dimmedPartOpacity = 0.14f;

    public bool IsMaiDetached { get; private set; }
    public bool IsRongThapVisible => _rongThapVisible;
    public RongThapPartInteractable HighlightedPart => _highlightedPart;

    private Camera _mainCam;
    private bool _manualForceHideRongThap;
    private bool _rongThapVisible = true;
    private bool _stateInitialized;
    private bool _isInfoOpen;
    private RongThapPartInteractable _highlightedPart;

    private Vector3 _maiHomeWorldPos;
    private Quaternion _maiHomeWorldRot;
    private Vector3 _thanHomeWorldPos;
    private Quaternion _thanHomeWorldRot;

    private GameObject _panelRoot;
    private Text _toggleBtnLabel;
    private Text _liftBtnLabel;

    private void Awake()
    {
        if (maiPart != null)
            maiPart.controller = this;
        if (thanPart != null)
            thanPart.controller = this;

        CacheHomeTransforms();
    }

    private void Start()
    {
        CacheHomeTransforms();

        if (autoCreateWorldInfoPanel)
            BuildWorldInfoPanel();

        // Mặc định ban đầu: hiển thị rong_thap tổng thể, ẩn mai + than (opacity = 0, không double-render và không reload khi tách rời)
        ApplyVisibilityState(showRongThap: true, force: true);
        _stateInitialized = true;
    }

    private void OnDestroy()
    {
        if (_panelRoot != null)
            Destroy(_panelRoot);
    }

    private void CacheHomeTransforms()
    {
        if (maiPart != null)
        {
            _maiHomeWorldPos = maiPart.transform.position;
            _maiHomeWorldRot = maiPart.transform.rotation;
            maiPart.SetHomePose(_maiHomeWorldPos, _maiHomeWorldRot);
        }

        if (thanPart != null)
        {
            _thanHomeWorldPos = thanPart.transform.position;
            _thanHomeWorldRot = thanPart.transform.rotation;
            thanPart.SetHomePose(_thanHomeWorldPos, _thanHomeWorldRot);
        }
    }

    private void Update()
    {
        if (_mainCam == null)
            _mainCam = Camera.main;

        bool maiAtHome = IsPartSeatedAtHome(maiPart, _maiHomeWorldPos, _maiHomeWorldRot);
        bool thanAtHome = IsPartSeatedAtHome(thanPart, _thanHomeWorldPos, _thanHomeWorldRot);

        IsMaiDetached = !(maiAtHome && thanAtHome);

        bool shouldShowRongThap = !IsMaiDetached && !_manualForceHideRongThap && _highlightedPart == null;
        if (!_stateInitialized || shouldShowRongThap != _rongThapVisible)
        {
            ApplyVisibilityState(shouldShowRongThap, force: false);
        }

        HandleShortcuts();
        UpdateInfoPanelTransform();
        UpdatePanelButtonLabels();
    }

    public bool IsThanSeatedOnTable()
    {
        return thanPart == null || IsPartSeatedAtHome(thanPart, _thanHomeWorldPos, _thanHomeWorldRot);
    }

    /// <summary>
    /// Quy tắc hút nam châm:
    /// - Thân (than): luôn được phép hút nhẹ về lại vị trí gốc trên bàn Model_Top_2.
    /// - Mái (mai): CHỈ hút nhẹ vào thân khi thân ĐANG NẰM ĐÚNG TRÊN BÀN (không hút nếu thân đang dưới đất hoặc bị nhấc đi).
    /// </summary>
    public bool CanMagnetSnap(RongThapPartInteractable part)
    {
        if (part == null)
            return false;

        if (part == thanPart)
            return true;

        if (part == maiPart)
            return IsThanSeatedOnTable();

        return true;
    }

    /// <summary>
    /// Collider bỏ qua khi phần kia đang hút khớp vào đúng vị trí (để không bị đẩy dội ra khi mái lồng vào mép trên của thân).
    /// </summary>
    public Collider GetSnapIgnoreCollider(RongThapPartInteractable part)
    {
        if (part == maiPart && thanPart != null && IsThanSeatedOnTable())
            return thanPart.PartCollider;
        if (part == thanPart && maiPart != null && IsPartSeatedAtHome(maiPart, _maiHomeWorldPos, _maiHomeWorldRot))
            return maiPart.PartCollider;
        return null;
    }

    private bool IsPartSeatedAtHome(RongThapPartInteractable part, Vector3 homePos, Quaternion homeRot)
    {
        if (part == null)
            return true;
        if (part.IsGrabbed || part.IsPhysicsReleased)
            return false;

        float dist = Vector3.Distance(part.transform.position, homePos);
        float ang = Quaternion.Angle(part.transform.rotation, homeRot);
        return dist <= detachDistanceThreshold && ang <= detachAngleThreshold;
    }

    public void NotifyPartGrabStarted(RongThapPartInteractable part)
    {
        _highlightedPart = null;
        IsMaiDetached = true;
        ApplyVisibilityState(showRongThap: false, force: true);
    }

    public void NotifyPartSnappedOrReset(RongThapPartInteractable part)
    {
        bool maiAtHome = IsPartSeatedAtHome(maiPart, _maiHomeWorldPos, _maiHomeWorldRot);
        bool thanAtHome = IsPartSeatedAtHome(thanPart, _thanHomeWorldPos, _thanHomeWorldRot);

        if (maiAtHome && thanAtHome)
        {
            IsMaiDetached = false;
            _manualForceHideRongThap = false;
            ApplyVisibilityState(showRongThap: true, force: false);
        }
        else
        {
            IsMaiDetached = true;
            ApplyVisibilityState(showRongThap: false, force: false);
        }
    }

    // Giữ tên tương thích ngược
    public void NotifyPartResetCompleted(RongThapPartInteractable part) => NotifyPartSnappedOrReset(part);

    public void ApplyVisibilityState(bool showRongThap, bool force)
    {
        if (!force && _stateInitialized && _rongThapVisible == showRongThap)
            return;

        _rongThapVisible = showRongThap;

        float rongOpacity = showRongThap ? 1f : 0f;
        float partsOpacity = showRongThap ? 0f : 1f;

        if (rongThapRenderer != null)
        {
            rongThapRenderer.m_OpacityScale = rongOpacity;
            rongThapRenderer.InvalidateTemporalHistory();
        }

        if (_highlightedPart != null && !showRongThap)
        {
            if (maiPart != null)
                maiPart.SetBaseOpacity(_highlightedPart == maiPart ? highlightPartOpacity : dimmedPartOpacity);
            if (thanPart != null)
                thanPart.SetBaseOpacity(_highlightedPart == thanPart ? highlightPartOpacity : dimmedPartOpacity);
        }
        else
        {
            if (maiPart != null)
                maiPart.SetBaseOpacity(partsOpacity);

            if (thanPart != null)
                thanPart.SetBaseOpacity(partsOpacity);
        }

        if (showRongThap)
            _manualForceHideRongThap = false;
    }

    public void SetHighlightedPart(RongThapPartInteractable part)
    {
        if (part == null)
        {
            ClearHighlightedPart();
            return;
        }

        _highlightedPart = part;
        _rongThapVisible = false;

        if (rongThapRenderer != null)
        {
            rongThapRenderer.m_OpacityScale = 0f;
            rongThapRenderer.InvalidateTemporalHistory();
        }

        if (maiPart != null)
            maiPart.SetBaseOpacity(part == maiPart ? highlightPartOpacity : dimmedPartOpacity);

        if (thanPart != null)
            thanPart.SetBaseOpacity(part == thanPart ? highlightPartOpacity : dimmedPartOpacity);
    }

    public void ClearHighlightedPart()
    {
        _highlightedPart = null;
        bool shouldShowRongThap = !IsMaiDetached && !_manualForceHideRongThap;
        ApplyVisibilityState(shouldShowRongThap, force: true);
    }

    public void ToggleRongThapManual()
    {
        if (IsMaiDetached)
        {
            ResetAllParts();
            return;
        }

        _manualForceHideRongThap = !_manualForceHideRongThap;
        ApplyVisibilityState(!_manualForceHideRongThap, force: true);
    }

    public void LiftAndDropMaiDemo()
    {
        if (maiPart == null)
            return;

        IsMaiDetached = true;
        ApplyVisibilityState(showRongThap: false, force: true);
        maiPart.TriggerLiftAndDropDemo();
    }

    public void ResetAllParts()
    {
        _highlightedPart = null;
        IsMaiDetached = false;
        _manualForceHideRongThap = false;

        if (thanPart != null)
            thanPart.ResetToHome();

        if (maiPart != null)
            maiPart.ResetToHome();

        ApplyVisibilityState(showRongThap: true, force: true);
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
                UpdateInfoPanelTransform();
        }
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

        if (!IsUserFocused())
            return;

        if (kb.rKey.wasPressedThisFrame)
        {
            ResetAllParts();
        }
        else if (kb.tKey.wasPressedThisFrame)
        {
            ToggleRongThapManual();
        }
        else if (kb.iKey.wasPressedThisFrame)
        {
            ToggleInfoPanel();
        }
    }

    private bool IsUserFocused()
    {
        if (_isInfoOpen)
            return true;
        if (maiPart != null && (maiPart.IsHovered || maiPart.IsGrabbed))
            return true;
        if (thanPart != null && (thanPart.IsHovered || thanPart.IsGrabbed))
            return true;

        if (_mainCam != null)
        {
            float d = Vector3.Distance(_mainCam.transform.position, transform.position + Vector3.up * 0.7f);
            return d <= shortcutNearbyDistance;
        }

        return false;
    }

    private void UpdatePanelButtonLabels()
    {
        if (_toggleBtnLabel != null)
            _toggleBtnLabel.text = _rongThapVisible ? "Ẩn Rong Thấp (T)" : "Hiện Rong Thấp (T)";
        if (_liftBtnLabel != null)
            _liftBtnLabel.text = "Thả thử mái";
    }

    private void UpdateInfoPanelTransform()
    {
        if (_panelRoot == null || !_panelRoot.activeSelf || _mainCam == null)
            return;

        Vector3 topAnchor = transform.position + new Vector3(0f, 1.45f, 0f) + panelOffsetFromTop;
        if (thanPart != null && thanPart.PartCollider != null && IsThanSeatedOnTable())
        {
            Bounds tb = thanPart.PartCollider.bounds;
            topAnchor.x = tb.center.x;
            topAnchor.z = tb.center.z;
        }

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

    private Font ResolveFont()
    {
        return uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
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
        canvasRect.sizeDelta = new Vector2(640f, 420f);
        canvasRect.localScale = Vector3.one * panelWorldScale;

        _panelRoot.AddComponent<GraphicRaycaster>();
        _panelRoot.AddComponent<TrackedDeviceGraphicRaycaster>();

        Font font = ResolveFont();

        _panelRoot.AddComponent<Image>().color = new Color32(216, 168, 91, 245);

        GameObject inner = CreateUIObject("InnerBackground", _panelRoot.transform);
        RectTransform innerRect = inner.GetComponent<RectTransform>();
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(4f, 4f);
        innerRect.offsetMax = new Vector2(-4f, -4f);
        inner.AddComponent<Image>().color = new Color32(36, 22, 15, 242);

        GameObject titleObj = CreateUIObject("Title", inner.transform);
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(-28f, -18f);
        titleRect.sizeDelta = new Vector2(-96f, 52f);
        Text titleText = titleObj.AddComponent<Text>();
        titleText.font = font;
        titleText.fontSize = 27;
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
        divider.AddComponent<Image>().color = new Color32(216, 168, 91, 165);

        GameObject descObj = CreateUIObject("Description", inner.transform);
        RectTransform descRect = descObj.GetComponent<RectTransform>();
        descRect.anchorMin = new Vector2(0f, 0f);
        descRect.anchorMax = new Vector2(1f, 1f);
        descRect.offsetMin = new Vector2(26f, 82f);
        descRect.offsetMax = new Vector2(-26f, -86f);
        Text descText = descObj.AddComponent<Text>();
        descText.font = font;
        descText.fontSize = 18;
        descText.lineSpacing = 1.24f;
        descText.alignment = TextAnchor.UpperLeft;
        descText.color = new Color32(245, 238, 228, 255);
        descText.text = exhibitDescription;

        CreateActionButton(inner.transform, font, "ResetButton", new Vector2(24f, 18f), new Vector2(180f, 46f),
            new Color32(106, 77, 42, 240), "Đặt lại (R)", out _, ResetAllParts);

        CreateActionButton(inner.transform, font, "ToggleButton", new Vector2(216f, 18f), new Vector2(210f, 46f),
            new Color32(72, 92, 108, 240), "Ẩn Rong Thấp (T)", out _toggleBtnLabel, ToggleRongThapManual);

        CreateActionButton(inner.transform, font, "LiftDropButton", new Vector2(438f, 18f), new Vector2(170f, 46f),
            new Color32(124, 68, 38, 240), "Thả thử mái", out _liftBtnLabel, LiftAndDropMaiDemo);

        GameObject closeObj = CreateUIObject("CloseButton", inner.transform);
        RectTransform closeRect = closeObj.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-18f, -18f);
        closeRect.sizeDelta = new Vector2(46f, 46f);
        closeObj.AddComponent<Image>().color = new Color32(130, 52, 38, 240);
        closeObj.AddComponent<Button>().onClick.AddListener(() => SetInfoPanelVisible(false));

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

    private static void CreateActionButton(
        Transform parent,
        Font font,
        string name,
        Vector2 anchoredPos,
        Vector2 size,
        Color32 bgColor,
        string text,
        out Text labelRef,
        UnityEngine.Events.UnityAction onClick)
    {
        GameObject btnObj = CreateUIObject(name, parent);
        RectTransform rect = btnObj.GetComponent<RectTransform>();
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.zero;
        rect.pivot = Vector2.zero;
        rect.anchoredPosition = anchoredPos;
        rect.sizeDelta = size;
        btnObj.AddComponent<Image>().color = bgColor;
        btnObj.AddComponent<Button>().onClick.AddListener(onClick);

        GameObject labelObj = CreateUIObject("Label", btnObj.transform);
        RectTransform labelRect = labelObj.GetComponent<RectTransform>();
        labelRect.anchorMin = Vector2.zero;
        labelRect.anchorMax = Vector2.one;
        labelRect.offsetMin = new Vector2(6f, 2f);
        labelRect.offsetMax = new Vector2(-6f, -2f);
        labelRef = labelObj.AddComponent<Text>();
        labelRef.font = font;
        labelRef.fontSize = 18;
        labelRef.fontStyle = FontStyle.Bold;
        labelRef.alignment = TextAnchor.MiddleCenter;
        labelRef.color = new Color32(252, 238, 204, 255);
        labelRef.text = text;
    }

    private static GameObject CreateUIObject(string objName, Transform parent)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }
}
