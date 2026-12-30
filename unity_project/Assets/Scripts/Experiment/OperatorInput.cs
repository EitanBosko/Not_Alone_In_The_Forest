using Unity.XR.CoreUtils;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace NotAlone
{
    /// <summary>
    /// The operator's input: points at the start screen with a Quest controller, or with the mouse in the
    /// Editor. It only reads buttons and never moves the participant.
    /// </summary>
    public class OperatorInput : MonoBehaviour
    {
        const float StopHoldSeconds = 1.5f;

        class Hand
        {
            public InputAction pointerPosition, pointerRotation, position, rotation, trigger, tracked;
            public LineRenderer line;
        }

        [SerializeField] XROrigin origin;
        [SerializeField] Material lineMaterial;

        Hand[] hands;
        InputAction confirm, stop;
        float stopHeld;
        Selectable hovered;

        /// <summary>Quest A or X. In the Editor: Enter.</summary>
        public bool ConfirmPressed => confirm.WasPressedThisFrame();
        /// <summary>Quest B or Y held for 1.5 seconds. In the Editor: Escape.</summary>
        public bool StopHeld => stopHeld >= StopHoldSeconds;

        void Awake()
        {
            hands = new[] { CreateHand("LeftHand"), CreateHand("RightHand") };
            confirm = new InputAction("Confirm", InputActionType.Button);
            confirm.AddBinding("<XRController>/{PrimaryButton}");
            stop = new InputAction("Stop", InputActionType.Button);
            stop.AddBinding("<XRController>/{SecondaryButton}");
            if (Application.isEditor)
            {
                confirm.AddBinding("<Keyboard>/enter");
                confirm.AddBinding("<Keyboard>/numpadEnter");
                stop.AddBinding("<Keyboard>/escape");
            }
            confirm.Enable();
            stop.Enable();
            HidePointers();
        }

        void OnDestroy()
        {
            confirm.Dispose();
            stop.Dispose();
            foreach (var hand in hands)
                foreach (var action in new[] { hand.pointerPosition, hand.pointerRotation, hand.position, hand.rotation, hand.trigger, hand.tracked })
                    action.Dispose();
        }

        void Update() => stopHeld = stop.IsPressed() ? stopHeld + Time.unscaledDeltaTime : 0f;

        Hand CreateHand(string usage)
        {
            string device = "<XRController>{" + usage + "}/";
            InputAction Value(string control)
            {
                var action = new InputAction(control, InputActionType.Value, device + control);
                action.Enable();
                return action;
            }

            var lineObject = new GameObject(usage + " Pointer") { layer = LayerMask.NameToLayer("UI") };
            lineObject.transform.SetParent(transform, false);
            var line = lineObject.AddComponent<LineRenderer>();
            line.sharedMaterial = lineMaterial;
            line.widthMultiplier = 0.006f;
            line.positionCount = 2;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            var hand = new Hand
            {
                pointerPosition = Value("pointer/position"),
                pointerRotation = Value("pointer/rotation"),
                position = Value("devicePosition"),
                rotation = Value("deviceRotation"),
                trigger = new InputAction("Trigger", InputActionType.Button, device + "{TriggerButton}"),
                tracked = new InputAction("Tracked", InputActionType.Button, device + "isTracked"),
                line = line
            };
            hand.trigger.Enable();
            hand.tracked.Enable();
            return hand;
        }

        /// <summary>Highlights and presses the buttons of a world-space panel. Call every frame while it is open.</summary>
        public void UpdatePanel(RectTransform panel, Button[] buttons)
        {
            Button target = null;
            bool pressed = false;

            foreach (var hand in hands)
            {
                if (!TryGetRay(hand, out var ray))
                {
                    hand.line.enabled = false;
                    continue;
                }
                var hit = Find(ray, panel, buttons, out var end);
                hand.line.enabled = true;
                hand.line.SetPosition(0, ray.origin);
                hand.line.SetPosition(1, end);
                if (hit == null) continue;
                bool handPressed = hand.trigger.WasPressedThisFrame();
                if (target == null || handPressed) target = hit;
                pressed |= handPressed;
            }

            if (Application.isEditor && Mouse.current != null)
            {
                var hit = Find(origin.Camera.ScreenPointToRay(Mouse.current.position.ReadValue()), panel, buttons, out _);
                if (hit != null)
                {
                    target = hit;
                    pressed |= Mouse.current.leftButton.wasPressedThisFrame;
                }
            }

            if (hovered != target)
            {
                SetHighlight(hovered, false);
                SetHighlight(target, true);
                hovered = target;
            }
            if (target != null && pressed) target.onClick.Invoke();
        }

        /// <summary>True when the trigger of a tracked controller was just pressed. Gives its position in tracking space.</summary>
        public bool TryGetTouchedPoint(out Vector3 point)
        {
            foreach (var hand in hands)
            {
                if (!hand.trigger.WasPressedThisFrame() || !hand.tracked.IsPressed()) continue;
                point = hand.position.ReadValue<Vector3>();
                return true;
            }
            point = default;
            return false;
        }

        public void HidePointers()
        {
            foreach (var hand in hands) hand.line.enabled = false;
            SetHighlight(hovered, false);
            hovered = null;
        }

        static void SetHighlight(Selectable button, bool on)
        {
            if (button != null) button.transform.localScale = Vector3.one * (on ? 1.08f : 1f);
        }

        bool TryGetRay(Hand hand, out Ray ray)
        {
            // The pointer pose exists on the headset; the simulated controller has only a device pose
            bool hasPointer = hand.pointerRotation.controls.Count > 0;
            var rotationAction = hasPointer ? hand.pointerRotation : hand.rotation;
            var positionAction = hasPointer ? hand.pointerPosition : hand.position;
            ray = default;
            if (rotationAction.controls.Count == 0) return false;

            var rotation = rotationAction.ReadValue<Quaternion>();
            if (Mathf.Abs(Quaternion.Dot(rotation, rotation) - 1f) > 0.1f) return false;
            var space = origin.CameraFloorOffsetObject.transform;
            ray = new Ray(space.TransformPoint(positionAction.ReadValue<Vector3>()), space.rotation * rotation * Vector3.forward);
            return true;
        }

        static Button Find(Ray ray, RectTransform panel, Button[] buttons, out Vector3 end)
        {
            end = ray.GetPoint(2f);
            if (!new Plane(panel.forward, panel.position).Raycast(ray, out float distance)) return null;
            var point = ray.GetPoint(distance);
            if (panel.rect.Contains(panel.InverseTransformPoint(point))) end = point;
            foreach (var button in buttons)
            {
                var rect = (RectTransform)button.transform;
                if (button.isActiveAndEnabled && button.interactable && rect.rect.Contains(rect.InverseTransformPoint(point)))
                    return button;
            }
            return null;
        }
    }
}
