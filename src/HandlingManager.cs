using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using IVSDKDotNet;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public struct VehicleStats
    {
        public float Speed;        // 0..1
        public float Acceleration; // 0..1
        public float Braking;      // 0..1
        public float Traction;     // 0..1
        public float Suspension;   // 0..1 (stiffness / control)
    }

    public class TunedVehicleState
    {
        public int Handle;
        public uint ModelHash;
        public IntPtr OriginalPtr;
        public IntPtr RawAlloc;
        public IntPtr ClonedPtr;
        public byte[] OriginalBytes;
        public byte[] LastWrittenBytes;

        public int HandlingTier;    // 0..3
        public int TurboTier;       // 0..3
        public int SuspensionPreset;// 0..4
        public bool BulletproofTires;
        public bool BulletproofBody;
        public int NeonColorIndex;  // 0 = Off
        public bool NeonEnabled;
        public bool HasNitro;

        public bool ConflictDetected;

        // Cached original CWheel suspension geometry (for live visual ride-height tuning)
        public int WheelsOffset;
        public int WheelCount;
        public float[] OrigWheelRadius;
        public float[] OrigWheelF18;
        public float[] OrigWheelF1C;
        public float[] OrigWheelF20;
        public float[] OrigWheelPosZ;
    }

    public class HandlingManager
    {
        // Confirmed on GTA IV Complete Edition 1.2.0.59 (auto-detector falls back to 0x0E18 etc. on 1.0.7.0/1.0.8.0)
        private const int DEFAULT_HANDLING_OFFSET = 0x0DC8;
        private int _handlingOffset = DEFAULT_HANDLING_OFFSET;
        private bool _offsetVerified;
        private const int HANDLING_SIZE = 0x110;

        // Confirmed on GTA IV Complete Edition 1.2.0.59 (1.0.7.0/1.0.8.0 is 0x0FD0)
        private const int DEFAULT_WHEELS_OFFSET = 0x0F80;
        private int _wheelsOffset = DEFAULT_WHEELS_OFFSET;
        private const int WHEEL_SIZE = 0x170;
        private const int WOFF_RADIUS = 0x08;
        private const int WOFF_DISC_RADIUS = 0x0C;
        private const int WOFF_RAY_LEN = 0x18;      // Radius + TotalTravel
        private const int WOFF_TOTAL_TRAVEL = 0x1C; // UpperLimit - LowerLimit
        private const int WOFF_DROOP = 0x20;        // -LowerLimit (rest droop)
        private const int WOFF_POS_Z = 0x68;        // local wheel rest mount Z
        private const int WOFF_EXT_CUR = 0x70;
        private const int WOFF_EXT_PREV = 0x74;
        private const int WOFF_EXT_VIS = 0x78;
        private const int WOFF_HEALTH = 0x15C;
        private const int WOFF_TIRE_HEALTH = 0x160;

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORY_BASIC_INFORMATION
        {
            public IntPtr BaseAddress;
            public IntPtr AllocationBase;
            public uint AllocationProtect;
            public IntPtr RegionSize;
            public uint State;
            public uint Protect;
            public uint Type;
        }

        [DllImport("kernel32.dll")]
        private static extern IntPtr VirtualQuery(IntPtr lpAddress, out MEMORY_BASIC_INFORMATION lpBuffer, uint dwLength);

        private const uint MEM_COMMIT = 0x1000;
        private const uint PAGE_GUARD = 0x100;
        private const uint PAGE_NOACCESS = 0x01;

        private static bool IsReadableMemory(IntPtr addr, int size)
        {
            long a = addr.ToInt64();
            if (a < 0x10000L || a > 0x7FFFF000L)
                return false;

            MEMORY_BASIC_INFORMATION mbi;
            if (VirtualQuery(addr, out mbi, (uint)Marshal.SizeOf(typeof(MEMORY_BASIC_INFORMATION))) == IntPtr.Zero)
                return false;

            if (mbi.State != MEM_COMMIT)
                return false;
            if ((mbi.Protect & PAGE_NOACCESS) != 0 || (mbi.Protect & PAGE_GUARD) != 0)
                return false;

            // Readable protections: 0x02(RO), 0x04(RW), 0x08(WC), 0x20(ER), 0x40(ERW), 0x80(EWC)
            uint p = mbi.Protect & 0xFF;
            bool readable = (p == 0x02 || p == 0x04 || p == 0x08 || p == 0x20 || p == 0x40 || p == 0x80);
            if (!readable)
                return false;

            long regionEnd = mbi.BaseAddress.ToInt64() + mbi.RegionSize.ToInt64();
            return (a + size) <= regionEnd;
        }

        private static bool IsValidHandlingBlock(byte[] buf, out string name)
        {
            name = "";
            if (buf == null || buf.Length < HANDLING_SIZE)
                return false;

            // Check ASCII uppercase handling name at 0x00..0x0F (e.g. "REBLA", "TAXI", "INFERNUS")
            int len = 0;
            for (int i = 0; i < 16; i++)
            {
                byte c = buf[i];
                if (c == 0) break;
                bool ok = (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9') || c == '_' || (c >= 'a' && c <= 'z');
                if (!ok) return false;
                len++;
            }
            if (len < 2) return false;

            float mass = ReadFloat(buf, OFF_MASS);
            float df = ReadFloat(buf, OFF_DRIVE_FORCE);
            float v = ReadFloat(buf, OFF_V);
            float brake = ReadFloat(buf, OFF_BRAKE_FORCE);
            float gripMax = ReadFloat(buf, OFF_TRACTION_MAX);
            float gripMaxInv = ReadFloat(buf, OFF_TRACTION_MAX_INV);
            float suspF = ReadFloat(buf, OFF_SUSP_FORCE);

            if (!IsRange(mass, 80f, 35000f)) return false;
            if (!IsRange(df, 0.02f, 3.0f)) return false;
            if (!IsRange(v, 5f, 350f)) return false;
            if (!IsRange(brake, 0.02f, 3.0f)) return false;
            if (!IsRange(gripMax, 0.3f, 8.0f)) return false;
            if (!IsRange(gripMaxInv, 0.05f, 4.0f)) return false;
            if (!IsRange(suspF, 0.15f, 20.0f)) return false;

            // Key GTA IV tHandlingData invariant: TractionCurveMax * TractionCurveMaxPercent == ~1.0f
            float invCheck = gripMax * gripMaxInv;
            if (invCheck < 0.85f || invCheck > 1.15f)
                return false;

            name = System.Text.Encoding.ASCII.GetString(buf, 0, len);
            return true;
        }

        private static bool IsRange(float v, float min, float max)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v) && v >= min && v <= max;
        }

        private bool TryValidateCandidate(IntPtr vehPtr, int off, out IntPtr handlingPtr, out byte[] buf, out string name)
        {
            handlingPtr = IntPtr.Zero;
            buf = null;
            name = "";

            IntPtr slotAddr = new IntPtr(vehPtr.ToInt64() + off);
            if (!IsReadableMemory(slotAddr, 4))
                return false;

            IntPtr hp = Marshal.ReadIntPtr(slotAddr);
            long hpVal = hp.ToInt64();
            if (hpVal < 0x10000L || (hpVal & 3L) != 0)
                return false;

            if (!IsReadableMemory(hp, HANDLING_SIZE))
                return false;

            byte[] tmp = new byte[HANDLING_SIZE];
            Marshal.Copy(hp, tmp, 0, HANDLING_SIZE);
            if (!IsValidHandlingBlock(tmp, out name))
                return false;

            handlingPtr = hp;
            buf = tmp;
            return true;
        }

        // Verified tHandlingData offsets from IVSDKDotNetWrapper.dll
        private const int OFF_MASS = 0x10;
        private const int OFF_DRAG = 0x14;
        private const int OFF_COM_Z = 0x28;
        private const int OFF_DRIVE_FORCE = 0x44;
        private const int OFF_DRIVE_INERTIA = 0x48;
        private const int OFF_V_TIMES12 = 0x4C;
        private const int OFF_V = 0x50;
        private const int OFF_V_GEAR_R = 0x54;
        private const int OFF_V_GEAR_1 = 0x58;
        private const int OFF_V_GEAR_7 = 0x70;
        private const int OFF_BRAKE_FORCE = 0x74;
        private const int OFF_BRAKE_FORCE_F = 0x78;
        private const int OFF_BRAKE_FORCE_R = 0x7C;
        private const int OFF_TRACTION_MAX = 0x8C;
        private const int OFF_TRACTION_MAX_INV = 0x90;
        private const int OFF_TRACTION_MIN = 0x94;
        private const int OFF_TRACTION_MIN_INV = 0x98;
        private const int OFF_SUSP_FORCE = 0xB4;
        private const int OFF_SUSP_COMP = 0xB8;
        private const int OFF_SUSP_REBOUND = 0xBC;
        private const int OFF_SUSP_UPPER = 0xC0;
        private const int OFF_SUSP_LOWER = 0xC4;
        private const int OFF_SUSP_RAISE = 0xC8;

        private readonly Dictionary<int, TunedVehicleState> _vehicles = new Dictionary<int, TunedVehicleState>();
        private readonly Config _cfg;
        private readonly string _diagLogPath;
        private bool _diagLogged;
        private int _lastScanLogTick;

        public HandlingManager(Config cfg, string diagLogPath)
        {
            _cfg = cfg;
            _diagLogPath = diagLogPath;
        }

        [HandleProcessCorruptedStateExceptions]
        private bool TryReadOriginalHandling(int vehHandle, TunedVehicleState st)
        {
            try
            {
                IntPtr vehPtr = GetVehiclePointer(vehHandle);
                if (vehPtr == IntPtr.Zero || !IsReadableMemory(vehPtr, 0x100))
                    return false;

                IntPtr curHandlingPtr = IntPtr.Zero;
                byte[] buf = null;
                string hName = "";

                // 1) Try cached/default offset first
                if (!TryValidateCandidate(vehPtr, _handlingOffset, out curHandlingPtr, out buf, out hName))
                {
                    // 2) Auto-scan CVehicle for the real tHandlingData* pointer (handles 1.0.7.0 / 1.0.8.0 / 1.2.0.59!)
                    bool found = false;
                    // Common region first (0x0C00..0x1300)
                    for (int off = 0x0C00; off <= 0x1300; off += 4)
                    {
                        if (TryValidateCandidate(vehPtr, off, out curHandlingPtr, out buf, out hName))
                        {
                            _handlingOffset = off;
                            _offsetVerified = true;
                            found = true;
                            LogDiag("AUTO_FOUND_OFFSET=0x" + off.ToString("X") + " veh=" + vehHandle + " ptr=0x" + vehPtr.ToInt64().ToString("X") + " hPtr=0x" + curHandlingPtr.ToInt64().ToString("X") + " name=" + hName);
                            break;
                        }
                    }

                    // Fallback wider scan (0x0040..0x0C00) if not found in common region
                    if (!found)
                    {
                        for (int off = 0x0040; off < 0x0C00; off += 4)
                        {
                            if (TryValidateCandidate(vehPtr, off, out curHandlingPtr, out buf, out hName))
                            {
                                _handlingOffset = off;
                                _offsetVerified = true;
                                found = true;
                                LogDiag("AUTO_FOUND_WIDE_OFFSET=0x" + off.ToString("X") + " veh=" + vehHandle + " ptr=0x" + vehPtr.ToInt64().ToString("X") + " hPtr=0x" + curHandlingPtr.ToInt64().ToString("X") + " name=" + hName);
                                break;
                            }
                        }
                    }

                    if (!found)
                    {
                        int now = Environment.TickCount;
                        if (now - _lastScanLogTick > 3000)
                        {
                            _lastScanLogTick = now;
                            IVPool pool = IVPools.GetVehiclePool();
                            string pInfo = pool != null ? ("count=" + pool.Count + " used=" + pool.Used + " entrySz=" + pool.EntrySize) : "pool=null";
                            LogDiag("SCAN_FAILED veh=" + vehHandle + " ptr=0x" + vehPtr.ToInt64().ToString("X") + " " + pInfo);
                        }
                        return false;
                    }
                }
                else
                {
                    _offsetVerified = true;
                }

                st.OriginalPtr = curHandlingPtr;
                st.OriginalBytes = buf;

                if (!_diagLogged)
                {
                    _diagLogged = true;
                    LogDiag("OK off=0x" + _handlingOffset.ToString("X") + " name=" + hName
                        + " mass=" + ReadFloat(buf, OFF_MASS).ToString("0.0", CultureInfo.InvariantCulture)
                        + " df=" + ReadFloat(buf, OFF_DRIVE_FORCE).ToString("0.000", CultureInfo.InvariantCulture)
                        + " V=" + ReadFloat(buf, OFF_V).ToString("0.00", CultureInfo.InvariantCulture)
                        + " brake=" + ReadFloat(buf, OFF_BRAKE_FORCE).ToString("0.000", CultureInfo.InvariantCulture)
                        + " gripMax=" + ReadFloat(buf, OFF_TRACTION_MAX).ToString("0.000", CultureInfo.InvariantCulture)
                        + " suspF=" + ReadFloat(buf, OFF_SUSP_FORCE).ToString("0.000", CultureInfo.InvariantCulture)
                        + " comZ=" + ReadFloat(buf, OFF_COM_Z).ToString("0.000", CultureInfo.InvariantCulture));
                }
                CacheOriginalWheels(vehPtr, st);
                return true;
            }
            catch (Exception ex)
            {
                LogDiag("READ_ERR veh=" + vehHandle + " " + ex.GetType().Name + ": " + ex.Message);
                return false;
            }
        }

        private bool TryValidateWheelsAt(IntPtr vehPtr, int off, out IntPtr wPtr, out int count)
        {
            wPtr = IntPtr.Zero;
            count = 0;

            IntPtr pSlot = new IntPtr(vehPtr.ToInt64() + off);
            IntPtr cSlot = new IntPtr(vehPtr.ToInt64() + off + 4);
            if (!IsReadableMemory(pSlot, 8)) return false;

            int c = Marshal.ReadInt32(cSlot);
            if (c < 2 || c > 10) return false;

            IntPtr wp = Marshal.ReadIntPtr(pSlot);
            long wVal = wp.ToInt64();
            if (wVal < 0x10000L || (wVal & 3L) != 0) return false;
            if (!IsReadableMemory(wp, WHEEL_SIZE * c)) return false;

            byte[] w0 = new byte[WHEEL_SIZE];
            Marshal.Copy(wp, w0, 0, WHEEL_SIZE);
            float r0 = ReadFloat(w0, WOFF_RADIUS);
            float dr0 = ReadFloat(w0, WOFF_DISC_RADIUS);
            float h0 = ReadFloat(w0, WOFF_HEALTH);
            float th0 = ReadFloat(w0, WOFF_TIRE_HEALTH);
            if (!IsRange(r0, 0.15f, 0.90f)) return false;
            if (!IsRange(dr0, 0.05f, 0.70f)) return false;
            if (r0 <= dr0) return false;
            if (!IsRange(h0, 0f, 2000f) || !IsRange(th0, 0f, 2000f)) return false;

            wPtr = wp;
            count = c;
            return true;
        }

        [HandleProcessCorruptedStateExceptions]
        private void CacheOriginalWheels(IntPtr vehPtr, TunedVehicleState st)
        {
            if (st.OrigWheelPosZ != null)
                return;

            try
            {
                IntPtr wPtr;
                int count;
                int foundOff = _wheelsOffset;
                if (!TryValidateWheelsAt(vehPtr, foundOff, out wPtr, out count))
                {
                    bool found = false;
                    for (int off = 0x0E50; off <= 0x1150; off += 4)
                    {
                        if (TryValidateWheelsAt(vehPtr, off, out wPtr, out count))
                        {
                            foundOff = off;
                            _wheelsOffset = off;
                            found = true;
                            break;
                        }
                    }
                    if (!found) return;
                }

                st.WheelsOffset = foundOff;
                st.WheelCount = count;
                st.OrigWheelRadius = new float[count];
                st.OrigWheelF18 = new float[count];
                st.OrigWheelF1C = new float[count];
                st.OrigWheelF20 = new float[count];
                st.OrigWheelPosZ = new float[count];

                byte[] wb = new byte[WHEEL_SIZE];
                for (int i = 0; i < count; i++)
                {
                    IntPtr wi = new IntPtr(wPtr.ToInt64() + i * WHEEL_SIZE);
                    Marshal.Copy(wi, wb, 0, WHEEL_SIZE);
                    st.OrigWheelRadius[i] = ReadFloat(wb, WOFF_RADIUS);
                    st.OrigWheelF18[i] = ReadFloat(wb, WOFF_RAY_LEN);
                    st.OrigWheelF1C[i] = ReadFloat(wb, WOFF_TOTAL_TRAVEL);
                    st.OrigWheelF20[i] = ReadFloat(wb, WOFF_DROOP);
                    st.OrigWheelPosZ[i] = ReadFloat(wb, WOFF_POS_Z);
                }

                LogDiag("WHEELS_CACHED off=0x" + foundOff.ToString("X") + " count=" + count
                    + " f18=" + st.OrigWheelF18[0].ToString("0.000", CultureInfo.InvariantCulture)
                    + " f1c=" + st.OrigWheelF1C[0].ToString("0.000", CultureInfo.InvariantCulture)
                    + " f20=" + st.OrigWheelF20[0].ToString("0.000", CultureInfo.InvariantCulture)
                    + " posZ=" + st.OrigWheelPosZ[0].ToString("0.000", CultureInfo.InvariantCulture));
            }
            catch (Exception ex)
            {
                LogDiag("WHEEL_CACHE_ERR " + ex.Message);
            }
        }

        [HandleProcessCorruptedStateExceptions]
        private void ApplyLiveWheelHeight(IntPtr vehPtr, TunedVehicleState st, float raiseDelta)
        {
            try
            {
                if (st.OrigWheelPosZ == null)
                    CacheOriginalWheels(vehPtr, st);
                if (st.OrigWheelPosZ == null)
                    return;

                IntPtr wPtr;
                int count;
                if (!TryValidateWheelsAt(vehPtr, st.WheelsOffset, out wPtr, out count))
                    return;

                int n = Math.Min(count, st.OrigWheelPosZ.Length);
                for (int i = 0; i < n; i++)
                {
                    IntPtr wi = new IntPtr(wPtr.ToInt64() + i * WHEEL_SIZE);
                    if (!IsReadableMemory(wi, WHEEL_SIZE))
                        continue;

                    // Split raiseDelta cleanly between wheel mount Z (visual arch tuck) & ray/droop (physics height)
                    // Negative raiseDelta = LOWER car: move wheel hub UP (+Z) toward fender & shorten droop
                    // Positive raiseDelta = RAISE car (Off-Road): move wheel hub DOWN (-Z) & lengthen droop
                    float origZ = st.OrigWheelPosZ[i];
                    float origF20 = st.OrigWheelF20[i];
                    float origF1C = st.OrigWheelF1C[i];
                    float origR = st.OrigWheelRadius[i];

                    float mountShift = -raiseDelta * 0.65f;
                    float droopShift = raiseDelta * 0.35f;

                    float newZ = origZ + mountShift;
                    float newF20 = origF20 + droopShift;
                    if (newF20 < 0.04f) newF20 = 0.04f;
                    if (newF20 > 0.45f) newF20 = 0.45f;

                    float appliedDroop = newF20 - origF20;
                    float newF1C = origF1C + appliedDroop;
                    if (newF1C < 0.14f) newF1C = 0.14f;
                    if (newF1C > 0.65f) newF1C = 0.65f;

                    float newF18 = origR + newF1C;

                    WriteFloatPtr(wi, WOFF_RAY_LEN, newF18);
                    WriteFloatPtr(wi, WOFF_TOTAL_TRAVEL, newF1C);
                    WriteFloatPtr(wi, WOFF_DROOP, newF20);
                    WriteFloatPtr(wi, WOFF_POS_Z, newZ);
                    WriteFloatPtr(wi, WOFF_EXT_CUR, newF20);
                    WriteFloatPtr(wi, WOFF_EXT_PREV, newF20);
                    WriteFloatPtr(wi, WOFF_EXT_VIS, newF20);
                }
            }
            catch (Exception ex)
            {
                LogDiag("WHEEL_APPLY_ERR " + ex.Message);
            }
        }

        private static void WriteFloatPtr(IntPtr basePtr, int offset, float val)
        {
            byte[] b = BitConverter.GetBytes(val);
            Marshal.Copy(b, 0, new IntPtr(basePtr.ToInt64() + offset), 4);
        }

        private void LogDiag(string msg)
        {
            if (string.IsNullOrEmpty(_diagLogPath)) return;
            try
            {
                File.AppendAllText(_diagLogPath, DateTime.UtcNow.ToString("o") + " [Handling] " + msg + Environment.NewLine);
            }
            catch
            {
            }
        }

        public TunedVehicleState GetOrCreate(int vehHandle)
        {
            TunedVehicleState st;
            if (_vehicles.TryGetValue(vehHandle, out st))
            {
                if (st.OriginalBytes == null)
                {
                    TryReadOriginalHandling(vehHandle, st);
                }
                return st;
            }

            uint modelHash = 0;
            Natives.GET_CAR_MODEL(vehHandle, out modelHash);

            st = new TunedVehicleState();
            st.Handle = vehHandle;
            st.ModelHash = modelHash;
            st.NeonEnabled = true;

            TryReadOriginalHandling(vehHandle, st);

            _vehicles[vehHandle] = st;
            return st;
        }

        public bool TryGet(int vehHandle, out TunedVehicleState st)
        {
            return _vehicles.TryGetValue(vehHandle, out st);
        }

        public IEnumerable<TunedVehicleState> AllStates
        {
            get { return _vehicles.Values; }
        }

        [HandleProcessCorruptedStateExceptions]
        public bool ApplyTuning(int vehHandle, int handlingTier, int turboTier, int suspPreset, out string error)
        {
            error = null;
            try
            {
                TunedVehicleState st = GetOrCreate(vehHandle);

                IntPtr vehPtr = GetVehiclePointer(vehHandle);
                if (vehPtr == IntPtr.Zero)
                {
                    error = "VEICULO INDISPONIVEL";
                    return false;
                }

                if (st.OriginalBytes == null || st.OriginalPtr == IntPtr.Zero)
                {
                    if (!TryReadOriginalHandling(vehHandle, st))
                    {
                        error = "HANDLING NAO ENCONTRADO";
                        return false;
                    }
                }

                // Detect external mod tampering
                IntPtr currentPtr = Marshal.ReadIntPtr(vehPtr, _handlingOffset);
                if (st.ClonedPtr != IntPtr.Zero && currentPtr != st.ClonedPtr && currentPtr != st.OriginalPtr)
                {
                    st.ConflictDetected = true;
                    error = "HANDLING ALTERADO POR OUTRO MOD";
                    return false;
                }

                if (handlingTier == 0 && turboTier == 0 && suspPreset == 0)
                {
                    // Restore original handling pointer AND original wheel geometry
                    Marshal.WriteIntPtr(vehPtr, _handlingOffset, st.OriginalPtr);
                    ApplyLiveWheelHeight(vehPtr, st, 0.0f);
                    st.HandlingTier = 0;
                    st.TurboTier = 0;
                    st.SuspensionPreset = 0;
                    st.LastWrittenBytes = null;
                    return true;
                }

                // Allocate 16-byte aligned copy once per vehicle
                if (st.ClonedPtr == IntPtr.Zero)
                {
                    st.RawAlloc = Marshal.AllocHGlobal(HANDLING_SIZE + 15);
                    long aligned = (st.RawAlloc.ToInt64() + 15L) & ~15L;
                    st.ClonedPtr = new IntPtr(aligned);
                }

                byte[] data = BuildModifiedBytes(st.OriginalBytes, handlingTier, turboTier, suspPreset);
                Marshal.Copy(data, 0, st.ClonedPtr, HANDLING_SIZE);
                Marshal.WriteIntPtr(vehPtr, _handlingOffset, st.ClonedPtr);

                // Apply REAL visual & physical ride height directly to each CWheel struct!
                SuspensionPreset spLive = _cfg.SuspensionPresets[Clamp(suspPreset, 0, _cfg.SuspensionPresets.Length - 1)];
                ApplyLiveWheelHeight(vehPtr, st, spLive.RaiseDelta);

            st.LastWrittenBytes = data;
            st.HandlingTier = handlingTier;
            st.TurboTier = turboTier;
            st.SuspensionPreset = suspPreset;
            st.ConflictDetected = false;
            return true;
            }
            catch (Exception ex)
            {
                LogDiag("APPLY_ERR veh=" + vehHandle + " " + ex.GetType().Name + ": " + ex.Message);
                error = "ERRO AO APLICAR HANDLING";
                return false;
            }
        }

        private byte[] BuildModifiedBytes(byte[] orig, int handlingTier, int turboTier, int suspPreset)
        {
            byte[] buf = (byte[])orig.Clone();

            // 1. Handling (Grip, Brakes, Suspension damping base)
            HandlingMultipliers hm = _cfg.HandlingTiers[Clamp(handlingTier, 0, 3)];
            // Small automatic traction support from turbo tiers so high power actually hooks up
            float turboGripBonus = (turboTier == 1 ? 1.04f : (turboTier == 2 ? 1.08f : (turboTier == 3 ? 1.12f : 1.0f)));
            float totalGripMult = hm.Grip * turboGripBonus;

            float gripMax = ReadFloat(orig, OFF_TRACTION_MAX);
            float gripMaxInv = ReadFloat(orig, OFF_TRACTION_MAX_INV);
            float gripMin = ReadFloat(orig, OFF_TRACTION_MIN);
            float gripMinInv = ReadFloat(orig, OFF_TRACTION_MIN_INV);

            if (IsFinitePositive(gripMax))
            {
                float newMax = gripMax * totalGripMult;
                WriteFloat(buf, OFF_TRACTION_MAX, newMax);
                if (IsFinitePositive(gripMaxInv))
                {
                    float prod = gripMax * gripMaxInv;
                    if (prod > 0.7f && prod < 1.3f)
                        WriteFloat(buf, OFF_TRACTION_MAX_INV, 1.0f / newMax);
                    else
                        WriteFloat(buf, OFF_TRACTION_MAX_INV, gripMaxInv * totalGripMult);
                }
            }
            if (IsFinitePositive(gripMin))
            {
                float newMin = gripMin * totalGripMult;
                WriteFloat(buf, OFF_TRACTION_MIN, newMin);
                if (IsFinitePositive(gripMinInv))
                {
                    float prod = gripMin * gripMinInv;
                    if (prod > 0.7f && prod < 1.3f)
                        WriteFloat(buf, OFF_TRACTION_MIN_INV, 1.0f / newMin);
                    else
                        WriteFloat(buf, OFF_TRACTION_MIN_INV, gripMinInv * totalGripMult);
                }
            }

            ScaleFloat(buf, orig, OFF_BRAKE_FORCE, hm.Brake);
            ScaleFloat(buf, orig, OFF_BRAKE_FORCE_F, hm.Brake);
            ScaleFloat(buf, orig, OFF_BRAKE_FORCE_R, hm.Brake);

            // 2. Turbo / Engine (DriveForce, DriveInertia, Top Speed & gear speeds)
            TurboMultipliers tm = _cfg.TurboTiers[Clamp(turboTier, 0, 3)];
            ScaleFloat(buf, orig, OFF_DRIVE_FORCE, tm.DriveForce);
            ScaleFloat(buf, orig, OFF_DRIVE_INERTIA, tm.DriveInertia);
            ScaleFloat(buf, orig, OFF_V_TIMES12, tm.TopSpeed);
            ScaleFloat(buf, orig, OFF_V, tm.TopSpeed);
            for (int off = OFF_V_GEAR_R; off <= OFF_V_GEAR_7; off += 4)
            {
                ScaleFloat(buf, orig, off, tm.TopSpeed);
            }

            // 3. Suspension / Stance (combined with handling spring/damping multipliers)
            SuspensionPreset sp = _cfg.SuspensionPresets[Clamp(suspPreset, 0, _cfg.SuspensionPresets.Length - 1)];
            ScaleFloat(buf, orig, OFF_SUSP_FORCE, hm.Spring * sp.SpringMult);
            ScaleFloat(buf, orig, OFF_SUSP_COMP, hm.Compression * sp.CompMult);
            ScaleFloat(buf, orig, OFF_SUSP_REBOUND, hm.Rebound * sp.ReboundMult);

            // Anti-rollover: lower CenterOfMass.z slightly with Handling tiers & lowered suspension!
            float origComZ = ReadFloat(orig, OFF_COM_Z);
            if (!float.IsNaN(origComZ) && !float.IsInfinity(origComZ))
            {
                float comDrop = 0f;
                if (handlingTier == 1) comDrop -= 0.05f;
                else if (handlingTier == 2) comDrop -= 0.09f;
                else if (handlingTier == 3) comDrop -= 0.14f;

                if (suspPreset == 1) comDrop -= 0.05f;
                else if (suspPreset == 2) comDrop -= 0.10f;
                else if (suspPreset == 3) comDrop -= 0.06f;
                else if (suspPreset == 4) comDrop += 0.02f;

                float newComZ = origComZ + comDrop;
                if (newComZ < -0.55f) newComZ = -0.55f;
                if (newComZ > 0.45f) newComZ = 0.45f;
                WriteFloat(buf, OFF_COM_Z, newComZ);
            }

            float origRaise = ReadFloat(orig, OFF_SUSP_RAISE);
            float origUpper = ReadFloat(orig, OFF_SUSP_UPPER);
            float origLower = ReadFloat(orig, OFF_SUSP_LOWER);
            if (!float.IsNaN(origRaise) && !float.IsInfinity(origRaise))
            {
                float newRaise = origRaise + sp.RaiseDelta;
                if (newRaise < -0.35f) newRaise = -0.35f;
                if (newRaise > 0.35f) newRaise = 0.35f;
                WriteFloat(buf, OFF_SUSP_RAISE, newRaise);
            }
            if (!float.IsNaN(origUpper) && !float.IsInfinity(origUpper) && !float.IsNaN(origLower) && !float.IsInfinity(origLower))
            {
                // Shift BOTH travel limits strongly (~70% of RaiseDelta):
                // Lowering (negative RaiseDelta) pulls LowerLimit up toward hub so chassis physically drops!
                float limitShift = -sp.RaiseDelta * 0.72f;
                float newUpper = origUpper + limitShift;
                float newLower = origLower + limitShift;
                if (newUpper > newLower + 0.08f)
                {
                    WriteFloat(buf, OFF_SUSP_UPPER, newUpper);
                    WriteFloat(buf, OFF_SUSP_LOWER, newLower);
                }
            }

            return buf;
        }

        public VehicleStats ComputeStats(TunedVehicleState st, int handlingTier, int turboTier, int suspPreset)
        {
            VehicleStats s = new VehicleStats();
            if (st == null || st.OriginalBytes == null)
            {
                s.Speed = 0.5f;
                s.Acceleration = 0.5f;
                s.Braking = 0.5f;
                s.Traction = 0.5f;
                s.Suspension = 0.5f;
                return s;
            }

            byte[] b = BuildModifiedBytes(st.OriginalBytes, handlingTier, turboTier, suspPreset);

            float v = ReadFloat(b, OFF_V);
            float driveForce = ReadFloat(b, OFF_DRIVE_FORCE);
            float mass = ReadFloat(b, OFF_MASS);
            float brake = ReadFloat(b, OFF_BRAKE_FORCE);
            float gripMax = ReadFloat(b, OFF_TRACTION_MAX);
            float suspForce = ReadFloat(b, OFF_SUSP_FORCE);
            float suspComp = ReadFloat(b, OFF_SUSP_COMP);

            // Calibrated against real GTA IV 1.2.0.59 REBLA baseline:
            // V=37.22 m/s, df=0.150, brake=0.240, gripMax=1.150, suspF=1.400
            float speedNorm = v > 70f ? (v - 60f) / 140f : (v - 14f) / 40f;
            float powerNorm = IsFinitePositive(driveForce) ? (driveForce - 0.04f) / 0.30f : 0.45f;
            float brakeNorm = IsFinitePositive(brake) ? (brake - 0.04f) / 0.50f : 0.45f;
            float gripNorm = IsFinitePositive(gripMax) ? (gripMax - 0.65f) / 1.35f : 0.45f;
            float suspNorm = IsFinitePositive(suspForce) ? (suspForce - 0.50f) / 2.20f : 0.45f;

            s.Speed = Clamp01(speedNorm);
            s.Acceleration = Clamp01(powerNorm);
            s.Braking = Clamp01(brakeNorm);
            s.Traction = Clamp01(gripNorm);
            s.Suspension = Clamp01(suspNorm);
            return s;
        }

        public void PruneInvalid()
        {
            List<int> dead = new List<int>();
            foreach (KeyValuePair<int, TunedVehicleState> kv in _vehicles)
            {
                if (!Natives.DOES_VEHICLE_EXIST(kv.Key))
                    dead.Add(kv.Key);
            }
            for (int i = 0; i < dead.Count; i++)
            {
                Release(dead[i], false);
            }
        }

        public void ReleaseAll()
        {
            List<int> keys = new List<int>(_vehicles.Keys);
            for (int i = 0; i < keys.Count; i++)
            {
                Release(keys[i], true);
            }
        }

        private void Release(int vehHandle, bool restorePointer)
        {
            TunedVehicleState st;
            if (!_vehicles.TryGetValue(vehHandle, out st))
                return;

            if (restorePointer && st.OriginalPtr != IntPtr.Zero && Natives.DOES_VEHICLE_EXIST(vehHandle))
            {
                IntPtr vehPtr = GetVehiclePointer(vehHandle);
                if (vehPtr != IntPtr.Zero && _offsetVerified && IsReadableMemory(new IntPtr(vehPtr.ToInt64() + _handlingOffset), 4))
                {
                    IntPtr cur = Marshal.ReadIntPtr(vehPtr, _handlingOffset);
                    if (cur == st.ClonedPtr)
                    {
                        Marshal.WriteIntPtr(vehPtr, _handlingOffset, st.OriginalPtr);
                    }
                    if (st.OrigWheelPosZ != null)
                    {
                        ApplyLiveWheelHeight(vehPtr, st, 0.0f);
                    }
                }
            }

            if (st.RawAlloc != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(st.RawAlloc);
                st.RawAlloc = IntPtr.Zero;
                st.ClonedPtr = IntPtr.Zero;
            }

            _vehicles.Remove(vehHandle);
        }

        public static IntPtr GetVehiclePointer(int vehHandle)
        {
            try
            {
                IVPool pool = IVPools.GetVehiclePool();
                if (pool == null)
                    return IntPtr.Zero;

                // IVPool.GetAt expects the full script handle (not shifted >> 8)
                UIntPtr ptr = pool.GetAt((uint)vehHandle);
                if (ptr == UIntPtr.Zero)
                {
                    ptr = pool.GetAt((uint)(vehHandle >> 8));
                }
                if (ptr == UIntPtr.Zero)
                    return IntPtr.Zero;

                return new IntPtr(unchecked((long)ptr.ToUInt32()));
            }
            catch
            {
                return IntPtr.Zero;
            }
        }

        private static float ReadFloat(byte[] buf, int off)
        {
            return BitConverter.ToSingle(buf, off);
        }

        private static void WriteFloat(byte[] buf, int off, float value)
        {
            byte[] b = BitConverter.GetBytes(value);
            Buffer.BlockCopy(b, 0, buf, off, 4);
        }

        private static void ScaleFloat(byte[] dst, byte[] src, int off, float mult)
        {
            float v = ReadFloat(src, off);
            if (!float.IsNaN(v) && !float.IsInfinity(v))
                WriteFloat(dst, off, v * mult);
        }

        private static bool IsFinitePositive(float v)
        {
            return !float.IsNaN(v) && !float.IsInfinity(v) && v > 0.0001f;
        }

        private static int Clamp(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static float Clamp01(float v)
        {
            if (float.IsNaN(v) || float.IsInfinity(v)) return 0.5f;
            return v < 0.05f ? 0.05f : (v > 1.0f ? 1.0f : v);
        }
    }
}
