using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

namespace KartUnity.Courses
{
    // One player slot's controls, whatever device they come from (keyboard, gamepad or phone).
    [System.Serializable]
    public struct KartSlotInput
    {
        public float throttle;   // -1 brake / reverse .. +1 accelerate
        public float steer;      // -1 left .. +1 right
        public bool drift;       // held
        public bool item;        // held; use fires on the press
        public bool lookback;    // held
        public bool reset;       // pressed this frame (keyboard / gamepad only)

        public static KartSlotInput Merge(KartSlotInput a, KartSlotInput b) => new KartSlotInput
        {
            throttle = Mathf.Abs(a.throttle) >= Mathf.Abs(b.throttle) ? a.throttle : b.throttle,
            steer = Mathf.Abs(a.steer) >= Mathf.Abs(b.steer) ? a.steer : b.steer,
            drift = a.drift || b.drift,
            item = a.item || b.item,
            lookback = a.lookback || b.lookback,
            reset = a.reset || b.reset,
        };
    }

    // Keyboard and gamepad for the test drive.
    // Keyboard: W/S or Up/Down throttle and brake, A/D or Left/Right steer, Space or Shift drift,
    //           E or Ctrl item, C or Q look back, R reset.
    // Gamepad:  left stick steer, A or right trigger accelerate, B, X or left trigger brake, RB drift,
    //           LB item, Y look back, View/Back reset.
    // Which keys a local slot listens to. Split screen gives P1 the left of the keyboard and P2 the arrows.
    public enum KeyScheme { All, LeftKeys, ArrowKeys, None }

    public static class Course03Controls
    {
        // Split-screen schemes (UNITY_REBUILD_PROMPT 3-3): P1 = WASD + Space drift, E item, Q look back, R reset, plus gamepads;
        // P2 = arrows + Right Shift drift, Right Ctrl / Enter item, Right Alt / Delete look back, Backspace reset.
        public static KartSlotInput ReadLocal(KeyScheme scheme)
        {
            if (scheme == KeyScheme.All) return ReadLocal();
            if (scheme == KeyScheme.None) return default;
            var input = new KartSlotInput();
#if ENABLE_LEGACY_INPUT_MANAGER
            if (scheme == KeyScheme.LeftKeys)
            {
                input.throttle = (Input.GetKey(KeyCode.W) ? 1 : 0) - (Input.GetKey(KeyCode.S) ? 1 : 0);
                input.steer = (Input.GetKey(KeyCode.D) ? 1 : 0) - (Input.GetKey(KeyCode.A) ? 1 : 0);
                input.drift = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift);
                input.item = Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.LeftControl);
                input.lookback = Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.C);
                input.reset = Input.GetKeyDown(KeyCode.R);
                var pad = new KartSlotInput
                {
                    throttle = (Input.GetKey(KeyCode.JoystickButton0) ? 1 : 0) - (Input.GetKey(KeyCode.JoystickButton1) || Input.GetKey(KeyCode.JoystickButton2) ? 1 : 0),
                    steer = Deadzone(StickX()),
                    drift = Input.GetKey(KeyCode.JoystickButton5),
                    item = Input.GetKey(KeyCode.JoystickButton4),
                    lookback = Input.GetKey(KeyCode.JoystickButton3),
                    reset = Input.GetKeyDown(KeyCode.JoystickButton6),
                };
                input = KartSlotInput.Merge(input, pad);
            }
            else
            {
                input.throttle = (Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
                input.steer = (Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
                input.drift = Input.GetKey(KeyCode.RightShift);
                input.item = Input.GetKey(KeyCode.RightControl) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter);
                input.lookback = Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.Delete);
                input.reset = Input.GetKeyDown(KeyCode.Backspace);
            }
#endif
            return input;
        }

        public static KartSlotInput ReadLocal()
        {
            var input = new KartSlotInput();
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                input.throttle = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
                input.steer = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
                input.drift = k.spaceKey.isPressed || k.leftShiftKey.isPressed || k.rightShiftKey.isPressed;
                input.item = k.eKey.isPressed || k.leftCtrlKey.isPressed || k.rightCtrlKey.isPressed;
                input.lookback = k.cKey.isPressed || k.qKey.isPressed;
                input.reset = k.rKey.wasPressedThisFrame;
            }
            var pad = Gamepad.current;
            if (pad != null)
            {
                var p = new KartSlotInput
                {
                    throttle = Mathf.Max(pad.rightTrigger.ReadValue(), pad.buttonSouth.isPressed ? 1 : 0) - Mathf.Max(pad.leftTrigger.ReadValue(), pad.buttonEast.isPressed || pad.buttonWest.isPressed ? 1 : 0),
                    steer = Deadzone(pad.leftStick.ReadValue().x),
                    drift = pad.rightShoulder.isPressed,
                    item = pad.leftShoulder.isPressed,
                    lookback = pad.buttonNorth.isPressed,
                    reset = pad.selectButton.wasPressedThisFrame,
                };
                input = KartSlotInput.Merge(input, p);
            }
#elif ENABLE_LEGACY_INPUT_MANAGER
            input.throttle = (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            input.steer = (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            input.drift = Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            input.item = Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            input.lookback = Input.GetKey(KeyCode.C) || Input.GetKey(KeyCode.Q);
            input.reset = Input.GetKeyDown(KeyCode.R);
            // Xbox layout under the legacy input manager: 0 A, 1 B, 2 X, 3 Y, 4 LB, 5 RB, 6 View.
            var pad = new KartSlotInput
            {
                throttle = (Input.GetKey(KeyCode.JoystickButton0) ? 1 : 0) - (Input.GetKey(KeyCode.JoystickButton1) || Input.GetKey(KeyCode.JoystickButton2) ? 1 : 0),
                steer = Deadzone(StickX()),
                drift = Input.GetKey(KeyCode.JoystickButton5),
                item = Input.GetKey(KeyCode.JoystickButton4),
                lookback = Input.GetKey(KeyCode.JoystickButton3),
                reset = Input.GetKeyDown(KeyCode.JoystickButton6),
            };
            input = KartSlotInput.Merge(input, pad);
#endif
            return input;
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        static bool stickAxisMissing;
        static float StickX()
        {
            if (stickAxisMissing) return 0f;
            try { return Input.GetAxisRaw("Horizontal"); }
            catch (System.ArgumentException) { stickAxisMissing = true; return 0f; }
        }
#endif

        public static float Deadzone(float v, float zone = .12f) =>
            Mathf.Abs(v) <= zone ? 0f : Mathf.Sign(v) * (Mathf.Abs(v) - zone) / (1f - zone);
    }
}
