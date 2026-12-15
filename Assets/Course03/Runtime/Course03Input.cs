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
        public bool digitalSteer, stopOnly;
        public bool drift, item, lookback, reset;
        [System.NonSerialized] public int gamepad;

        public bool Active => throttle != 0 || steer != 0 || drift || item || lookback || reset;

        public void Pedals(float gas, float brake)
        {
            throttle = brake > 0 ? -brake : gas;
            stopOnly = brake > 0 && gas > 0;
        }

        public static KartSlotInput Merge(KartSlotInput a, KartSlotInput b)
        {
            bool steerB = Mathf.Abs(b.steer) > Mathf.Abs(a.steer);
            bool pedalB = Mathf.Abs(b.throttle) > Mathf.Abs(a.throttle);
            return new KartSlotInput
            {
                throttle = pedalB ? b.throttle : a.throttle,
                stopOnly = pedalB ? b.stopOnly : a.stopOnly,
                steer = steerB ? b.steer : a.steer,
                digitalSteer = steerB ? b.digitalSteer : a.digitalSteer,
                drift = a.drift || b.drift, item = a.item || b.item,
                lookback = a.lookback || b.lookback, reset = a.reset || b.reset,
                gamepad = b.gamepad != 0 && b.Active ? b.gamepad : a.gamepad,
            };
        }
    }

    // Split screen gives P1 the left keys plus the pad, P2 the arrows.
    public enum KeyScheme { All, LeftKeys, ArrowKeys, None }

    public static class Course03Controls
    {
        static bool fallbackBackLatch, fallbackDriftLatch, fallbackItemLatch, fallbackLookLatch, fallbackGasLatch, fallbackBrakeLatch;   // legacy fallback held-at-(re)connect latches (see ReadLocal)
        static bool fallbackFocusLost;   // set while unfocused so the return frame re-primes the latches like a reconnect
        static string fallbackPadSignature;   // joystick-name set seen on the last fallback frame; a change means a pad (dis)connected

        public static KartSlotInput ReadLocal() => ReadLocal(KeyScheme.All);

        public static KartSlotInput ReadLocal(KeyScheme scheme)
        {
            if (scheme == KeyScheme.None) return default;
            bool left = scheme != KeyScheme.ArrowKeys, arrows = scheme != KeyScheme.LeftKeys;
            var input = new KartSlotInput { digitalSteer = true };
#if ENABLE_INPUT_SYSTEM
            var k = Keyboard.current;
            if (k != null)
            {
                input.Pedals(left && k.wKey.isPressed || arrows && k.upArrowKey.isPressed ? 1 : 0,
                             left && k.sKey.isPressed || arrows && k.downArrowKey.isPressed ? 1 : 0);
                input.steer = (left && k.dKey.isPressed || arrows && k.rightArrowKey.isPressed ? 1 : 0)
                            - (left && k.aKey.isPressed || arrows && k.leftArrowKey.isPressed ? 1 : 0);
                input.drift = left && (k.spaceKey.isPressed || k.leftShiftKey.isPressed) || arrows && k.rightShiftKey.isPressed;
                input.item = left && (k.eKey.isPressed || k.leftCtrlKey.isPressed) || arrows && k.rightCtrlKey.isPressed ||
                    !left && (k.enterKey.isPressed || k.numpadEnterKey.isPressed);
                input.lookback = left ? k.cKey.isPressed || k.qKey.isPressed : k.rightAltKey.isPressed || k.deleteKey.isPressed;
                input.reset = left ? k.rKey.wasPressedThisFrame : k.backspaceKey.wasPressedThisFrame;
            }
            if (!left) return input;
            var pad = Gamepad.current;
            if (pad == null) return input;
            var p = new KartSlotInput {
                steer = pad.leftStick.ReadValue().x, drift = pad.rightShoulder.isPressed,
                item = pad.leftShoulder.isPressed, lookback = pad.buttonNorth.isPressed,
                reset = pad.selectButton.wasPressedThisFrame
            };
            for (int i = 0; i < Gamepad.all.Count; i++) if (Gamepad.all[i] == pad) p.gamepad = i + 1;
            p.Pedals(pad.buttonSouth.isPressed ? 1 : KartGamepad.Trigger(pad.rightTrigger.ReadValue()),
                pad.buttonEast.isPressed || pad.buttonWest.isPressed ? 1 : KartGamepad.Trigger(pad.leftTrigger.ReadValue()));
            return KartSlotInput.Merge(input, p);
#elif ENABLE_LEGACY_INPUT_MANAGER
            input.Pedals(left && Input.GetKey(KeyCode.W) || arrows && Input.GetKey(KeyCode.UpArrow) ? 1 : 0,
                         left && Input.GetKey(KeyCode.S) || arrows && Input.GetKey(KeyCode.DownArrow) ? 1 : 0);
            input.steer = (left && Input.GetKey(KeyCode.D) || arrows && Input.GetKey(KeyCode.RightArrow) ? 1 : 0)
                        - (left && Input.GetKey(KeyCode.A) || arrows && Input.GetKey(KeyCode.LeftArrow) ? 1 : 0);
            input.drift = left && (Input.GetKey(KeyCode.Space) || Input.GetKey(KeyCode.LeftShift)) || arrows && Input.GetKey(KeyCode.RightShift);
            input.item = left && (Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.LeftControl)) || arrows && Input.GetKey(KeyCode.RightControl) ||
                !left && (Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter));
            input.lookback = left ? Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.C) : Input.GetKey(KeyCode.RightAlt) || Input.GetKey(KeyCode.Delete);
            input.reset = Input.GetKeyDown(left ? KeyCode.R : KeyCode.Backspace);
            if (!left) return input;
            if (!KartGamepad.TryRead(out var pad))
            {
                // Horizontal combines A/D and arrows, so read the stick-only
                // axis here. Do not send the second player's keys to P1.
                bool gasBtn = Input.GetKey(KeyCode.JoystickButton0);
                bool brakeBtn = Input.GetKey(KeyCode.JoystickButton1) || Input.GetKey(KeyCode.JoystickButton2);
                bool driftBtn = Input.GetKey(KeyCode.JoystickButton5);
                bool itemBtn = Input.GetKey(KeyCode.JoystickButton4);
                bool lookBtn = Input.GetKey(KeyCode.JoystickButton3);
                bool backNow = Input.GetKey(KeyCode.JoystickButton6);
                // Held-at-(re)connect prime, mirroring KartGamepad: while disconnected every
                // read is false so the latches clear, and the joystick-name set changes on
                // (re)connect. That frame re-primes every latch from the buttons held right
                // now, so a button held through a reconnect stays suppressed until released
                // instead of firing reset/item/drift/pedals as fresh input. The old
                // entry-only prime never re-ran on this path (TryRead never succeeds here,
                // so the entry flag stayed set for the whole session).
                // Focus return primes the same latches: input reads false while unfocused, so a
                // button held across the focus loss would otherwise clear its latch and fire as a
                // fresh press (JB6 respawn) on the first focused frame.
                if (!Application.isFocused && !Application.isBatchMode) fallbackFocusLost = true;
                bool refocused = fallbackFocusLost && (Application.isFocused || Application.isBatchMode);
                if (refocused) fallbackFocusLost = false;
                string signature = string.Join("|", Input.GetJoystickNames() ?? new string[0]);
                if (refocused || fallbackPadSignature == null || signature != fallbackPadSignature)
                {
                    fallbackPadSignature = signature;
                    fallbackBackLatch = backNow; fallbackDriftLatch = driftBtn; fallbackItemLatch = itemBtn;
                    fallbackLookLatch = lookBtn; fallbackGasLatch = gasBtn; fallbackBrakeLatch = brakeBtn;
                }
                pad.Pedals(gasBtn && !fallbackGasLatch ? 1 : 0, brakeBtn && !fallbackBrakeLatch ? 1 : 0);
                if (!gasBtn) fallbackGasLatch = false;
                if (!brakeBtn) fallbackBrakeLatch = false;
                pad.steer = KartGamepad.Steering(new Vector2(Input.GetAxisRaw("KartStickX"), 0));
                pad.drift = driftBtn && !fallbackDriftLatch; if (!driftBtn) fallbackDriftLatch = false;
                pad.item = itemBtn && !fallbackItemLatch; if (!itemBtn) fallbackItemLatch = false;
                pad.lookback = lookBtn && !fallbackLookLatch; if (!lookBtn) fallbackLookLatch = false;
                pad.reset = Input.GetKeyDown(KeyCode.JoystickButton6) && !fallbackBackLatch;
                fallbackBackLatch = backNow;
            }
            else fallbackPadSignature = null;   // the XInput path owns the pad now: the next fallback entry re-primes
            return KartSlotInput.Merge(input, pad);
#else
            return input;
#endif
        }
    }
}
