using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Inputs.Simulation;

public class WelcomeScreenUI : MonoBehaviour
{
    [Header("Font & Scene")]
    public Font montserratFont;
    public string targetSceneName = "SampleScene";

    [Header("Content")]
    public string projectTitle = "Bảo tàng số";
    public string subTitle = "Bảo tàng Dân tộc học Việt Nam";
    public string regionText = "Khu vực Môn - Khơ Me ( Trường Sơn - Tây Nguyên )";
    public string buttonLabel = "Trải nghiệm";

    private GameObject _hiddenSimulator;
    private bool _isLoading;

    private void Start()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        HideSimulatorIfPresent();
        EnsureEventSystem();
        BuildUI();
    }

    private void Update()
    {
        if (_isLoading)
            return;

        Keyboard kb = Keyboard.current;
        if (kb != null && (kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame))
        {
            OnExperienceClicked();
        }
    }

    private void HideSimulatorIfPresent()
    {
        if (XRInteractionSimulator.instance != null)
        {
            _hiddenSimulator = XRInteractionSimulator.instance.gameObject;
            if (_hiddenSimulator.activeSelf)
                _hiddenSimulator.SetActive(false);
        }
    }

    private void EnsureEventSystem()
    {
        EventSystem existing = FindFirstObjectByType<EventSystem>();
        if (existing != null)
            return;

        GameObject esObj = new GameObject("EventSystem");
        esObj.AddComponent<EventSystem>();
        esObj.AddComponent<InputSystemUIInputModule>();
    }

    private void BuildUI()
    {
        // Canvas
        GameObject canvasObj = new GameObject("WelcomeCanvas");
        Canvas canvas = canvasObj.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;

        CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        canvasObj.AddComponent<GraphicRaycaster>();

        Font font = montserratFont != null ? montserratFont : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        // Full-screen rich dark museum brown background
        GameObject bg = CreateUIObject("Background", canvasObj.transform);
        StretchFull(bg.GetComponent<RectTransform>());
        Image bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color32(36, 22, 15, 255); // #24160F Deep Espresso Brown

        // Outer subtle decorative border frame
        GameObject outerFrame = CreateUIObject("OuterFrame", bg.transform);
        RectTransform outerRt = outerFrame.GetComponent<RectTransform>();
        outerRt.anchorMin = Vector2.zero;
        outerRt.anchorMax = Vector2.one;
        outerRt.offsetMin = new Vector2(48f, 48f);
        outerRt.offsetMax = new Vector2(-48f, -48f);
        Image outerImg = outerFrame.AddComponent<Image>();
        outerImg.color = new Color32(196, 154, 108, 45); // Subtle bronze line

        GameObject innerBg = CreateUIObject("InnerBackground", outerFrame.transform);
        RectTransform innerBgRt = innerBg.GetComponent<RectTransform>();
        innerBgRt.anchorMin = Vector2.zero;
        innerBgRt.anchorMax = Vector2.one;
        innerBgRt.offsetMin = new Vector2(2f, 2f);
        innerBgRt.offsetMax = new Vector2(-2f, -2f);
        Image innerBgImg = innerBg.AddComponent<Image>();
        innerBgImg.color = new Color32(43, 27, 18, 255); // #2B1B12 Warm Espresso

        // Center museum card border
        GameObject cardBorder = CreateUIObject("CardBorder", innerBg.transform);
        RectTransform cardBorderRt = cardBorder.GetComponent<RectTransform>();
        cardBorderRt.anchorMin = new Vector2(0.5f, 0.5f);
        cardBorderRt.anchorMax = new Vector2(0.5f, 0.5f);
        cardBorderRt.sizeDelta = new Vector2(1240f, 640f);
        Image cardBorderImg = cardBorder.AddComponent<Image>();
        cardBorderImg.color = new Color32(196, 154, 108, 160); // #C49A6C Antique Bronze

        // Center card panel
        GameObject card = CreateUIObject("CardPanel", cardBorder.transform);
        RectTransform cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = Vector2.zero;
        cardRt.anchorMax = Vector2.one;
        cardRt.offsetMin = new Vector2(2f, 2f);
        cardRt.offsetMax = new Vector2(-2f, -2f);
        Image cardImg = card.AddComponent<Image>();
        cardImg.color = new Color32(56, 35, 23, 255); // #382317 Rich Walnut Brown

        // Top bronze accent bar
        GameObject topAccent = CreateUIObject("TopAccent", card.transform);
        RectTransform topAccentRt = topAccent.GetComponent<RectTransform>();
        topAccentRt.anchorMin = new Vector2(0.5f, 1f);
        topAccentRt.anchorMax = new Vector2(0.5f, 1f);
        topAccentRt.anchoredPosition = new Vector2(0f, -72f);
        topAccentRt.sizeDelta = new Vector2(140f, 4f);
        topAccent.AddComponent<Image>().color = new Color32(204, 158, 102, 255);

        // Main Title: "Bảo tàng số"
        CreateText(
            "TitleText",
            card.transform,
            projectTitle,
            font,
            78,
            FontStyle.Bold,
            new Color32(250, 243, 232, 255), // Warm Ivory
            new Vector2(0f, 145f),
            new Vector2(1100f, 110f)
        );

        // Subtitle: "Bảo tàng Dân tộc học Việt Nam"
        CreateText(
            "SubtitleText",
            card.transform,
            subTitle,
            font,
            36,
            FontStyle.Normal,
            new Color32(228, 196, 156, 255), // Warm Sand Gold
            new Vector2(0f, 48f),
            new Vector2(1100f, 64f)
        );

        // Subtle divider line
        GameObject divider = CreateUIObject("Divider", card.transform);
        RectTransform divRt = divider.GetComponent<RectTransform>();
        divRt.anchorMin = new Vector2(0.5f, 0.5f);
        divRt.anchorMax = new Vector2(0.5f, 0.5f);
        divRt.anchoredPosition = new Vector2(0f, -8f);
        divRt.sizeDelta = new Vector2(460f, 2f);
        divider.AddComponent<Image>().color = new Color32(196, 154, 108, 110);

        // Region text: "Khu vực Môn - Khơ Me ( Trường Sơn - Tây Nguyên )"
        CreateText(
            "RegionText",
            card.transform,
            regionText,
            font,
            26,
            FontStyle.Normal,
            new Color32(209, 184, 154, 255), // Soft Parchment
            new Vector2(0f, -62f),
            new Vector2(1120f, 60f)
        );

        // Experience Button border
        GameObject btnBorder = CreateUIObject("ButtonBorder", card.transform);
        RectTransform btnBorderRt = btnBorder.GetComponent<RectTransform>();
        btnBorderRt.anchorMin = new Vector2(0.5f, 0.5f);
        btnBorderRt.anchorMax = new Vector2(0.5f, 0.5f);
        btnBorderRt.anchoredPosition = new Vector2(0f, -182f);
        btnBorderRt.sizeDelta = new Vector2(328f, 84f);
        btnBorder.AddComponent<Image>().color = new Color32(214, 173, 122, 230);

        // Experience Button: "Trải nghiệm"
        GameObject btnObj = CreateUIObject("ExperienceButton", btnBorder.transform);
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
        colors.normalColor = new Color32(138, 86, 41, 255);      // #8A5629 Warm Chestnut Brown
        colors.highlightedColor = new Color32(168, 107, 53, 255); // #A86B35 Lighter Bronze
        colors.pressedColor = new Color32(104, 62, 27, 255);      // #683E1B Deep Roast
        colors.selectedColor = colors.highlightedColor;
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.12f;
        btn.colors = colors;
        btn.onClick.AddListener(OnExperienceClicked);

        GameObject btnLabelObj = CreateUIObject("Label", btnObj.transform);
        StretchFull(btnLabelObj.GetComponent<RectTransform>());
        Text btnText = btnLabelObj.AddComponent<Text>();
        btnText.text = buttonLabel;
        btnText.font = font;
        btnText.fontSize = 30;
        btnText.fontStyle = FontStyle.Bold;
        btnText.alignment = TextAnchor.MiddleCenter;
        btnText.color = new Color32(255, 249, 240, 255);
    }

    public void OnExperienceClicked()
    {
        if (_isLoading)
            return;

        _isLoading = true;

        if (_hiddenSimulator != null)
            _hiddenSimulator.SetActive(true);

        SceneManager.LoadScene(targetSceneName);
    }

    private static GameObject CreateUIObject(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void StretchFull(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    private static Text CreateText(
        string name,
        Transform parent,
        string content,
        Font font,
        int fontSize,
        FontStyle style,
        Color color,
        Vector2 anchoredPos,
        Vector2 sizeDelta)
    {
        GameObject go = CreateUIObject(name, parent);
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.5f, 0.5f);
        rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = sizeDelta;

        Text txt = go.AddComponent<Text>();
        txt.text = content;
        txt.font = font;
        txt.fontSize = fontSize;
        txt.fontStyle = style;
        txt.color = color;
        txt.alignment = TextAnchor.MiddleCenter;
        txt.horizontalOverflow = HorizontalWrapMode.Wrap;
        txt.verticalOverflow = VerticalWrapMode.Overflow;
        return txt;
    }
}
