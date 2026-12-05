using LonesomeCipher.Kickstart2D.Runtime;
using UnityEditor;
using UnityEngine;

namespace LonesomeCipher.Kickstart2D.Editor
{
    /// <summary>
    /// Action Linker subsystem for Kickstart2D.
    /// Diagnoses and verifies input pipeline bindings for character archetypes,
    /// ensuring smooth out-of-the-box locomotion across legacy and new input systems.
    /// </summary>
    public static class KickstartActionLinker
    {
        public struct InputStatus
        {
            public bool HasHorizontalAxis;
            public bool HasJumpButton;
            public string InputSystemType;
            public string DiagnosticsMessage;
        }

        public static InputStatus CheckInputSystemStatus()
        {
            InputStatus status = new InputStatus();

            // Detect active input subsystem
#if ENABLE_INPUT_SYSTEM && !ENABLE_LEGACY_INPUT_MANAGER
            status.InputSystemType = "New Input System (com.unity.inputsystem)";
            status.HasHorizontalAxis = true;
            status.HasJumpButton = true;
            status.DiagnosticsMessage = "New Input System is active. Key fallbacks (WASD/Space) and actions are operational.";
#elif ENABLE_INPUT_SYSTEM && ENABLE_LEGACY_INPUT_MANAGER
            status.InputSystemType = "Hybrid (Both Input Systems Enabled)";
            status.HasHorizontalAxis = TestAxis("Horizontal");
            status.HasJumpButton = TestButton("Jump");
            status.DiagnosticsMessage = "Hybrid input mode detected. Both legacy axes and direct key fallbacks are active.";
#else
            status.InputSystemType = "Standard Input Manager";
            status.HasHorizontalAxis = TestAxis("Horizontal");
            status.HasJumpButton = TestButton("Jump");
            status.DiagnosticsMessage = status.HasHorizontalAxis && status.HasJumpButton
                ? "Standard 'Horizontal' and 'Jump' axes detected and ready."
                : "Standard axes need verification. Direct WASD & Space fallbacks remain active.";
#endif
            return status;
        }

        private static bool TestAxis(string axisName)
        {
            try
            {
                Input.GetAxisRaw(axisName);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static bool TestButton(string buttonName)
        {
            try
            {
                Input.GetButton(buttonName);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static bool LinkControllerToTarget(GameObject target, string horizontalAxis, string jumpButton)
        {
            if (target == null) return false;

            var controller = target.GetComponent<KickstartPlayerController2D>();
            if (controller == null)
            {
                controller = Undo.AddComponent<KickstartPlayerController2D>(target);
            }

            SerializedObject so = new SerializedObject(controller);
            var hProp = so.FindProperty("horizontalAxis");
            var jProp = so.FindProperty("jumpButton");
            if (hProp != null) hProp.stringValue = horizontalAxis;
            if (jProp != null) jProp.stringValue = jumpButton;
            so.ApplyModifiedProperties();

            controller.ConfigurePhysicsDefaults();
            EditorUtility.SetDirty(target);
            return true;
        }

        public static void LinkControllerToSelected(string horizontalAxis, string jumpButton)
        {
            GameObject target = Selection.activeGameObject;
            if (target == null)
            {
                EditorUtility.DisplayDialog("Action Linker", "Select a character GameObject in Hierarchy to link input actions.", "OK");
                return;
            }

            if (LinkControllerToTarget(target, horizontalAxis, jumpButton))
            {
                EditorUtility.DisplayDialog("Action Linker Complete", $"Successfully linked axes ('{horizontalAxis}', '{jumpButton}') to '{target.name}'.", "OK");
            }
        }

        public static GameObject FindScenePlayer()
        {
            var controller = Object.FindAnyObjectByType<KickstartPlayerController2D>();
            if (controller != null) return controller.gameObject;

            GameObject taggedPlayer = GameObject.FindWithTag("Player");
            if (taggedPlayer != null) return taggedPlayer;

            return null;
        }
    }
}
