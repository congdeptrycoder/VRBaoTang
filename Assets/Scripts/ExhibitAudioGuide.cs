using UnityEngine;
using UnityEngine.UI;

public class ExhibitAudioGuide : MonoBehaviour
{
    public enum Language { Vietnamese, English, French }

    [Header("Khoảng cách hiển thị (mét)")]
    public float showDistance = 2.8f;
    public float hideDistance = 3.3f;

    [Header("File âm thanh theo ngôn ngữ")]
    public AudioClip clipVietnamese;
    public AudioClip clipEnglish;
    public AudioClip clipFrench;

    [Header("Lời thoại (Script) theo ngôn ngữ")]
    [TextArea(4, 10)] public string scriptVietnamese;
    [TextArea(4, 10)] public string scriptEnglish;
    [TextArea(4, 10)] public string scriptFrench;
    public Text transcriptText;
    public ScrollRect transcriptScrollRect;

    [Header("Tham chiếu Component & UI")]
    public AudioSource audioSource;
    public GameObject uiRoot; // Kéo AudioCanvas vào đây

    public Button btnVi;
    public Button btnEn;
    public Button btnFr;
    public Button btnPlayPause;
    public Text playPauseLabel;
    public Image playPauseIcon;
    public Sprite iconPlay;
    public Sprite iconPause;
    public Button btnRewind10s;
    public Button btnForward10s;
    public Slider seekSlider;
    public Text timeLabel;
    public Slider volumeSlider;

    [Header("Màu nút ngôn ngữ")]
    public Color activeButtonColor = new Color32(216, 168, 91, 255);   // #D8A85B
    public Color activeTextColor   = new Color32(36, 22, 15, 255);     // #24160F
    public Color normalButtonColor = new Color32(59, 38, 27, 255);     // #3B261B
    public Color normalTextColor   = new Color32(242, 207, 134, 255);  // #F2CF86

    private Transform _playerCam;
    private Language _currentLang = Language.Vietnamese;
    private bool _isPlaying = false;
    private bool _isSeeking = false;
    private int _lastCharCount = -1;

    private void Start()
    {
        if (Camera.main != null)
            _playerCam = Camera.main.transform;

        // Mặc định tắt âm thanh và ẩn bảng điều khiển
        audioSource.playOnAwake = false;
        audioSource.Stop();
        _isPlaying = false;
        if (uiRoot != null) uiRoot.SetActive(false);

        SetLanguage(Language.Vietnamese, autoPlayIfWasPlaying: false);

        btnVi.onClick.AddListener(() => SetLanguage(Language.Vietnamese, true));
        btnEn.onClick.AddListener(() => SetLanguage(Language.English, true));
        btnFr.onClick.AddListener(() => SetLanguage(Language.French, true));

        btnPlayPause.onClick.AddListener(TogglePlayPause);
        btnRewind10s.onClick.AddListener(() => SeekBy(-10f));
        btnForward10s.onClick.AddListener(() => SeekBy(10f));

        volumeSlider.minValue = 0f;
        volumeSlider.maxValue = 1f;
        volumeSlider.value = audioSource.volume;
        volumeSlider.onValueChanged.AddListener(val => audioSource.volume = val);

        seekSlider.minValue = 0f;
        seekSlider.maxValue = 1f;
        seekSlider.onValueChanged.AddListener(OnSeekSliderChanged);

        UpdatePlayPauseUI();
        UpdateTranscript(0f);
    }

    private void Update()
    {
        if (_playerCam == null || !_playerCam.gameObject.activeInHierarchy)
        {
            if (Camera.main != null) _playerCam = Camera.main.transform;
            else return;
        }

        // Hiện bảng khi đến gần, ẩn khi rời xa (tính theo khoảng cách ngang XZ)
        float dx = transform.position.x - _playerCam.position.x;
        float dz = transform.position.z - _playerCam.position.z;
        float dist = Mathf.Sqrt(dx * dx + dz * dz);

        if (uiRoot != null)
        {
            if (!uiRoot.activeSelf && dist <= showDistance)
            {
                uiRoot.SetActive(true);
            }
            else if (uiRoot.activeSelf && dist > Mathf.Max(showDistance, hideDistance))
            {
                uiRoot.SetActive(false);
                if (_isPlaying)
                    StopAudio();
                UpdateTranscript(0f);
            }
        }

        // Cập nhật thanh tua, thời gian và lời thoại khi đang phát
        if (_isPlaying && audioSource.clip != null)
        {
            if (!audioSource.isPlaying)
            {
                StopAudio();
                UpdateTranscript(1f); // Phát hết audio -> hiện 100% script
            }
            else if (!_isSeeking && audioSource.clip.length > 0f)
            {
                float progress = audioSource.time / audioSource.clip.length;
                seekSlider.SetValueWithoutNotify(progress);
                UpdateTranscript(progress);
            }
            UpdateTimeText();
        }
    }

    public void SetLanguage(Language lang, bool autoPlayIfWasPlaying)
    {
        _currentLang = lang;
        AudioClip newClip = lang switch
        {
            Language.Vietnamese => clipVietnamese,
            Language.English => clipEnglish,
            Language.French => clipFrench,
            _ => clipVietnamese
        };

        bool wasPlaying = _isPlaying;
        audioSource.Stop();
        audioSource.clip = newClip;
        audioSource.time = 0f;
        seekSlider.SetValueWithoutNotify(0f);
        _lastCharCount = -1;
        UpdateTranscript(0f);

        if (autoPlayIfWasPlaying && wasPlaying && newClip != null)
        {
            audioSource.Play();
            _isPlaying = true;
        }
        else
        {
            _isPlaying = false;
        }

        UpdateLanguageButtonVisuals();
        UpdatePlayPauseUI();
        UpdateTimeText();
    }

    public void TogglePlayPause()
    {
        if (audioSource.clip == null) return;

        if (_isPlaying)
        {
            audioSource.Pause();
            _isPlaying = false;
        }
        else
        {
            audioSource.Play();
            _isPlaying = true;
        }
        UpdatePlayPauseUI();
    }

    private void StopAudio()
    {
        audioSource.Stop();
        audioSource.time = 0f;
        _isPlaying = false;
        seekSlider.SetValueWithoutNotify(0f);
        UpdatePlayPauseUI();
        UpdateTimeText();
    }

    public void SeekBy(float deltaSeconds)
    {
        if (audioSource.clip == null || audioSource.clip.length <= 0f) return;
        float newTime = Mathf.Clamp(audioSource.time + deltaSeconds, 0f, audioSource.clip.length - 0.01f);
        audioSource.time = newTime;

        float progress = newTime / audioSource.clip.length;
        seekSlider.SetValueWithoutNotify(progress);
        UpdateTranscript(progress);
        UpdateTimeText();
    }

    private void OnSeekSliderChanged(float normalizedValue)
    {
        if (audioSource.clip == null || audioSource.clip.length <= 0f) return;
        _isSeeking = true;
        audioSource.time = Mathf.Clamp(normalizedValue * audioSource.clip.length, 0f, audioSource.clip.length - 0.01f);
        UpdateTranscript(audioSource.time / audioSource.clip.length);
        UpdateTimeText();
        _isSeeking = false;
    }

    private string GetCurrentScript()
    {
        return _currentLang switch
        {
            Language.Vietnamese => scriptVietnamese,
            Language.English => scriptEnglish,
            Language.French => scriptFrench,
            _ => scriptVietnamese
        } ?? string.Empty;
    }

    private void UpdateTranscript(float normalizedProgress)
    {
        if (transcriptText == null) return;

        string fullText = GetCurrentScript();
        if (string.IsNullOrEmpty(fullText))
        {
            transcriptText.text = string.Empty;
            _lastCharCount = 0;
            if (transcriptScrollRect != null)
                transcriptScrollRect.verticalNormalizedPosition = 1f;
            return;
        }

        float t = Mathf.Clamp01(normalizedProgress);
        int charCount = Mathf.RoundToInt(t * fullText.Length);
        if (charCount == _lastCharCount)
            return;

        _lastCharCount = charCount;
        transcriptText.text = fullText.Substring(0, charCount);

        if (transcriptScrollRect != null)
        {
            Canvas.ForceUpdateCanvases();
            transcriptScrollRect.verticalNormalizedPosition = (charCount == 0) ? 1f : 0f;
        }
    }

    private void UpdateLanguageButtonVisuals()
    {
        SetButtonStyle(btnVi, _currentLang == Language.Vietnamese);
        SetButtonStyle(btnEn, _currentLang == Language.English);
        SetButtonStyle(btnFr, _currentLang == Language.French);
    }

    private void SetButtonStyle(Button btn, bool isActive)
    {
        if (btn == null) return;
        if (btn.image != null)
            btn.image.color = isActive ? activeButtonColor : normalButtonColor;

        Text label = btn.GetComponentInChildren<Text>();
        if (label != null)
            label.color = isActive ? activeTextColor : normalTextColor;
    }

    private void UpdatePlayPauseUI()
    {
        if (playPauseIcon != null && iconPlay != null && iconPause != null)
        {
            playPauseIcon.sprite = _isPlaying ? iconPause : iconPlay;
            if (playPauseLabel != null)
                playPauseLabel.gameObject.SetActive(false);
            return;
        }

        if (playPauseLabel != null)
            playPauseLabel.text = _isPlaying ? "Tắt" : "Bật";
    }

    private void UpdateTimeText()
    {
        if (timeLabel == null) return;
        float cur = audioSource.clip != null ? audioSource.time : 0f;
        float total = audioSource.clip != null ? audioSource.clip.length : 0f;
        timeLabel.text = $"{FormatTime(cur)} / {FormatTime(total)}";
    }

    private string FormatTime(float seconds)
    {
        int m = Mathf.FloorToInt(seconds / 60f);
        int s = Mathf.FloorToInt(seconds % 60f);
        return $"{m:00}:{s:00}";
    }
}
