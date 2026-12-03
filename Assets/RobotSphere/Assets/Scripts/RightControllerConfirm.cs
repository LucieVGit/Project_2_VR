using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Validates a screen when the participant presses the A button on the RIGHT controller.
/// Put it on a panel (confidence rating, instructions...): it only listens while that panel is active.
/// If a Slider is assigned, its value at the moment of the press is sent with onRatingConfirmed.
/// </summary>
public class RightControllerConfirm : MonoBehaviour
{
    [SerializeField]
    [Tooltip("Button that validates. Default: A (primary button) on the right controller.")]
    private InputActionProperty confirmAction = new InputActionProperty(
        new InputAction("Confirm", InputActionType.Button, "<XRController>{RightHand}/primaryButton"));

    [SerializeField]
    [Tooltip("Optional: slider whose value is read when the participant validates (confidence 1–9).")]
    private Slider ratingSlider;

    [Tooltip("Called when the participant presses the confirm button.")]
    public UnityEvent onConfirmed;

    [Tooltip("Called with the slider value (rounded) when the participant validates. Needs Rating Slider.")]
    public UnityEvent<int> onRatingConfirmed;

    private int enabledFrame;

    private void OnEnable()
    {
        enabledFrame = Time.frameCount;
        if (confirmAction.action != null)
            confirmAction.action.Enable();
    }

    private void OnDisable()
    {
        // Only disable actions we own; a shared InputActionReference may be used elsewhere.
        if (confirmAction.reference == null && confirmAction.action != null)
            confirmAction.action.Disable();
    }

    private void Update()
    {
        // Ignore the frame the panel appears, so one press cannot validate two screens in a row.
        if (Time.frameCount == enabledFrame)
            return;

        if (confirmAction.action != null && confirmAction.action.WasPressedThisFrame())
            Confirm();
    }

    /// <summary>Can also be called from code or a UI event.</summary>
    public void Confirm()
    {
        if (ratingSlider != null)
            onRatingConfirmed.Invoke(Mathf.RoundToInt(ratingSlider.value));
        onConfirmed.Invoke();
    }
}
