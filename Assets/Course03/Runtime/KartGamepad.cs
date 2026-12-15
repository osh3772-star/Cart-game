using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace KartUnity.Courses
{
    // This project ships the legacy input manager. Use the Windows system
    // driver for separate analogue triggers and the two motors, without
    // changing the input backend for the menu or other players.
    public static class KartGamepad
    {
        public static float Trigger(float raw) => Mathf.InverseLerp(.10f, .96f, raw);

        public static float Steering(Vector2 stick)
        {
            float length = stick.magnitude;
            if (length <= .18f) return 0;
            float amount = Mathf.InverseLerp(.18f, .97f, length);
            return stick.x / length * amount * (.68f + .32f * amount);
        }

        // One-based id. Zero means keyboard, phone, or a generic controller
        // for which we have no way to address an individual motor.
#if ENABLE_LEGACY_INPUT_MANAGER && (UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN)
        [StructLayout(LayoutKind.Sequential)]
        struct State
        {
            public uint packet;
            public ushort buttons;
            public byte left, right;
            public short x, y, secondX, secondY;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct Motors { public ushort low, high; }

        [DllImport("xinput1_4.dll")]
        static extern uint XInputGetState(uint index, out State state);
        [DllImport("xinput1_4.dll")]
        static extern uint XInputSetState(uint index, ref Motors speeds);

        static bool unavailable;
        static int id;
        static float scanAt;
        static bool back;
        static bool driftLatch, itemLatch, lookLatch, gasLatch, brakeLatch;   // "held at (re)connect" suppression latches
        static bool pendingPrime;
        static bool ReadState(out State state)
        {
            state = default;
            if (unavailable || !Application.isPlaying || Application.isBatchMode) return false;
            // While unfocused no state is read, so a button pressed then would look fresh on
            // focus return. Re-prime the held-at-connect latches so it reads as already held.
            if (!Application.isFocused) { if (id != 0) pendingPrime = true; return false; }
            try
            {
                if (id != 0)
                {
                    if (XInputGetState((uint)(id - 1), out state) == 0) return true;
                    id = 0;
                    back = driftLatch = itemLatch = lookLatch = gasLatch = brakeLatch = false;
                }
                if (Time.realtimeSinceStartup < scanAt) return false;
                scanAt = Time.realtimeSinceStartup + .75f;
                for (uint i = 0; i < 4; i++)
                {
                    if (XInputGetState(i, out state) != 0) continue;
                    id = (int)i + 1;
                    pendingPrime = true;
                    return true;
                }
            }
            catch (DllNotFoundException) { unavailable = true; }
            catch (EntryPointNotFoundException) { unavailable = true; }
            return false;
        }
#endif
        public static bool TryRead(out KartSlotInput sample)
        {
            sample = default;
#if ENABLE_LEGACY_INPUT_MANAGER && (UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN)
            if (!ReadState(out var s)) return false;
            bool Button(int bits) => (s.buttons & bits) != 0;
            bool reset = Button(0x20), driftBtn = Button(0x200), itemBtn = Button(0x100),
                 lookBtn = Button(0x8000), gasBtn = Button(0x1000), brakeBtn = Button(0x6000);
            if (pendingPrime)
            {
                back = reset; driftLatch = driftBtn; itemLatch = itemBtn;
                lookLatch = lookBtn; gasLatch = gasBtn; brakeLatch = brakeBtn; pendingPrime = false;
            }
            // A button held through (re)connect reads false until its first release: the latch
            // is primed on the connect frame and clears on release, while normal presses pass
            // through as levels (drift/item are held-state inputs, not edges).
            bool drift = driftBtn && !driftLatch; if (!driftBtn) driftLatch = false;
            bool item = itemBtn && !itemLatch; if (!itemBtn) itemLatch = false;
            bool lookback = lookBtn && !lookLatch; if (!lookBtn) lookLatch = false;
            float gas = gasBtn ? (gasLatch ? 0f : 1f) : Trigger(s.right / 255f); if (!gasBtn) gasLatch = false;
            float brake = brakeBtn ? (brakeLatch ? 0f : 1f) : Trigger(s.left / 255f); if (!brakeBtn) brakeLatch = false;
            int arrows = (Button(8) ? 1 : 0) - (Button(4) ? 1 : 0);
            sample = new KartSlotInput {
                steer = arrows != 0 ? arrows : Steering(new Vector2(s.x, s.y) / 32768f),
                digitalSteer = arrows != 0, drift = drift, item = item,
                lookback = lookback, reset = reset && !back, gamepad = id
            };
            sample.Pedals(gas, brake);
            back = reset;
            return true;
#else
            return false;
#endif
        }

        public static void Rumble(int pad, float low, float high)
        {
            if (pad <= 0 || pad > 4 || Application.isBatchMode) return;
            if ((low > 0 || high > 0) && (!Application.isPlaying || !Application.isFocused)) return;
#if ENABLE_INPUT_SYSTEM
            if (pad <= UnityEngine.InputSystem.Gamepad.all.Count)
                UnityEngine.InputSystem.Gamepad.all[pad - 1].SetMotorSpeeds(Mathf.Clamp01(low), Mathf.Clamp01(high));
#elif ENABLE_LEGACY_INPUT_MANAGER && (UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN)
            if (unavailable) return;
            var v = new Motors { low = (ushort)(65535 * Mathf.Clamp01(low)), high = (ushort)(65535 * Mathf.Clamp01(high)) };
            try { XInputSetState((uint)(pad - 1), ref v); }
            catch (DllNotFoundException) { unavailable = true; }
            catch (EntryPointNotFoundException) { unavailable = true; }
#endif
        }
    }
}
