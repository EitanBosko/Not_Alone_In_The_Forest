using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace NotAlone.Editor
{
    /// <summary>
    /// Test only: walks the participant through a session by pressing the simulator's real keys
    /// (W, A, D and arrows). Start a session on the start screen first, then run this from the menu.
    /// </summary>
    public static class SimulatedParticipant
    {
        static TrialManager manager;
        static bool running;
        static InputSettings.BackgroundBehavior savedBackground;
        static InputSettings.EditorInputBehaviorInPlayMode savedEditorInput;

        [MenuItem("Tools/Not Alone/Auto-walk Current Session")]
        public static void Begin()
        {
            manager = Object.FindFirstObjectByType<TrialManager>();
            Stop();
            if (!EditorApplication.isPlaying || manager == null)
            {
                Debug.LogWarning("Enter Play mode in the Experiment scene first.");
                return;
            }

            // Without this Unity ignores the keys as soon as another window gets the focus
            var settings = InputSystem.settings;
            savedBackground = settings.backgroundBehavior;
            savedEditorInput = settings.editorInputBehaviorInPlayMode;
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            running = true;
            EditorApplication.update += Step;
        }

        public static void End()
        {
            Press();
            Stop();
        }

        static void Stop()
        {
            EditorApplication.update -= Step;
            if (!running) return;
            running = false;
            InputSystem.settings.backgroundBehavior = savedBackground;
            InputSystem.settings.editorInputBehaviorInPlayMode = savedEditorInput;
        }

        static void Step()
        {
            if (!EditorApplication.isPlaying || manager == null)
            {
                Stop();
                return;
            }
            if (manager.CurrentPhase == TrialManager.Phase.Finished)
            {
                End();
                return;
            }

            var head = Camera.main.transform;
            float target = manager.WalkingForward ? 0f : 180f;
            float turn = Mathf.DeltaAngle(head.eulerAngles.y, target);

            if (manager.CurrentPhase == TrialManager.Phase.Turning)
                Press(Mathf.Abs(turn) < 8f ? Key.None : turn > 0f ? Key.RightArrow : Key.LeftArrow);
            else if (manager.CurrentPhase == TrialManager.Phase.Walking)
                Press(Key.W, Avoid(head.position));
            else Press();
        }

        // Step away from an animal ahead, and drift back to the middle afterwards
        static Key Avoid(Vector3 head)
        {
            float direction = manager.WalkingForward ? 1f : -1f;
            float wanted = 0f;
            foreach (var animal in manager.Config.animals)
            {
                var instance = GameObject.Find(animal.id);
                if (instance == null) continue;
                var p = instance.transform.position;
                if ((p.z - head.z) * direction > -0.3f) wanted = -Mathf.Sign(p.x) * (0.1f + 0.05f * manager.CurrentPass);
            }
            float error = (wanted - head.x) * direction;
            return Mathf.Abs(error) < 0.06f ? Key.None : error > 0f ? Key.D : Key.A;
        }

        static void Press(params Key[] keys)
        {
            var state = new KeyboardState();
            foreach (var key in keys) if (key != Key.None) state.Set(key, true);
            InputSystem.QueueStateEvent(Keyboard.current, state);
        }
    }
}
