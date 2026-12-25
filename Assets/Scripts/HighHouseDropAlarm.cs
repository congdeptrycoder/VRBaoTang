using System.Collections.Generic;
using GaussianSplatting.Runtime;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

/// <summary>
/// Theo dõi các linh kiện/bộ phận của mô hình 3DGS (mặc định RongThap_3DGS_Table2).
/// Khi người chơi cầm một linh kiện và thả ra vị trí khác (lệch khỏi vị trí gốc),
/// hệ thống sẽ kích hoạt báo động: toàn bộ đèn bảo tàng chuyển sang màu đỏ và nhấp nháy.
/// Đèn tự động khôi phục khi toàn bộ linh kiện được đưa về vị trí ban đầu (hoặc gọi StopAlarm).
/// </summary>
public class HighHouseDropAlarm : MonoBehaviour
{
    [Header("Mục tiêu theo dõi (RongThap_3DGS_Table2 / high_house)")]
    [Tooltip("Kéo object cần theo dõi vào đây. Nếu để trống sẽ tự động tìm GameObject có tên chứa targetNameContains trong scene.")]
    public Transform targetExhibitRoot;
    public string targetNameContains = "RongThap_3DGS_Table2";

    [Header("Ngưỡng phát hiện thả sai chỗ")]
    [Tooltip("Khoảng cách tối thiểu (m) so với vị trí ban đầu khi thả để kích hoạt báo động")]
    public float displacedDistanceThreshold = 0.25f;
    [Tooltip("Khoảng cách (m) so với vị trí ban đầu để coi như linh kiện đã được đặt lại đúng chỗ")]
    public float returnHomeDistance = 0.2f;
    [Tooltip("Thời gian (giây) tự động tắt báo động. Đặt 0 để báo động kéo dài tới khi đặt lại linh kiện.")]
    public float autoStopDuration = 0f;

    [Header("Hiệu ứng đèn báo động đỏ nhấp nháy")]
    public MuseumLightSwitch lightSwitch;
    public Color alarmColor = new Color(1f, 0.06f, 0.04f, 1f);
    [Tooltip("Tần số nhấp nháy (lần/giây)")]
    public float flashFrequency = 2.5f;
    [Tooltip("Cường độ đèn khi nhấp sáng tối đa (nhân với cường độ gốc)")]
    public float alarmPeakIntensityMultiplier = 1.6f;
    [Tooltip("Cường độ đèn khi nhấp tối (nhân với cường độ gốc)")]
    public float alarmLowIntensityMultiplier = 0.12f;
    public Color alarmAmbientHigh = new Color(0.55f, 0.06f, 0.05f, 1f);
    public Color alarmAmbientLow = new Color(0.14f, 0.02f, 0.02f, 1f);

    [Header("Âm thanh báo động (tùy chọn)")]
    public bool playAlarmSound = true;
    public AudioClip alarmClip;
    [Range(0f, 1f)]
    public float alarmVolume = 0.45f;

    public bool IsAlarmActive => _alarmActive;

    private class TrackedPart
    {
        public Transform Transform;
        public Vector3 HomeWorldPos;
        public XRGrabInteractable GrabInteractable;
        public RongThapPartInteractable RongThapPart;
        public bool WasGrabbed;
        public bool WasMovedAway;
        public Vector3 LastPos;
        public float StillTimer;
        public bool IsDisplacedAndDropped;
        public UnityEngine.Events.UnityAction<SelectEnterEventArgs> OnSelectEnter;
        public UnityEngine.Events.UnityAction<SelectExitEventArgs> OnSelectExit;
    }

    private struct SavedLightState
    {
        public Light Light;
        public Color Color;
        public float Intensity;
        public bool Enabled;
    }

    private struct SavedBulbState
    {
        public Renderer Renderer;
        public Material Material;
    }

    private readonly List<TrackedPart> _trackedParts = new List<TrackedPart>();
    private readonly List<SavedLightState> _savedLights = new List<SavedLightState>();
    private readonly List<SavedBulbState> _savedBulbs = new List<SavedBulbState>();

    private AmbientMode _savedAmbientMode;
    private Color _savedAmbientSky;
    private Color _savedAmbientEquator;
    private Color _savedAmbientGround;
    private float _savedAmbientIntensity;

    private Material _alarmBulbHighMat;
    private Material _alarmBulbLowMat;
    private AudioSource _alarmAudioSource;

    private bool _alarmActive;
    private float _alarmStartTime;
    private float _nextRescanTime;

    private void Start()
    {
        if (lightSwitch == null)
            lightSwitch = FindFirstObjectByType<MuseumLightSwitch>();

        CreateAlarmMaterials();
        SetupAlarmAudio();
        TryBindTarget();
    }

    private void OnDisable()
    {
        if (_alarmActive)
            StopAlarm();
    }

    private void OnDestroy()
    {
        if (_alarmActive)
            StopAlarm();

        UnbindTrackedParts();

        if (_alarmBulbHighMat != null) Destroy(_alarmBulbHighMat);
        if (_alarmBulbLowMat != null) Destroy(_alarmBulbLowMat);
    }

    private void Update()
    {
        // Nếu high_house được kéo vào hoặc bật lên sau khi Start, tự động tìm lại mỗi 1 giây
        if (targetExhibitRoot == null && Time.time >= _nextRescanTime)
        {
            _nextRescanTime = Time.time + 1f;
            TryBindTarget();
        }

        if (_trackedParts.Count > 0)
        {
            UpdateTrackedParts();
        }

        if (_alarmActive)
        {
            UpdateAlarmFlash();

            if (autoStopDuration > 0f && Time.time - _alarmStartTime >= autoStopDuration)
            {
                StopAlarm();
            }
        }
    }

    private void TryBindTarget()
    {
        if (targetExhibitRoot == null)
        {
            // Nếu script gắn trực tiếp lên object high_house
            if (!string.IsNullOrEmpty(targetNameContains) &&
                gameObject.name.IndexOf(targetNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                targetExhibitRoot = transform;
            }
            else
            {
                targetExhibitRoot = FindHighHouseInScene();
            }
        }

        if (targetExhibitRoot == null)
            return;

        UnbindTrackedParts();

        // Thu thập các linh kiện cầm được (ưu tiên phân cấp rõ ràng để tránh theo dõi trùng child *_SplatModel)
        HashSet<Transform> partTransforms = new HashSet<Transform>();

        // 1. Ưu tiên RongThapPartInteractable (ví dụ Mai_Roof, Than_Body trên RongThap_3DGS_Table2)
        RongThapPartInteractable[] rongThapParts = targetExhibitRoot.GetComponentsInChildren<RongThapPartInteractable>(true);
        if (rongThapParts.Length > 0)
        {
            foreach (RongThapPartInteractable p in rongThapParts)
            {
                if (p != null)
                    partTransforms.Add(p.transform);
            }
        }

        // 2. Nếu không có, tìm XRGrabInteractable
        if (partTransforms.Count == 0)
        {
            XRGrabInteractable[] grabParts = targetExhibitRoot.GetComponentsInChildren<XRGrabInteractable>(true);
            foreach (XRGrabInteractable g in grabParts)
            {
                if (g != null)
                    partTransforms.Add(g.transform);
            }
        }

        // 3. Nếu không có, tìm GaussianSplatPartInteractable (ví dụ high_house)
        if (partTransforms.Count == 0)
        {
            GaussianSplatPartInteractable[] splatParts = targetExhibitRoot.GetComponentsInChildren<GaussianSplatPartInteractable>(true);
            foreach (GaussianSplatPartInteractable sp in splatParts)
            {
                if (sp != null)
                    partTransforms.Add(sp.transform);
            }
        }

        // 4. Fallback: tìm child có GaussianSplatRenderer hoặc Collider
        if (partTransforms.Count == 0)
        {
            foreach (Transform child in targetExhibitRoot.GetComponentsInChildren<Transform>(true))
            {
                if (child == targetExhibitRoot)
                    continue;

                if (child.GetComponent<GaussianSplatRenderer>() != null || child.GetComponent<Collider>() != null)
                    partTransforms.Add(child);
            }
        }

        // 5. Fallback cuối cùng: chính root
        if (partTransforms.Count == 0)
            partTransforms.Add(targetExhibitRoot);

        foreach (Transform t in partTransforms)
        {
            TrackedPart part = new TrackedPart
            {
                Transform = t,
                HomeWorldPos = t.position,
                LastPos = t.position,
                GrabInteractable = t.GetComponent<XRGrabInteractable>(),
                RongThapPart = t.GetComponent<RongThapPartInteractable>()
            };

            if (part.GrabInteractable != null)
            {
                TrackedPart captured = part;
                part.OnSelectEnter = _ => OnPartGrabbed(captured);
                part.OnSelectExit = _ => OnPartReleased(captured);
                part.GrabInteractable.selectEntered.AddListener(part.OnSelectEnter);
                part.GrabInteractable.selectExited.AddListener(part.OnSelectExit);
            }

            _trackedParts.Add(part);
        }
    }

    private Transform FindHighHouseInScene()
    {
        if (string.IsNullOrEmpty(targetNameContains))
            return null;

        // Ưu tiên tìm qua GaussianSplatExhibitController
        GaussianSplatExhibitController[] exhibits = FindObjectsByType<GaussianSplatExhibitController>(FindObjectsSortMode.None);
        foreach (GaussianSplatExhibitController ex in exhibits)
        {
            if (ex != null && ex.name.IndexOf(targetNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return ex.transform;
        }

        // Tìm tổng quát theo tên GameObject
        Transform[] allTransforms = FindObjectsByType<Transform>(FindObjectsSortMode.None);
        foreach (Transform t in allTransforms)
        {
            if (t != null && t.name.IndexOf(targetNameContains, System.StringComparison.OrdinalIgnoreCase) >= 0)
                return t;
        }

        return null;
    }

    private void UnbindTrackedParts()
    {
        foreach (TrackedPart part in _trackedParts)
        {
            if (part.GrabInteractable != null)
            {
                if (part.OnSelectEnter != null)
                    part.GrabInteractable.selectEntered.RemoveListener(part.OnSelectEnter);
                if (part.OnSelectExit != null)
                    part.GrabInteractable.selectExited.RemoveListener(part.OnSelectExit);
            }
        }
        _trackedParts.Clear();
    }

    private void OnPartGrabbed(TrackedPart part)
    {
        part.WasGrabbed = true;
    }

    private void OnPartReleased(TrackedPart part)
    {
        part.WasGrabbed = false;
        CheckPartDroppedElsewhere(part);
    }

    private void UpdateTrackedParts()
    {
        bool anyDisplaced = false;

        foreach (TrackedPart part in _trackedParts)
        {
            if (part.Transform == null)
                continue;

            // Xử lý chuyên biệt cho RongThapPartInteractable (cầm bằng chuột Desktop hoặc VR)
            if (part.RongThapPart != null)
            {
                bool grabbedNow = part.RongThapPart.IsGrabbed;
                bool physicsReleased = part.RongThapPart.IsPhysicsReleased;
                float distHome = Vector3.Distance(part.Transform.position, part.HomeWorldPos);

                if (grabbedNow)
                {
                    part.WasGrabbed = true;
                    part.StillTimer = 0f;
                }
                else
                {
                    if (part.WasGrabbed)
                    {
                        part.WasGrabbed = false;
                        CheckPartDroppedElsewhere(part);
                    }

                    if (physicsReleased)
                    {
                        // Đã thả ngoài vùng hút nam châm (đang rơi/đã rơi ra chỗ khác) -> kích hoạt báo động ngay
                        if (!part.IsDisplacedAndDropped)
                        {
                            part.IsDisplacedAndDropped = true;
                            TriggerAlarm();
                        }
                    }
                    else if (distHome <= returnHomeDistance)
                    {
                        part.IsDisplacedAndDropped = false;
                        part.WasMovedAway = false;
                        part.StillTimer = 0f;
                    }
                    else if (distHome >= displacedDistanceThreshold)
                    {
                        float delta = Vector3.Distance(part.Transform.position, part.LastPos);
                        if (delta < 0.002f)
                        {
                            part.StillTimer += Time.deltaTime;
                            if (part.StillTimer >= 0.25f && !part.IsDisplacedAndDropped)
                            {
                                part.IsDisplacedAndDropped = true;
                                TriggerAlarm();
                            }
                        }
                        else
                        {
                            part.StillTimer = 0f;
                        }
                    }
                }

                if (part.IsDisplacedAndDropped)
                    anyDisplaced = true;

                part.LastPos = part.Transform.position;
                continue;
            }

            // Theo dõi dịch chuyển tổng quát (phòng trường hợp linh kiện được kéo bằng script khác hoặc không dùng XRGrabInteractable)
            float movedDelta = Vector3.Distance(part.Transform.position, part.LastPos);
            float distFromHome = Vector3.Distance(part.Transform.position, part.HomeWorldPos);

            if (distFromHome >= displacedDistanceThreshold)
            {
                part.WasMovedAway = true;

                if (movedDelta < 0.002f && !part.WasGrabbed)
                {
                    part.StillTimer += Time.deltaTime;
                    if (part.StillTimer >= 0.25f && !part.IsDisplacedAndDropped)
                    {
                        part.IsDisplacedAndDropped = true;
                        TriggerAlarm();
                    }
                }
                else
                {
                    part.StillTimer = 0f;
                }
            }
            else if (distFromHome <= returnHomeDistance)
            {
                part.WasMovedAway = false;
                part.IsDisplacedAndDropped = false;
                part.StillTimer = 0f;
            }

            if (part.IsDisplacedAndDropped)
                anyDisplaced = true;

            part.LastPos = part.Transform.position;
        }

        // Tự động tắt báo động nếu tất cả linh kiện đã được đặt lại đúng chỗ
        if (_alarmActive && !anyDisplaced && autoStopDuration <= 0f)
        {
            StopAlarm();
        }
    }

    private void CheckPartDroppedElsewhere(TrackedPart part)
    {
        if (part.Transform == null)
            return;

        float dist = Vector3.Distance(part.Transform.position, part.HomeWorldPos);
        if (dist >= displacedDistanceThreshold)
        {
            part.IsDisplacedAndDropped = true;
            TriggerAlarm();
        }
        else if (dist <= returnHomeDistance)
        {
            part.IsDisplacedAndDropped = false;
        }
    }

    /// <summary>
    /// Kích hoạt chế độ báo động: đèn chuyển màu đỏ và nhấp nháy.
    /// </summary>
    public void TriggerAlarm()
    {
        if (_alarmActive)
        {
            _alarmStartTime = Time.time;
            return;
        }

        if (lightSwitch == null)
            lightSwitch = FindFirstObjectByType<MuseumLightSwitch>();

        CaptureOriginalLightStates();

        _alarmActive = true;
        _alarmStartTime = Time.time;

        if (playAlarmSound && _alarmAudioSource != null && _alarmAudioSource.clip != null)
        {
            _alarmAudioSource.volume = alarmVolume;
            _alarmAudioSource.Play();
        }

        string targetLabel = targetExhibitRoot != null ? targetExhibitRoot.name : targetNameContains;
        Debug.Log($"[HighHouseDropAlarm] BÁO ĐỘNG! Linh kiện của {targetLabel} bị thả sai vị trí.");
    }

    /// <summary>
    /// Tắt báo động và khôi phục trạng thái đèn bình thường của bảo tàng.
    /// </summary>
    public void StopAlarm()
    {
        if (!_alarmActive)
            return;

        _alarmActive = false;

        if (_alarmAudioSource != null && _alarmAudioSource.isPlaying)
            _alarmAudioSource.Stop();

        RestoreOriginalLightStates();

        if (lightSwitch != null)
            lightSwitch.ApplyLightState();

        Debug.Log("[HighHouseDropAlarm] Đã tắt báo động và khôi phục đèn bảo tàng.");
    }

    private void CaptureOriginalLightStates()
    {
        _savedLights.Clear();
        _savedBulbs.Clear();

        HashSet<Light> uniqueLights = new HashSet<Light>();
        if (lightSwitch != null)
        {
            foreach (Light l in lightSwitch.indoorLights)
            {
                if (l != null) uniqueLights.Add(l);
            }
            if (lightSwitch.directionalLight != null)
                uniqueLights.Add(lightSwitch.directionalLight);

            foreach (Renderer r in lightSwitch.bulbRenderers)
            {
                if (r != null)
                {
                    _savedBulbs.Add(new SavedBulbState
                    {
                        Renderer = r,
                        Material = r.sharedMaterial
                    });
                }
            }
        }

        if (uniqueLights.Count == 0)
        {
            foreach (Light l in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (l != null) uniqueLights.Add(l);
            }
        }

        foreach (Light l in uniqueLights)
        {
            _savedLights.Add(new SavedLightState
            {
                Light = l,
                Color = l.color,
                Intensity = l.intensity,
                Enabled = l.enabled
            });
        }

        _savedAmbientMode = RenderSettings.ambientMode;
        _savedAmbientSky = RenderSettings.ambientSkyColor;
        _savedAmbientEquator = RenderSettings.ambientEquatorColor;
        _savedAmbientGround = RenderSettings.ambientGroundColor;
        _savedAmbientIntensity = RenderSettings.ambientIntensity;
    }

    private void RestoreOriginalLightStates()
    {
        foreach (SavedLightState state in _savedLights)
        {
            if (state.Light == null) continue;
            state.Light.color = state.Color;
            state.Light.intensity = state.Intensity;
            state.Light.enabled = state.Enabled;
        }

        foreach (SavedBulbState bulb in _savedBulbs)
        {
            if (bulb.Renderer == null) continue;
            bulb.Renderer.sharedMaterial = bulb.Material;
        }

        RenderSettings.ambientMode = _savedAmbientMode;
        RenderSettings.ambientSkyColor = _savedAmbientSky;
        RenderSettings.ambientEquatorColor = _savedAmbientEquator;
        RenderSettings.ambientGroundColor = _savedAmbientGround;
        RenderSettings.ambientIntensity = _savedAmbientIntensity;

        _savedLights.Clear();
        _savedBulbs.Clear();
    }

    private void UpdateAlarmFlash()
    {
        float pulse = 0.5f + 0.5f * Mathf.Sin((Time.time - _alarmStartTime) * flashFrequency * Mathf.PI * 2f);
        bool highPhase = pulse >= 0.5f;

        foreach (SavedLightState state in _savedLights)
        {
            if (state.Light == null) continue;
            state.Light.enabled = true;
            state.Light.color = alarmColor;
            float baseIntensity = state.Intensity > 0.05f ? state.Intensity : 1f;
            float mult = Mathf.Lerp(alarmLowIntensityMultiplier, alarmPeakIntensityMultiplier, pulse);
            state.Light.intensity = baseIntensity * mult;
        }

        foreach (SavedBulbState bulb in _savedBulbs)
        {
            if (bulb.Renderer == null) continue;
            bulb.Renderer.sharedMaterial = highPhase ? _alarmBulbHighMat : _alarmBulbLowMat;
        }

        Color ambientCol = Color.Lerp(alarmAmbientLow, alarmAmbientHigh, pulse);
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = ambientCol;
        RenderSettings.ambientEquatorColor = ambientCol * 0.75f;
        RenderSettings.ambientGroundColor = ambientCol * 0.45f;
        RenderSettings.ambientIntensity = 1f;
    }

    private void CreateAlarmMaterials()
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        if (litShader == null) return;

        _alarmBulbHighMat = new Material(litShader);
        _alarmBulbHighMat.color = alarmColor;
        _alarmBulbHighMat.EnableKeyword("_EMISSION");
        _alarmBulbHighMat.SetColor("_EmissionColor", alarmColor * 3.5f);

        _alarmBulbLowMat = new Material(litShader);
        _alarmBulbLowMat.color = new Color(0.28f, 0.03f, 0.03f, 1f);
        _alarmBulbLowMat.EnableKeyword("_EMISSION");
        _alarmBulbLowMat.SetColor("_EmissionColor", alarmColor * 0.25f);
    }

    private void SetupAlarmAudio()
    {
        _alarmAudioSource = GetComponent<AudioSource>();
        if (_alarmAudioSource == null)
            _alarmAudioSource = gameObject.AddComponent<AudioSource>();

        _alarmAudioSource.playOnAwake = false;
        _alarmAudioSource.loop = true;
        _alarmAudioSource.spatialBlend = 0f;
        _alarmAudioSource.volume = alarmVolume;
        _alarmAudioSource.clip = alarmClip != null ? alarmClip : CreateProceduralAlarmClip();
    }

    private static AudioClip CreateProceduralAlarmClip()
    {
        const int sampleRate = 22050;
        const float duration = 0.8f;
        int sampleCount = Mathf.RoundToInt(sampleRate * duration);
        float[] samples = new float[sampleCount];

        for (int i = 0; i < sampleCount; i++)
        {
            float t = i / (float)sampleRate;
            // Hai nhịp bíp cảnh báo rõ ràng (880 Hz -> 660 Hz)
            float freq = t < 0.4f ? 880f : 660f;
            float env = Mathf.Sin(Mathf.PI * ((t % 0.4f) / 0.4f));
            samples[i] = Mathf.Sin(2f * Mathf.PI * freq * t) * env * 0.35f;
        }

        AudioClip clip = AudioClip.Create("HighHouseAlarmSiren", sampleCount, 1, sampleRate, false);
        clip.SetData(samples, 0);
        return clip;
    }
}
