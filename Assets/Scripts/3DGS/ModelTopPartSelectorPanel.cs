using System;
using System.Collections.Generic;
using GaussianSplatting.Runtime;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

/// <summary>
/// Bảng hiển thị & nút chọn bộ phận đặt nghiêng tại mỗi bàn Model_Top.
/// - Trong Edit Mode (Scene View): uiRoot luôn bật để hiển thị ngay trên scene.
/// - Trong Play Mode: tự động ẩn khi đứng xa, hiện khi người chơi đi lại gần Model_Top.
/// - Khi bấm nút bộ phận: làm nổi bật bộ phận đang xem và làm mờ các bộ phận khác.
/// </summary>
public class ModelTopPartSelectorPanel : MonoBehaviour
{
    [Serializable]
    public class PartButtonEntry
    {
        public string partTitle;
        [TextArea(2, 6)]
        public string partDescription;
        public Button button;
        public bool isResetAllButton;

        [Header("Tham chiếu bộ phận 3DGS")]
        public RongThapPartInteractable rongThapPart;
        public GaussianSplatPartInteractable exhibitPart;
        public GaussianSplatGrabbableExhibit grabbableExhibit;
        public GaussianSplatRenderer directSplatRenderer;

        [Tooltip("Tên bộ phận để tự động tìm nếu mô hình được đặt lên bàn sau (ví dụ: mai_nha, than_va_cot_nha, tuong_nha)")]
        public string autoBindPartName;
    }

    [Header("Khoảng cách hiển thị (mét)")]
    public Transform proximityAnchor;
    public float showDistance = 3.2f;
    public float hideDistance = 3.8f;
    public bool resetHighlightWhenLeaving = true;

    [Header("Tham chiếu Exhibit & UI")]
    public GameObject uiRoot;
    public RongThapAssemblyController rongThapController;
    public GaussianSplatExhibitController exhibitController;
    public Text screenHeaderText;
    public Text screenDescriptionText;
    public string defaultHeaderText = "Khám phá bộ phận";
    [TextArea(2, 6)]
    public string defaultDescriptionText = "Chọn một nút bên dưới để làm nổi bật từng bộ phận và làm mờ các phần còn lại.";
    public List<PartButtonEntry> partButtons = new List<PartButtonEntry>();

    [Header("Hiệu ứng nổi bật / làm mờ")]
    public float highlightedOpacity = 1.3f;
    public float dimmedOpacity = 0.14f;

    [Header("Màu nút")]
    public Color normalPartButtonColor = new Color32(168, 42, 42, 255);   // Đỏ đậm bảo tàng
    public Color activePartButtonColor = new Color32(216, 168, 91, 255);  // Vàng đồng khi đang chọn
    public Color resetButtonColor = new Color32(64, 42, 30, 255);         // Nâu espresso cho nút Xem toàn bộ
    public Color normalTextColor = new Color32(252, 244, 232, 255);
    public Color activeTextColor = new Color32(36, 22, 15, 255);

    private Transform _playerCam;
    private int _selectedIndex = -1;

    private void Start()
    {
        EnsureEventSystem();
        BindButtons();
        ApplyDefaultScreenText();
        UpdateButtonVisuals();

        if (Camera.main != null)
            _playerCam = Camera.main.transform;

        // Trong Play Mode: ẩn bảng nếu người chơi đang đứng xa, hiện ngay nếu đã đứng gần
        if (uiRoot != null)
        {
            bool startVisible = _playerCam != null && GetHorizontalDistanceToPlayer() <= showDistance;
            uiRoot.SetActive(startVisible);
        }
    }

    private void Update()
    {
        if (_playerCam == null || !_playerCam.gameObject.activeInHierarchy)
        {
            if (Camera.main != null)
                _playerCam = Camera.main.transform;
            else
                return;
        }

        float dist = GetHorizontalDistanceToPlayer();
        if (uiRoot != null)
        {
            if (!uiRoot.activeSelf && dist <= showDistance)
            {
                uiRoot.SetActive(true);
            }
            else if (uiRoot.activeSelf && dist > Mathf.Max(showDistance, hideDistance))
            {
                uiRoot.SetActive(false);
                if (resetHighlightWhenLeaving && _selectedIndex >= 0)
                    ClearSelection();
            }
        }

        Keyboard kb = Keyboard.current;
        if (_selectedIndex >= 0 && kb != null && kb.escapeKey.wasPressedThisFrame)
        {
            ClearSelection();
        }
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }

    private void BindButtons()
    {
        for (int i = 0; i < partButtons.Count; i++)
        {
            PartButtonEntry entry = partButtons[i];
            if (entry == null || entry.button == null)
                continue;

            int capturedIndex = i;
            entry.button.onClick.RemoveAllListeners();
            entry.button.onClick.AddListener(() => OnPartButtonClicked(capturedIndex));
        }
    }

    private float GetHorizontalDistanceToPlayer()
    {
        Vector3 anchorPos = proximityAnchor != null ? proximityAnchor.position : transform.position;
        float dx = anchorPos.x - _playerCam.position.x;
        float dz = anchorPos.z - _playerCam.position.z;
        return Mathf.Sqrt(dx * dx + dz * dz);
    }

    public void OnPartButtonClicked(int index)
    {
        if (index < 0 || index >= partButtons.Count)
            return;

        PartButtonEntry entry = partButtons[index];
        if (entry == null)
            return;

        if (entry.isResetAllButton || index == _selectedIndex)
        {
            ClearSelection();
            return;
        }

        TryLazyAutoBind(entry);

        _selectedIndex = index;
        ApplyScreenText(entry.partTitle, entry.partDescription);
        ApplyHighlightForEntry(entry);
        UpdateButtonVisuals();
    }

    public void ClearSelection()
    {
        _selectedIndex = -1;
        ApplyDefaultScreenText();

        if (rongThapController != null)
            rongThapController.ClearHighlightedPart();

        if (exhibitController != null)
            exhibitController.ClearSelection();

        foreach (PartButtonEntry entry in partButtons)
        {
            if (entry == null)
                continue;

            if (entry.grabbableExhibit != null)
                entry.grabbableExhibit.SetExternalOpacityMultiplier(1f);

            if (entry.directSplatRenderer != null)
            {
                entry.directSplatRenderer.m_OpacityScale = 1f;
                entry.directSplatRenderer.InvalidateTemporalHistory();
            }
        }

        UpdateButtonVisuals();
    }

    private void ApplyHighlightForEntry(PartButtonEntry selected)
    {
        // 1. Mô hình Nhà Rông Thấp (RongThapAssemblyController)
        if (rongThapController != null && selected.rongThapPart != null)
        {
            rongThapController.SetHighlightedPart(selected.rongThapPart);
            return;
        }

        // 2. Mô hình đa bộ phận chuẩn (GaussianSplatExhibitController, ví dụ high_house)
        if (exhibitController != null && selected.exhibitPart != null)
        {
            exhibitController.SelectPart(selected.exhibitPart);
            return;
        }

        // 3. Mô hình GaussianSplatGrabbableExhibit (ví dụ House_3DGS_Table3)
        if (selected.grabbableExhibit != null)
        {
            foreach (PartButtonEntry entry in partButtons)
            {
                if (entry == null || entry.grabbableExhibit == null)
                    continue;

                float mult = entry == selected ? highlightedOpacity : dimmedOpacity;
                entry.grabbableExhibit.SetExternalOpacityMultiplier(mult);
            }
            return;
        }

        // 4. Trực tiếp các GaussianSplatRenderer
        if (selected.directSplatRenderer != null)
        {
            foreach (PartButtonEntry entry in partButtons)
            {
                if (entry == null || entry.directSplatRenderer == null)
                    continue;

                entry.directSplatRenderer.m_OpacityScale = entry == selected ? highlightedOpacity : dimmedOpacity;
                entry.directSplatRenderer.InvalidateTemporalHistory();
            }
        }
    }

    private void TryLazyAutoBind(PartButtonEntry entry)
    {
        if (entry == null || string.IsNullOrEmpty(entry.autoBindPartName))
            return;

        if (exhibitController == null)
        {
            Vector3 anchorPos = proximityAnchor != null ? proximityAnchor.position : transform.position;
            GaussianSplatExhibitController[] controllers = FindObjectsByType<GaussianSplatExhibitController>(FindObjectsSortMode.None);
            float bestDist = 2.5f;
            foreach (GaussianSplatExhibitController ctrl in controllers)
            {
                if (ctrl == null) continue;
                Vector3 d = ctrl.transform.position - anchorPos;
                d.y = 0f;
                if (d.magnitude < bestDist)
                {
                    bestDist = d.magnitude;
                    exhibitController = ctrl;
                }
            }
        }

        if (exhibitController != null && entry.exhibitPart == null)
        {
            GaussianSplatPartInteractable[] parts = exhibitController.GetComponentsInChildren<GaussianSplatPartInteractable>(true);
            foreach (GaussianSplatPartInteractable p in parts)
            {
                if (p != null && p.name.IndexOf(entry.autoBindPartName, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    entry.exhibitPart = p;
                    break;
                }
            }
        }
    }

    private void ApplyDefaultScreenText()
    {
        ApplyScreenText(defaultHeaderText, defaultDescriptionText);
    }

    private void ApplyScreenText(string header, string description)
    {
        if (screenHeaderText != null)
            screenHeaderText.text = string.IsNullOrWhiteSpace(header) ? defaultHeaderText : header;

        if (screenDescriptionText != null)
            screenDescriptionText.text = string.IsNullOrWhiteSpace(description) ? defaultDescriptionText : description;
    }

    private void UpdateButtonVisuals()
    {
        for (int i = 0; i < partButtons.Count; i++)
        {
            PartButtonEntry entry = partButtons[i];
            if (entry == null || entry.button == null)
                continue;

            bool isSelected = (i == _selectedIndex) && !entry.isResetAllButton;
            Color bgColor = entry.isResetAllButton
                ? resetButtonColor
                : (isSelected ? activePartButtonColor : normalPartButtonColor);
            Color txtColor = isSelected ? activeTextColor : normalTextColor;

            if (entry.button.image != null)
                entry.button.image.color = bgColor;

            Text label = entry.button.GetComponentInChildren<Text>(true);
            if (label != null)
                label.color = txtColor;
        }
    }
}
