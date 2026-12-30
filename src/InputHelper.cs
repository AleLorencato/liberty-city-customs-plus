using System;
using System.Runtime.InteropServices;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public class InputHelper
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct XPad
        {
            public ushort Buttons;
            public byte LeftTrigger;
            public byte RightTrigger;
            public short ThumbLX;
            public short ThumbLY;
            public short ThumbRX;
            public short ThumbRY;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct XState
        {
            public uint PacketNumber;
            public XPad Gamepad;
        }

        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState14(uint dwUserIndex, out XState pState);

        [DllImport("xinput1_3.dll", EntryPoint = "XInputGetState")]
        private static extern uint XInputGetState13(uint dwUserIndex, out XState pState);

        [StructLayout(LayoutKind.Sequential)]
        private struct JoyInfoEx
        {
            public int dwSize;
            public int dwFlags;
            public int dwXpos;
            public int dwYpos;
            public int dwZpos;
            public int dwRpos;
            public int dwUpos;
            public int dwVpos;
            public int dwButtons;
            public int dwButtonNumber;
            public int dwPOV;
            public int dwReserved1;
            public int dwReserved2;
        }

        [DllImport("winmm.dll")]
        private static extern int joyGetPosEx(int uJoyID, ref JoyInfoEx pji);

        private const int JOY_RETURNALL = 0xFF;

        private const ushort XINPUT_DPAD_UP = 0x0001;
        private const ushort XINPUT_DPAD_DOWN = 0x0002;
        private const ushort XINPUT_DPAD_LEFT = 0x0004;
        private const ushort XINPUT_DPAD_RIGHT = 0x0008;
        private const ushort XINPUT_LS = 0x0040;
        private const ushort XINPUT_RS = 0x0080;
        private const ushort XINPUT_LB = 0x0100;
        private const ushort XINPUT_RB = 0x0200;
        private const ushort XINPUT_A = 0x1000;
        private const ushort XINPUT_B = 0x2000;
        private const ushort XINPUT_X = 0x4000;
        private const ushort XINPUT_Y = 0x8000;

        private bool _useX14 = true;
        private bool _xinputMissing = false;

        private bool _prevA, _prevB, _prevX, _prevUp, _prevDown, _prevLeft, _prevRight, _prevNeon;
        private int _nextNavTick;
        private int _nextLRNavTick;

        public bool PadUpPressed;
        public bool PadDownPressed;
        public bool PadLeftPressed;
        public bool PadRightPressed;
        public bool PadConfirmPressed;
        public bool PadBackPressed;
        public bool PadEnterPressed;
        public bool PadNitroHeld;
        public bool PadNeonTogglePressed;
        public float RightStickX;
        public float RightStickY;
        public float TriggerZoomDelta;
        public bool UsingController;

        public void Update(string nitroBtn, string neonBtn)
        {
            PadUpPressed = false;
            PadDownPressed = false;
            PadLeftPressed = false;
            PadRightPressed = false;
            PadConfirmPressed = false;
            PadBackPressed = false;
            PadEnterPressed = false;
            PadNitroHeld = false;
            PadNeonTogglePressed = false;
            RightStickX = 0f;
            RightStickY = 0f;
            TriggerZoomDelta = 0f;

            XState xs;
            bool gotPad = TryReadXInput(out xs);
            int now = Environment.TickCount;

            if (gotPad)
            {
                UsingController = true;
                XPad g = xs.Gamepad;

                bool up = (g.Buttons & XINPUT_DPAD_UP) != 0 || g.ThumbLY > 16000;
                bool down = (g.Buttons & XINPUT_DPAD_DOWN) != 0 || g.ThumbLY < -16000;
                bool left = (g.Buttons & XINPUT_DPAD_LEFT) != 0 || g.ThumbLX < -16000;
                bool right = (g.Buttons & XINPUT_DPAD_RIGHT) != 0 || g.ThumbLX > 16000;
                bool a = (g.Buttons & XINPUT_A) != 0;
                bool b = (g.Buttons & XINPUT_B) != 0;
                bool x = (g.Buttons & XINPUT_X) != 0;

                if (up && (!_prevUp || now >= _nextNavTick))
                {
                    PadUpPressed = true;
                    _nextNavTick = now + (_prevUp ? 130 : 320);
                }
                if (down && (!_prevDown || now >= _nextNavTick))
                {
                    PadDownPressed = true;
                    _nextNavTick = now + (_prevDown ? 130 : 320);
                }
                if (left && (!_prevLeft || now >= _nextLRNavTick))
                {
                    PadLeftPressed = true;
                    _nextLRNavTick = now + (_prevLeft ? 130 : 320);
                }
                if (right && (!_prevRight || now >= _nextLRNavTick))
                {
                    PadRightPressed = true;
                    _nextLRNavTick = now + (_prevRight ? 130 : 320);
                }

                if (a && !_prevA) PadConfirmPressed = true;
                if (b && !_prevB) PadBackPressed = true;
                if (x && !_prevX) PadEnterPressed = true;

                // Configurable Nitro & Neon buttons (default: LS = L3, RS = R3 — never conflicts with RB handbrake!)
                PadNitroHeld = IsXButtonDown(g.Buttons, nitroBtn);
                bool neonDown = IsXButtonDown(g.Buttons, neonBtn);
                if (neonDown && !_prevNeon) PadNeonTogglePressed = true;

                RightStickX = NormalizeStick(g.ThumbRX);
                RightStickY = NormalizeStick(g.ThumbRY);

                float lt = g.LeftTrigger / 255.0f;
                float rt = g.RightTrigger / 255.0f;
                TriggerZoomDelta = lt - rt;

                _prevUp = up;
                _prevDown = down;
                _prevLeft = left;
                _prevRight = right;
                _prevA = a;
                _prevB = b;
                _prevX = x;
                _prevNeon = neonDown;
            }
            else
            {
                // Fallback DirectInput / DualShock / DualSense via winmm
                JoyInfoEx ji = new JoyInfoEx();
                ji.dwSize = Marshal.SizeOf(typeof(JoyInfoEx));
                ji.dwFlags = JOY_RETURNALL;
                if (joyGetPosEx(0, ref ji) == 0)
                {
                    UsingController = true;
                    bool up = ji.dwYpos < 18000 || ji.dwPOV == 0;
                    bool down = ji.dwYpos > 48000 || ji.dwPOV == 18000;
                    bool left = ji.dwXpos < 18000 || ji.dwPOV == 27000;
                    bool right = ji.dwXpos > 48000 || ji.dwPOV == 9000;
                    bool a = (ji.dwButtons & 2) != 0;   // Cross
                    bool b = (ji.dwButtons & 4) != 0;   // Circle
                    bool x = (ji.dwButtons & 1) != 0;   // Square
                    bool l3 = (ji.dwButtons & 1024) != 0;
                    bool r3 = (ji.dwButtons & 2048) != 0;

                    if (up && (!_prevUp || now >= _nextNavTick))
                    {
                        PadUpPressed = true;
                        _nextNavTick = now + (_prevUp ? 130 : 320);
                    }
                    if (down && (!_prevDown || now >= _nextNavTick))
                    {
                        PadDownPressed = true;
                        _nextNavTick = now + (_prevDown ? 130 : 320);
                    }
                    if (left && (!_prevLeft || now >= _nextLRNavTick))
                    {
                        PadLeftPressed = true;
                        _nextLRNavTick = now + (_prevLeft ? 130 : 320);
                    }
                    if (right && (!_prevRight || now >= _nextLRNavTick))
                    {
                        PadRightPressed = true;
                        _nextLRNavTick = now + (_prevRight ? 130 : 320);
                    }
                    if (a && !_prevA) PadConfirmPressed = true;
                    if (b && !_prevB) PadBackPressed = true;
                    if (x && !_prevX) PadEnterPressed = true;

                    PadNitroHeld = l3;
                    if (r3 && !_prevNeon) PadNeonTogglePressed = true;

                    // Generic DirectInput right stick (Z/R axes centered around 32767)
                    RightStickX = NormalizeAxis(ji.dwZpos);
                    RightStickY = NormalizeAxis(ji.dwRpos);

                    _prevUp = up;
                    _prevDown = down;
                    _prevLeft = left;
                    _prevRight = right;
                    _prevA = a;
                    _prevB = b;
                    _prevX = x;
                    _prevNeon = r3;
                }
                else
                {
                    UsingController = false;
                    _prevUp = _prevDown = _prevLeft = _prevRight = false;
                    _prevA = _prevB = _prevX = _prevNeon = false;
                }
            }

            // Always blend in GTA IV's native analogue right-stick if XInput/winmm didn't report movement
            // (ensures camera orbit works on ANY controller GTA IV recognizes!)
            try
            {
                int lx = 0, ly = 0, rx = 0, ry = 0;
                Natives.GET_POSITION_OF_ANALOGUE_STICKS(0, out lx, out ly, out rx, out ry);
                float nrx = NormalizeByteAxis(rx);
                float nry = NormalizeByteAxis(ry);
                if (Math.Abs(RightStickX) < 0.01f && Math.Abs(nrx) > 0.01f)
                {
                    RightStickX = nrx;
                    UsingController = true;
                }
                if (Math.Abs(RightStickY) < 0.01f && Math.Abs(nry) > 0.01f)
                {
                    RightStickY = nry;
                    UsingController = true;
                }
            }
            catch
            {
            }
        }

        private static bool IsXButtonDown(ushort buttons, string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            string n = name.ToUpperInvariant();
            if (n == "LS" || n == "L3") return (buttons & XINPUT_LS) != 0;
            if (n == "RS" || n == "R3") return (buttons & XINPUT_RS) != 0;
            if (n == "LB" || n == "L1") return (buttons & XINPUT_LB) != 0;
            if (n == "RB" || n == "R1") return (buttons & XINPUT_RB) != 0;
            if (n == "X" || n == "SQUARE") return (buttons & XINPUT_X) != 0;
            if (n == "Y" || n == "TRIANGLE") return (buttons & XINPUT_Y) != 0;
            if (n == "DPADUP" || n == "UP") return (buttons & XINPUT_DPAD_UP) != 0;
            if (n == "DPADDOWN" || n == "DOWN") return (buttons & XINPUT_DPAD_DOWN) != 0;
            if (n == "DPADLEFT" || n == "LEFT") return (buttons & XINPUT_DPAD_LEFT) != 0;
            if (n == "DPADRIGHT" || n == "RIGHT") return (buttons & XINPUT_DPAD_RIGHT) != 0;
            return (buttons & XINPUT_LS) != 0;
        }

        private bool TryReadXInput(out XState state)
        {
            state = new XState();
            if (_xinputMissing)
                return false;

            try
            {
                if (_useX14)
                {
                    return XInputGetState14(0, out state) == 0;
                }
                return XInputGetState13(0, out state) == 0;
            }
            catch (DllNotFoundException)
            {
                if (_useX14)
                {
                    _useX14 = false;
                    try
                    {
                        return XInputGetState13(0, out state) == 0;
                    }
                    catch (DllNotFoundException)
                    {
                        _xinputMissing = true;
                        return false;
                    }
                }
                _xinputMissing = true;
                return false;
            }
            catch
            {
                return false;
            }
        }

        private static float NormalizeStick(short raw)
        {
            float v = raw / 32767.0f;
            if (Math.Abs(v) < 0.16f)
                return 0f;
            return v;
        }

        private static float NormalizeAxis(int raw)
        {
            float v = (raw - 32767) / 32767.0f;
            if (Math.Abs(v) < 0.18f)
                return 0f;
            if (v > 1f) v = 1f;
            if (v < -1f) v = -1f;
            return v;
        }

        private static float NormalizeByteAxis(int raw)
        {
            // GTA IV native stick range is roughly -128..127
            float v = raw / 127.0f;
            if (Math.Abs(v) < 0.18f)
                return 0f;
            if (v > 1f) v = 1f;
            if (v < -1f) v = -1f;
            return v;
        }
    }
}
