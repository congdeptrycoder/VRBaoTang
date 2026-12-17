using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class MuseumDoorController : MonoBehaviour
{
    [Header("Door Pivots")]
    public Transform leftDoorPivot;
    public Transform rightDoorPivot;

    [Header("Settings")]
    public float openAngle = 92f;
    public float smoothSpeed = 5f;
    public float interactDistance = 4.2f;
    public float toggleCooldown = 0.35f;
    public bool isOpen;

    private Quaternion _leftClosedRot;
    private Quaternion _rightClosedRot;
    private Quaternion _leftOpenRot;
    private Quaternion _rightOpenRot;
    private Camera _mainCam;
    private float _lastToggleTime = -10f;
    private readonly HashSet<XRBaseInputInteractor> _hoveringInputInteractors = new HashSet<XRBaseInputInteractor>();

    private void Start()
    {
        if (leftDoorPivot != null)
        {
            _leftClosedRot = leftDoorPivot.localRotation;
            _leftOpenRot = _leftClosedRot * Quaternion.Euler(0f, -openAngle, 0f);
        }

        if (rightDoorPivot != null)
        {
            _rightClosedRot = rightDoorPivot.localRotation;
            _rightOpenRot = _rightClosedRot * Quaternion.Euler(0f, openAngle, 0f);
        }

        BindXRInteractables();
    }

    private void BindXRInteractables()
    {
        XRSimpleInteractable[] interactables = GetComponentsInChildren<XRSimpleInteractable>(true);
        foreach (XRSimpleInteractable interactable in interactables)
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
        TryToggleDoor();
    }

    private void OnXRActivated(ActivateEventArgs args)
    {
        TryToggleDoor();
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

    private void TryToggleDoor()
    {
        if (Time.time - _lastToggleTime < toggleCooldown)
            return;

        _lastToggleTime = Time.time;
        ToggleDoor();
    }

    public void ToggleDoor()
    {
        isOpen = !isOpen;
    }

    private void Update()
    {
        // Allow pressing Trigger (Activate) while pointing XR ray at either door leaf from afar
        foreach (XRBaseInputInteractor interactor in _hoveringInputInteractors)
        {
            if (interactor != null && interactor.activateInput != null && interactor.activateInput.ReadWasPerformedThisFrame())
            {
                TryToggleDoor();
                break;
            }
        }

        if (leftDoorPivot != null)
        {
            Quaternion targetL = isOpen ? _leftOpenRot : _leftClosedRot;
            leftDoorPivot.localRotation = Quaternion.Slerp(leftDoorPivot.localRotation, targetL, Time.deltaTime * smoothSpeed);
        }

        if (rightDoorPivot != null)
        {
            Quaternion targetR = isOpen ? _rightOpenRot : _rightClosedRot;
            rightDoorPivot.localRotation = Quaternion.Slerp(rightDoorPivot.localRotation, targetR, Time.deltaTime * smoothSpeed);
        }

        HandleDesktopInteraction();
    }

    private void HandleDesktopInteraction()
    {
        if (_mainCam == null)
            _mainCam = Camera.main;
        if (_mainCam == null)
            return;

        float dist = Vector3.Distance(_mainCam.transform.position, transform.position);

        Keyboard kb = Keyboard.current;
        if (kb != null && kb.eKey.wasPressedThisFrame && dist <= interactDistance)
        {
            ToggleDoor();
            return;
        }

        Mouse mouse = Mouse.current;
        if (mouse != null && mouse.leftButton.wasPressedThisFrame && dist <= interactDistance + 1.5f)
        {
            Ray ray = _mainCam.ScreenPointToRay(mouse.position.ReadValue());
            if (Physics.Raycast(ray, out RaycastHit hit, interactDistance + 1.5f))
            {
                if (hit.transform.IsChildOf(transform))
                {
                    ToggleDoor();
                }
            }
        }
    }
}
