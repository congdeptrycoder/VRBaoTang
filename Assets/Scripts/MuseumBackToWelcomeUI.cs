using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Tạo nút Back (Quay lại) ở góc trên bên trái trong SampleScene
/// để người chơi quay về WelcomeScene và bắt đầu trải nghiệm lại từ đầu.
/// </summary>
public class MuseumBackToWelcomeUI : MonoBehaviour
{
    [Header("Cấu hình Scene & Font")]
    public string welcomeSceneName = "WelcomeScene";
    public string buttonLabel = "← Quay lại";
    public Font uiFont;

    private bool _isLoading;
    private GameObject _canvasObj;

    private void Start()
    {
        EnsureEventSystem();
        BuildBackButtonUI();
    }

    private void OnDestroy()
    {
        if (_canvasObj != null)
            Destroy(_canvasObj);
    }

    private void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null)
            return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildBackButtonUI()
    {
        _canvasObj = new GameObject("BackToWelcomeCanvas");
        Canvas canvas = _canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 95;

        CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        _canvasObj.AddComponent<GraphicRaycaster>();

        Font font = uiFont != null ? uiFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Viền vàng đồng ở góc trên bên trái
        GameObject borderObj = CreateUIObject("BackButtonBorder", _canvasObj.transform);
        RectTransform borderRt = borderObj.GetComponent<RectTransform>();
        borderRt.anchorMin = new Vector2(0f, 1f);
        borderRt.anchorMax = new Vector2(0f, 1f);
        borderRt.pivot = new Vector2(0f, 1f);
        borderRt.anchoredPosition = new Vector2(28f, -28f);
        borderRt.sizeDelta = new Vector2(210f, 58f);

        Image borderImg = borderObj.AddComponent<Image>();
        borderImg.color = new Color32(214, 173, 122, 235);

        // Nút bấm bên trong
        GameObject btnObj = CreateUIObject("BackButton", borderObj.transform);
        RectTransform btnRt = btnObj.GetComponent<RectTransform>();
        btnRt.anchorMin = Vector2.zero;
        btnRt.anchorMax = Vector2.one;
        btnRt.offsetMin = new Vector2(2f, 2f);
        btnRt.offsetMax = new Vector2(-2f, -2f);

        Image btnImg = btnObj.AddComponent<Image>();
        btnImg.color = Color.white;

        Button btn = btnObj.AddComponent<Button>();
        btn.targetGraphic = btnImg;
        ColorBlock colors = btn.colors;
        colors.normalColor = new Color32(56, 35, 23, 235);       // #382317 Rich Walnut Brown
        colors.highlightedColor = new Color32(138, 86, 41, 255); // #8A5629 Warm Chestnut
        colors.pressedColor = new Color32(104, 62, 27, 255);     // #683E1B Deep Roast
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.1f;
        btn.colors = colors;
        btn.onClick.AddListener(OnBackClicked);

        GameObject labelObj = CreateUIObject("Label", btnObj.transform);
        RectTransform labelRt = labelObj.GetComponent<RectTransform>();
        labelRt.anchorMin = Vector2.zero;
        labelRt.anchorMax = Vector2.one;
        labelRt.offsetMin = Vector2.zero;
        labelRt.offsetMax = Vector2.zero;

        Text labelText = labelObj.AddComponent<Text>();
        labelText.text = buttonLabel;
        labelText.font = font;
        labelText.fontSize = 24;
        labelText.fontStyle = FontStyle.Bold;
        labelText.alignment = TextAnchor.MiddleCenter;
        labelText.color = new Color32(250, 243, 232, 255);
    }

    public void OnBackClicked()
    {
        if (_isLoading)
            return;

        _isLoading = true;
        Time.timeScale = 1f;
        AudioListener.pause = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // Tắt báo động nếu đang kêu để khôi phục ánh sáng trước khi chuyển scene
        HighHouseDropAlarm alarm = FindFirstObjectByType<HighHouseDropAlarm>();
        if (alarm != null && alarm.IsAlarmActive)
            alarm.StopAlarm();

        SceneManager.LoadScene(welcomeSceneName, LoadSceneMode.Single);
    }

    private static GameObject CreateUIObject(string objName, Transform parent)
    {
        GameObject go = new GameObject(objName, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }
}
