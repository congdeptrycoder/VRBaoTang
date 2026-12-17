using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class MuseumLightSwitch : MonoBehaviour
{
    [Header("Controlled Lights")]
    public List<Light> indoorLights = new List<Light>();
    public List<Renderer> bulbRenderers = new List<Renderer>();
    public List<XRSimpleInteractable> extraInteractables = new List<XRSimpleInteractable>();
    public Light directionalLight;

    [Header("Switch Visuals")]
    public Transform rockerPivot;
    public Renderer indicatorRenderer;

    [Header("State & Lighting Levels")]
    public bool lightsOn = true;
    public float interactDistance = 3.8f;
    public float toggleCooldown = 0.35f;

    [Header("Bright Mode (ON)")]
    public float directionalOnIntensity = 0.85f;
    public float ambientOnIntensity = 1.0f;

    [Header("Dim Mode (OFF - still visible)")]
    public float directionalOffIntensity = 0.16f;
    public Color dimAmbientSky = new Color(0.16f, 0.15f, 0.17f);
    public Color dimAmbientEquator = new Color(0.11f, 0.10f, 0.11f);
    public Color dimAmbientGround = new Color(0.07f, 0.06f, 0.06f);
    public float dimAmbientIntensity = 0.7f;

    private Camera _mainCam;
    private float _lastToggleTime = -10f;
    private readonly HashSet<XRBaseInputInteractor> _hoveringInputInteractors = new HashSet<XRBaseInputInteractor>();
    private Material _bulbOnMat;
    private Material _bulbOffMat;
    private Material _ledOnMat;
    private Material _ledOffMat;

    private void Start()
    {
        Shader litShader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

        _bulbOnMat = new Material(litShader);
        _bulbOnMat.color = new Color(1f, 0.96f, 0.86f);
        _bulbOnMat.EnableKeyword("_EMISSION");
        _bulbOnMat.SetColor("_EmissionColor", new Color(1f, 0.91f, 0.72f) * 2.2f);

        _bulbOffMat = new Material(litShader);
        _bulbOffMat.color = new Color(0.24f, 0.22f, 0.20f);
        _bulbOffMat.SetColor("_EmissionColor", Color.black);

        _ledOnMat = new Material(litShader);
        _ledOnMat.color = new Color(0.2f, 0.9f, 0.35f);
        _ledOnMat.EnableKeyword("_EMISSION");
        _ledOnMat.SetColor("_EmissionColor", new Color(0.2f, 0.95f, 0.35f) * 1.8f);

        _ledOffMat = new Material(litShader);
        _ledOffMat.color = new Color(0.85f, 0.22f, 0.18f);
        _ledOffMat.EnableKeyword("_EMISSION");
        _ledOffMat.SetColor("_EmissionColor", new Color(0.95f, 0.22f, 0.18f) * 1.6f);

        BindXRInteractable();
        ApplyLightState();
    }

    private void BindXRInteractable()
    {
        HashSet<XRSimpleInteractable> allInteractables = new HashSet<XRSimpleInteractable>();

        XRSimpleInteractable[] childInteractables = GetComponentsInChildren<XRSimpleInteractable>(true);
        foreach (XRSimpleInteractable interactable in childInteractables)
        {
            if (interactable != null)
                allInteractables.Add(interactable);
        }

        foreach (XRSimpleInteractable interactable in extraInteractables)
        {
            if (interactable != null)
                allInteractables.Add(interactable);
        }

        foreach (XRSimpleInteractable interactable in allInteractables)
        {
            interactable.selectEntered.RemoveListener(OnXRSelect);
            interactable.selectEntered.AddListener(OnXRSelect);
            interactable.activated.RemoveListener(OnXRActivated);
            interactable.activated.AddListener(OnXRActivated);
            interactable.hoverEntered.RemoveListener(OnXRHoverEntered);
            interactable.hoverEntered.AddListener(OnXRHoverEntered);
            interactable.hoverExited.RemoveListener(OnXRHoverExited);
            interactable.hoverExited.AddListener(OnXRHoverExited);
        }
    }

    private void OnXRSelect(SelectEnterEventArgs args)
    {
        TryToggleLights();
    }

    private void OnXRActivated(ActivateEventArgs args)
    {
        TryToggleLights();
    }

    private void OnXRHoverEntered(HoverEnterEventArgs args)
    {
        if (args.interactorObject is XRBaseInputInteractor inputInteractor)
            _hoveringInputInteractors.Add(inputInteractor);
    }

    private void OnXRHoverExited(HoverExitEventArgs args)
    {
        if (args.interactorObject is XRBaseInputInteractor inputInteractor)
            _hoveringInputInteractors.Remove(inputInteractor);
    }

    private void TryToggleLights()
    {
        if (Time.time - _lastToggleTime < toggleCooldown)
            return;

        _lastToggleTime = Time.time;
        ToggleLights();
    }

    public void ToggleLights()
    {
        lightsOn = !lightsOn;
        ApplyLightState();
    }

    public void ApplyLightState()
    {
        foreach (Light l in indoorLights)
        {
            if (l != null)
                l.enabled = lightsOn;
        }

        foreach (Renderer r in bulbRenderers)
        {
            if (r != null)
                r.sharedMaterial = lightsOn ? _bulbOnMat : _bulbOffMat;
        }

        if (directionalLight != null)
        {
            directionalLight.intensity = lightsOn ? directionalOnIntensity : directionalOffIntensity;
        }

        if (lightsOn)
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.45f, 0.43f, 0.40f);
            RenderSettings.ambientEquatorColor = new Color(0.32f, 0.30f, 0.28f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.18f, 0.16f);
            RenderSettings.ambientIntensity = ambientOnIntensity;
        }
        else
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = dimAmbientSky;
            RenderSettings.ambientEquatorColor = dimAmbientEquator;
            RenderSettings.ambientGroundColor = dimAmbientGround;
            RenderSettings.ambientIntensity = dimAmbientIntensity;
        }

        if (rockerPivot != null)
        {
            rockerPivot.localRotation = Quaternion.Euler(lightsOn ? -14f : 14f, 0f, 0f);
        }

        if (indicatorRenderer != null)
        {
            indicatorRenderer.sharedMaterial = lightsOn ? _ledOnMat : _ledOffMat;
        }
    }

    private void Update()
    {
        // Allow pressing Trigger (Activate) while pointing XR ray at the switch or any ceiling light
        foreach (XRBaseInputInteractor interactor in _hoveringInputInteractors)
        {
            if (interactor != null && interactor.activateInput != null && interactor.activateInput.ReadWasPerformedThisFrame())
            {
                TryToggleLights();
                break;
            }
        }

        if (_mainCam == null)
            _mainCam = Camera.main;
        if (_mainCam == null)
            return;

        float dist = Vector3.Distance(_mainCam.transform.position, transform.position);

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.fKey.wasPressedThisFrame && dist <= interactDistance)
        {
            TryToggleLights();
            return;
        }
    }
}
