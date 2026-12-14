using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Closes the app when B (right controller) and Y (left controller) are held together.
/// Two buttons + a delay, so that a participant cannot quit by accident.
/// Put it on an object that is always active (UI manager).
/// </summary>
public class ExitExperiment : MonoBehaviour
{
    [Tooltip("How long B + Y must be held, in seconds.")]
    public float holdDuration = 2f;

    // "secondaryButton" = B on the right controller, Y on the left one.
    private readonly InputAction buttonB = new InputAction("Exit B", InputActionType.Button, "<XRController>{RightHand}/secondaryButton");
    private readonly InputAction buttonY = new InputAction("Exit Y", InputActionType.Button, "<XRController>{LeftHand}/secondaryButton");

    private float heldTime;

    private void OnEnable()
    {
        buttonB.Enable();
        buttonY.Enable();
    }

    private void OnDisable()
    {
        buttonB.Disable();
        buttonY.Disable();
    }

    private void Update()
    {
        // Count while both are held; go back to 0 as soon as one is released.
        if (buttonB.IsPressed() && buttonY.IsPressed())
            heldTime += Time.unscaledDeltaTime;
        else
            heldTime = 0f;

        if (heldTime >= holdDuration)
        {
            heldTime = 0f;
            Debug.Log("[Experiment] Exit requested (B + Y)");
            Application.Quit();          // works on the headset, ignored in the editor
        }
    }
}
