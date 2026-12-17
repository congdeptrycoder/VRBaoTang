using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

public class GaussianSplatExhibitController : MonoBehaviour
{
    [Header("Hiệu ứng nổi bật bộ phận")]
    [Range(0.05f, 3f)]
    public float selectedOpacity = 1.25f;
    [Range(0.5f, 1.5f)]
    public float selectedSplatScale = 1.06f;

    [Range(0.05f, 1f)]
    public float dimmedOpacity = 0.14f;
    [Range(0.5f, 1.2f)]
    public float dimmedSplatScale = 0.92f;

    public float highlightTransitionSpeed = 8f;

    [Header("Tương tác chuột Desktop")]
    public float maxInteractDistance = 12f;

    [Header("Bảng thông tin 3D (World-Space UI)")]
    public bool autoCreateWorldInfoPanel = true;
    public Font uiFont;
    public Vector3 panelOffsetFromBoundsTop = new Vector3(0f, 0.25f, 0f);
    public float panelWorldScale = 0.0014f;
    public float panelPullTowardsCamera = 0.35f;

    [Header("Sự kiện tùy chỉnh (tùy chọn)")]
    public UnityEvent<GaussianSplatPartInteractable> onPartSelected;
    public UnityEvent onSelectionCleared;

    private readonly List<GaussianSplatPartInteractable> _parts = new List<GaussianSplatPartInteractable>();
    private GaussianSplatPartInteractable _selectedPart;
    private GaussianSplatPartInteractable _desktopHoveredPart;
    private Camera _mainCam;

    // World-Space Info Panel
    private GameObject _panelRoot;
    private Text _titleText;
    private Text _descriptionText;

    private void Awake()
    {
        RefreshParts();
    }

    private void Start()
    {
        RefreshParts();
        if (autoCreateWorldInfoPanel)
            BuildWorldInfoPanel();

        ApplyVisualStates();
    }

    private void OnDisable()
    {
        if (_panelRoot != null)
            _panelRoot.SetActive(false);
    }

    private void OnDestroy()
    {
        if (_panelRoot != null)
            Destroy(_panelRoot);
    }

    private void Update()
    {
        if (_mainCam == null)
            _mainCam = Camera.main;

        HandleDesktopMouse();
        HandleEscapeKey();
        UpdateInfoPanelTransform();
    }

    public void RegisterPart(GaussianSplatPartInteractable part)
    {
        if (part != null && !_parts.Contains(part))
            _parts.Add(part);
    }

    public void RefreshParts()
    {
        _parts.Clear();
        _parts.AddRange(GetComponentsInChildren<GaussianSplatPartInteractable>(true));
    }

    public void TogglePartSelection(GaussianSplatPartInteractable part)
    {
        if (part == null)
            return;

        if (_selectedPart == part)
            ClearSelection();
        else
            SelectPart(part);
    }

    public void SelectPart(GaussianSplatPartInteractable part)
    {
        _selectedPart = part;
        ApplyVisualStates();
        ShowInfoPanel(part);
        onPartSelected?.Invoke(part);
    }

    public void ClearSelection()
    {
        _selectedPart = null;
        ApplyVisualStates();
        if (_panelRoot != null)
            _panelRoot.SetActive(false);
        onSelectionCleared?.Invoke();
    }

    private void ApplyVisualStates()
    {
        bool hasSelection = _selectedPart != null;
        foreach (GaussianSplatPartInteractable part in _parts)
        {
            if (part == null) continue;

            if (!hasSelection)
            {
                part.SetVisualState(false, 1f, 1f);
            }
            else if (part == _selectedPart)
            {
                part.SetVisualState(true, selectedOpacity, selectedSplatScale);
            }
            else
            {
                part.SetVisualState(false, dimmedOpacity, dimmedSplatScale);
            }
        }
    }

    private void HandleEscapeKey()
    {
        Keyboard kb = Keyboard.current;
        if (_selectedPart != null && kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            ClearSelection();
        }
    }

    private void HandleDesktopMouse()
    {
        if (_mainCam == null)
            return;

        Mouse mouse = Mouse.current;
        if (mouse == null)
            return;

        // Không raycast xuyên qua nút bấm UI
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            SetDesktopHover(null);
            return;
        }

        Ray ray = _mainCam.ScreenPointToRay(mouse.position.ReadValue());
        GaussianSplatPartInteractable hitPart = RaycastClosestPart(ray);
        SetDesktopHover(hitPart);

        if (mouse.leftButton.wasPressedThisFrame && hitPart != null)
        {
            hitPart.TriggerSelect();
        }
    }

    private GaussianSplatPartInteractable RaycastClosestPart(Ray ray)
    {
        RaycastHit[] hits = Physics.RaycastAll(ray, maxInteractDistance);
        if (hits == null || hits.Length == 0)
            return null;

        Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));

        foreach (RaycastHit hit in hits)
        {
            GaussianSplatPartInteractable part = hit.collider.GetComponentInParent<GaussianSplatPartInteractable>();
            if (part != null && _parts.Contains(part))
                return part;
        }

        return null;
    }

    private void SetDesktopHover(GaussianSplatPartInteractable part)
    {
        if (_desktopHoveredPart == part)
            return;

        if (_desktopHoveredPart != null)
            _desktopHoveredPart.SetDesktopHovered(false);

        _desktopHoveredPart = part;

        if (_desktopHoveredPart != null)
            _desktopHoveredPart.SetDesktopHovered(true);
    }

    private void ShowInfoPanel(GaussianSplatPartInteractable part)
    {
        if (_panelRoot == null || part == null)
            return;

        _titleText.text = string.IsNullOrWhiteSpace(part.partTitle) ? part.name : part.partTitle;
        _descriptionText.text = string.IsNullOrWhiteSpace(part.partDescription)
            ? "Chưa có mô tả cho bộ phận này."
            : part.partDescription;

        _panelRoot.SetActive(true);
        UpdateInfoPanelTransform();
    }

    private void UpdateInfoPanelTransform()
    {
        if (_panelRoot == null || !_panelRoot.activeSelf || _selectedPart == null || _mainCam == null)
            return;

        Bounds b = _selectedPart.GetWorldBounds();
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

    private void BuildWorldInfoPanel()
    {
        if (_panelRoot != null)
            Destroy(_panelRoot);

        // Không gắn làm con của model để không bị ảnh hưởng khi người dùng thay đổi Scale/Flip của ngôi nhà
        _panelRoot = new GameObject($"3DGS_InfoPanel_{gameObject.name}");

        Canvas canvas = _panelRoot.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.sortingOrder = 50;

        RectTransform canvasRect = _panelRoot.GetComponent<RectTransform>();
        canvasRect.sizeDelta = new Vector2(560f, 340f);
        canvasRect.localScale = Vector3.one * panelWorldScale;

        _panelRoot.AddComponent<GraphicRaycaster>();
        _panelRoot.AddComponent<TrackedDeviceGraphicRaycaster>();

        Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Viền ngoài vàng đồng
        Image borderImg = _panelRoot.AddComponent<Image>();
        borderImg.color = new Color32(216, 168, 91, 240);

        // Nền nâu espresso bảo tàng bên trong
        GameObject inner = CreateUIObject("InnerBackground", _panelRoot.transform);
        RectTransform innerRect = inner.GetComponent<RectTransform>();
        innerRect.anchorMin = Vector2.zero;
        innerRect.anchorMax = Vector2.one;
        innerRect.offsetMin = new Vector2(4f, 4f);
        innerRect.offsetMax = new Vector2(-4f, -4f);
        Image bgImg = inner.AddComponent<Image>();
        bgImg.color = new Color32(36, 22, 15, 238);

        // Tiêu đề bộ phận
        GameObject titleObj = CreateUIObject("Title", inner.transform);
        RectTransform titleRect = titleObj.GetComponent<RectTransform>();
        titleRect.anchorMin = new Vector2(0f, 1f);
        titleRect.anchorMax = new Vector2(1f, 1f);
        titleRect.pivot = new Vector2(0.5f, 1f);
        titleRect.anchoredPosition = new Vector2(-24f, -20f);
        titleRect.sizeDelta = new Vector2(-90f, 52f);

        _titleText = titleObj.AddComponent<Text>();
        _titleText.font = font;
        _titleText.fontSize = 30;
        _titleText.fontStyle = FontStyle.Bold;
        _titleText.alignment = TextAnchor.MiddleLeft;
        _titleText.color = new Color32(242, 207, 134, 255);

        // Đường kẻ phân cách
        GameObject divider = CreateUIObject("Divider", inner.transform);
        RectTransform divRect = divider.GetComponent<RectTransform>();
        divRect.anchorMin = new Vector2(0f, 1f);
        divRect.anchorMax = new Vector2(1f, 1f);
        divRect.pivot = new Vector2(0.5f, 1f);
        divRect.anchoredPosition = new Vector2(0f, -78f);
        divRect.sizeDelta = new Vector2(-48f, 2f);
        Image divImg = divider.AddComponent<Image>();
        divImg.color = new Color32(216, 168, 91, 160);

        // Nội dung mô tả
        GameObject descObj = CreateUIObject("Description", inner.transform);
        RectTransform descRect = descObj.GetComponent<RectTransform>();
        descRect.anchorMin = new Vector2(0f, 0f);
        descRect.anchorMax = new Vector2(1f, 1f);
        descRect.offsetMin = new Vector2(26f, 24f);
        descRect.offsetMax = new Vector2(-26f, -92f);

        _descriptionText = descObj.AddComponent<Text>();
        _descriptionText.font = font;
        _descriptionText.fontSize = 22;
        _descriptionText.lineSpacing = 1.25f;
        _descriptionText.alignment = TextAnchor.UpperLeft;
        _descriptionText.color = new Color32(245, 238, 228, 255);

        // Nút Đóng (X) góc trên phải
        GameObject closeObj = CreateUIObject("CloseButton", inner.transform);
        RectTransform closeRect = closeObj.GetComponent<RectTransform>();
        closeRect.anchorMin = new Vector2(1f, 1f);
        closeRect.anchorMax = new Vector2(1f, 1f);
        closeRect.pivot = new Vector2(1f, 1f);
        closeRect.anchoredPosition = new Vector2(-18f, -18f);
        closeRect.sizeDelta = new Vector2(46f, 46f);

        Image closeBg = closeObj.AddComponent<Image>();
        closeBg.color = new Color32(130, 52, 38, 235);

        Button closeBtn = closeObj.AddComponent<Button>();
        closeBtn.onClick.AddListener(ClearSelection);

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

    private static GameObject CreateUIObject(string objName, Transform parent)
    {
        GameObject obj = new GameObject(objName, typeof(RectTransform));
        obj.transform.SetParent(parent, false);
        return obj;
    }
}
