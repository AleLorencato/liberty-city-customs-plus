using System;
using System.IO;
using System.Runtime.InteropServices;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public class NitroSystem : IDisposable
    {
        private readonly Config _cfg;
        private readonly NitroAudio _audio;

        private float _charge = 1.0f;
        private bool _active;
        private bool _exhaustedCooldown;
        private int _ptfxL = -1;
        private int _ptfxR = -1;
        private int _ptfxVeh = -1;
        private bool _fovBoosted;

        public float Charge { get { return _charge; } }
        public bool IsActive { get { return _active; } }

        public NitroSystem(Config cfg, string wavPath)
        {
            _cfg = cfg;
            if (File.Exists(wavPath))
            {
                try
                {
                    _audio = new NitroAudio(wavPath);
                }
                catch
                {
                    _audio = null;
                }
            }
        }

        public void Refill()
        {
            _charge = 1.0f;
            _exhaustedCooldown = false;
        }

        public void Update(int vehHandle, bool hasNitro, bool triggerHeld, bool canUse, float dt)
        {
            if (dt <= 0f || dt > 0.25f)
                dt = 0.016f;

            if (!hasNitro || vehHandle == 0 || !canUse || Natives.IS_CAR_DEAD(vehHandle) || Natives.IS_CAR_IN_WATER(vehHandle))
            {
                StopEffects();
                if (_charge < 1.0f)
                {
                    _charge += dt / _cfg.NitroRechargeSeconds;
                    if (_charge >= 1.0f)
                    {
                        _charge = 1.0f;
                        _exhaustedCooldown = false;
                    }
                }
                return;
            }

            float speed = 0f;
            Natives.GET_CAR_SPEED(vehHandle, out speed);

            bool wantBoost = triggerHeld && !_exhaustedCooldown && _charge > 0.02f && speed > 1.5f;

            if (wantBoost)
            {
                if (!_active)
                {
                    _active = true;
                    StartEffects(vehHandle);
                }

                _charge -= dt / _cfg.NitroDurationSeconds;
                if (_charge <= 0f)
                {
                    _charge = 0f;
                    _exhaustedCooldown = true;
                    StopEffects();
                }
                else
                {
                    // Apply real forward boost force in local vehicle coordinates
                    float boostForce = 12.5f * _cfg.NitroPowerMultiplier * dt * 60f * 0.016f;
                    if (!Natives.IS_CAR_IN_AIR_PROPER(vehHandle) && Natives.IS_VEHICLE_ON_ALL_WHEELS(vehHandle))
                    {
                        Natives.APPLY_FORCE_TO_CAR(vehHandle, 1, 0f, boostForce, 0f, 0f, 0f, 0f, 0, 1, 1, 1);
                    }
                    else
                    {
                        Natives.APPLY_FORCE_TO_CAR(vehHandle, 1, 0f, boostForce * 0.35f, 0f, 0f, 0f, 0f, 0, 1, 1, 1);
                    }

                    // Camera shake + subtle pad feedback
                    int cam = 0;
                    Natives.GET_GAME_CAM(out cam);
                    if (cam != 0 && Natives.DOES_CAM_EXIST(cam))
                    {
                        Natives.SET_CAM_COMPONENT_SHAKE(cam, 0, 1, 120, 0.04f * _cfg.NitroPowerMultiplier, 0.04f * _cfg.NitroPowerMultiplier, 0.02f);
                    }
                    Natives.SHAKE_PAD(0, 80, 90);
                }
            }
            else
            {
                StopEffects();
                float rechargeRate = _exhaustedCooldown ? (dt / (_cfg.NitroRechargeSeconds * 1.15f)) : (dt / _cfg.NitroRechargeSeconds);
                _charge += rechargeRate;
                if (_charge >= 1.0f)
                {
                    _charge = 1.0f;
                    _exhaustedCooldown = false;
                }
                else if (_exhaustedCooldown && _charge >= 0.30f)
                {
                    _exhaustedCooldown = false;
                }
            }
        }

        private void StartEffects(int vehHandle)
        {
            _ptfxVeh = vehHandle;
            try
            {
                if (_cfg.NitroUseCustomParticles)
                {
                    _ptfxL = Natives.START_PTFX_ON_VEH("nitro_afterburner", vehHandle, -0.5f, -2.1f, -0.2f, 0f, 0f, 0f, 0.9f);
                    _ptfxR = Natives.START_PTFX_ON_VEH("nitro_afterburner", vehHandle, 0.5f, -2.1f, -0.2f, 0f, 0f, 0f, 0.9f);
                }
                else
                {
                    _ptfxL = Natives.START_PTFX_ON_VEH("veh_backfire", vehHandle, -0.45f, -2.0f, -0.25f, 0f, 0f, 0f, 1.0f);
                    _ptfxR = Natives.START_PTFX_ON_VEH("veh_backfire", vehHandle, 0.45f, -2.0f, -0.25f, 0f, 0f, 0f, 1.0f);
                }
            }
            catch
            {
            }

            try
            {
                Natives.SET_FOV_CHANNEL_SCRIPT(true);
                _fovBoosted = true;
            }
            catch
            {
            }

            if (_audio != null)
            {
                _audio.Play();
            }
        }

        public void StopEffects()
        {
            _active = false;
            if (_ptfxL != -1)
            {
                try { Natives.STOP_PTFX(_ptfxL); } catch { }
                _ptfxL = -1;
            }
            if (_ptfxR != -1)
            {
                try { Natives.STOP_PTFX(_ptfxR); } catch { }
                _ptfxR = -1;
            }
            _ptfxVeh = -1;

            if (_fovBoosted)
            {
                try { Natives.SET_FOV_CHANNEL_SCRIPT(false); } catch { }
                _fovBoosted = false;
            }

            if (_audio != null)
            {
                _audio.Stop();
            }
        }

        public void DrawHud(bool inGarage, bool pauseMenu)
        {
            if (!_cfg.NitroShowHud || inGarage || pauseMenu)
                return;

            // Sleek native boost bar at bottom-right (works on IV, TLAD, TBoGT without replacing wtd)
            float x = 0.90f;
            float y = 0.935f;
            float w = 0.125f;
            float h = 0.015f;

            // Label
            Natives.SET_TEXT_FONT(0);
            Natives.SET_TEXT_SCALE(0.18f, 0.28f);
            Natives.SET_TEXT_COLOUR(220, 235, 255, 230);
            Natives.SET_TEXT_DROPSHADOW(true, 0, 0, 0, 200);
            Natives.SET_TEXT_PROPORTIONAL(true);
            Natives.SET_TEXT_RIGHT_JUSTIFY(false);
            Natives.SET_TEXT_CENTRE(false);
            Natives.DISPLAY_TEXT_WITH_LITERAL_STRING(x - w * 0.5f, y - 0.025f, "STRING", _exhaustedCooldown ? "NITRO (RECARGA)" : "NITRO");

            // Frame background
            Natives.DRAW_RECT(x, y, w + 0.004f, h + 0.006f, 8, 12, 18, 205);
            // Empty track
            Natives.DRAW_RECT(x, y, w, h, 35, 42, 56, 200);

            float fill = _charge < 0f ? 0f : (_charge > 1f ? 1f : _charge);
            if (fill > 0.005f)
            {
                float fw = w * fill;
                float fx = (x - w * 0.5f) + fw * 0.5f;
                int r = _active ? 255 : (_exhaustedCooldown ? 220 : 0);
                int g = _active ? 110 : (_exhaustedCooldown ? 70 : 195);
                int b = _active ? 35 : (_exhaustedCooldown ? 60 : 255);
                Natives.DRAW_RECT(fx, y, fw, h, r, g, b, 240);
            }
        }

        public void Dispose()
        {
            StopEffects();
            if (_audio != null)
            {
                _audio.Dispose();
            }
        }

        // Minimal winmm waveOut PCM16 player (no external dependencies)
        private sealed class NitroAudio : IDisposable
        {
            [StructLayout(LayoutKind.Sequential)]
            private struct WaveFormatEx
            {
                public ushort wFormatTag;
                public ushort nChannels;
                public uint nSamplesPerSec;
                public uint nAvgBytesPerSec;
                public ushort nBlockAlign;
                public ushort wBitsPerSample;
                public ushort cbSize;
            }

            [StructLayout(LayoutKind.Sequential)]
            private struct WaveHdr
            {
                public IntPtr lpData;
                public uint dwBufferLength;
                public uint dwBytesRecorded;
                public IntPtr dwUser;
                public uint dwFlags;
                public uint dwLoops;
                public IntPtr lpNext;
                public IntPtr reserved;
            }

            [DllImport("winmm.dll")] private static extern int waveOutOpen(out IntPtr hWaveOut, uint uDeviceID, ref WaveFormatEx lpFormat, IntPtr dwCallback, IntPtr dwInstance, uint fdwOpen);
            [DllImport("winmm.dll")] private static extern int waveOutPrepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);
            [DllImport("winmm.dll")] private static extern int waveOutWrite(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);
            [DllImport("winmm.dll")] private static extern int waveOutReset(IntPtr hWaveOut);
            [DllImport("winmm.dll")] private static extern int waveOutUnprepareHeader(IntPtr hWaveOut, IntPtr lpWaveOutHdr, int uSize);
            [DllImport("winmm.dll")] private static extern int waveOutClose(IntPtr hWaveOut);

            private readonly byte[] _pcm;
            private WaveFormatEx _fmt;
            private IntPtr _hOut = IntPtr.Zero;
            private IntPtr _pData = IntPtr.Zero;
            private IntPtr _pHdr = IntPtr.Zero;
            private bool _prepared;

            public NitroAudio(string path)
            {
                using (FileStream fs = File.OpenRead(path))
                using (BinaryReader br = new BinaryReader(fs))
                {
                    string riff = new string(br.ReadChars(4));
                    if (riff != "RIFF") throw new InvalidDataException("Not RIFF");
                    br.ReadUInt32();
                    string wave = new string(br.ReadChars(4));
                    if (wave != "WAVE") throw new InvalidDataException("Not WAVE");

                    bool gotFmt = false;
                    byte[] pcm = null;
                    WaveFormatEx fmt = new WaveFormatEx();

                    while (fs.Position + 8 <= fs.Length)
                    {
                        string id = new string(br.ReadChars(4));
                        uint size = br.ReadUInt32();
                        long next = fs.Position + size + (size & 1);
                        if (id == "fmt " && size >= 16)
                        {
                            fmt.wFormatTag = br.ReadUInt16();
                            fmt.nChannels = br.ReadUInt16();
                            fmt.nSamplesPerSec = br.ReadUInt32();
                            fmt.nAvgBytesPerSec = br.ReadUInt32();
                            fmt.nBlockAlign = br.ReadUInt16();
                            fmt.wBitsPerSample = br.ReadUInt16();
                            fmt.cbSize = 0;
                            gotFmt = (fmt.wFormatTag == 1 && fmt.wBitsPerSample == 16);
                        }
                        else if (id == "data" && size > 0)
                        {
                            pcm = br.ReadBytes((int)Math.Min(size, (uint)(fs.Length - fs.Position)));
                        }
                        if (next > fs.Length) break;
                        fs.Position = next;
                    }

                    if (!gotFmt || pcm == null || pcm.Length == 0)
                        throw new InvalidDataException("Expected PCM16 WAV");

                    _fmt = fmt;
                    _pcm = pcm;
                }
            }

            public void Play()
            {
                try
                {
                    Stop();
                    if (waveOutOpen(out _hOut, 0xFFFFFFFF, ref _fmt, IntPtr.Zero, IntPtr.Zero, 0) != 0)
                    {
                        _hOut = IntPtr.Zero;
                        return;
                    }

                    _pData = Marshal.AllocHGlobal(_pcm.Length);
                    Marshal.Copy(_pcm, 0, _pData, _pcm.Length);

                    WaveHdr hdr = new WaveHdr();
                    hdr.lpData = _pData;
                    hdr.dwBufferLength = (uint)_pcm.Length;
                    int hdrSize = Marshal.SizeOf(typeof(WaveHdr));
                    _pHdr = Marshal.AllocHGlobal(hdrSize);
                    Marshal.StructureToPtr(hdr, _pHdr, false);

                    if (waveOutPrepareHeader(_hOut, _pHdr, hdrSize) == 0)
                    {
                        _prepared = true;
                        waveOutWrite(_hOut, _pHdr, hdrSize);
                    }
                }
                catch
                {
                    Stop();
                }
            }

            public void Stop()
            {
                if (_hOut != IntPtr.Zero)
                {
                    try { waveOutReset(_hOut); } catch { }
                    if (_prepared && _pHdr != IntPtr.Zero)
                    {
                        try { waveOutUnprepareHeader(_hOut, _pHdr, Marshal.SizeOf(typeof(WaveHdr))); } catch { }
                        _prepared = false;
                    }
                    try { waveOutClose(_hOut); } catch { }
                    _hOut = IntPtr.Zero;
                }
                if (_pHdr != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_pHdr);
                    _pHdr = IntPtr.Zero;
                }
                if (_pData != IntPtr.Zero)
                {
                    Marshal.FreeHGlobal(_pData);
                    _pData = IntPtr.Zero;
                }
            }

            public void Dispose()
            {
                Stop();
            }
        }
    }
}
