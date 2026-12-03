using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactors;
using UnityEngine.XR.Interaction.Toolkit.UI;

/// <summary>
/// Restricts a UI Button (or other Selectable) so it can only be hovered and clicked
/// by the specified XR hand/controller (Left or Right).
/// </summary>
[RequireComponent(typeof(Selectable))]
public class HandedUIButton : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Which controller/hand is allowed to hover and press this button.")]
    private InteractorHandedness allowedHandedness = InteractorHandedness.Left;

    [SerializeField]
    [Tooltip("If true, non-XR mouse/touch pointers can still click this button when not using XR.")]
    private bool allowNonXRPointer = false;

    private XRUIInputModule subscribedModule;

    private void OnEnable()
    {
        TrySubscribe();
    }

    private void Start()
    {
        TrySubscribe();
    }

    private void Update()
    {
        if (subscribedModule == null)
            TrySubscribe();
    }

    private void OnDisable()
    {
        if (subscribedModule != null)
        {
            subscribedModule.finalizeRaycastResults -= FilterRaycastResults;
            subscribedModule = null;
        }
    }

    private void TrySubscribe()
    {
        if (subscribedModule != null)
            return;

        XRUIInputModule module = EventSystem.current != null
            ? EventSystem.current.currentInputModule as XRUIInputModule
            : null;

        if (module == null)
            module = FindFirstObjectByType<XRUIInputModule>();

        if (module == null)
            return;

        subscribedModule = module;
        subscribedModule.finalizeRaycastResults += FilterRaycastResults;
    }

    private void FilterRaycastResults(PointerEventData eventData, List<RaycastResult> results)
    {
        if (IsAllowedPointer(eventData))
            return;

        for (int i = results.Count - 1; i >= 0; i--)
        {
            GameObject hitObject = results[i].gameObject;
            if (hitObject == null)
                continue;

            if (hitObject == gameObject || hitObject.transform.IsChildOf(transform))
                results.RemoveAt(i);
        }
    }

    private bool IsAllowedPointer(PointerEventData eventData)
    {
        if (eventData is TrackedDeviceEventData trackedData)
        {
            if (trackedData.interactor is IXRInteractor xrInteractor)
                return xrInteractor.handedness == allowedHandedness;

            return false;
        }

        return allowNonXRPointer;
    }
}
