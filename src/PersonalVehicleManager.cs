using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using IVSDKDotNet;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public enum PersonalVehicleStatus
    {
        Stored = 0,
        ActiveOnStreet = 1,
        Destroyed = 2
    }

    public enum SpawnRequestMode
    {
        None = 0,
        DirectStreet = 1,
        InsideGarage = 2,
        SafehouseAuto = 3
    }

    public class SavedVehicle
    {
        public int Slot;
        public bool Occupied;
        public string DisplayName = "";
        public uint ModelHash;

        // Aesthetics
        public int Color1;
        public int Color2;
        public int Color3;
        public int Color4;
        public int Livery = -1;
        public bool[] Extras = new bool[10]; // index 1..9
        public int NeonColorIndex;
        public bool NeonEnabled = true;

        // Performance & Protection
        public int HandlingTier;
        public int TurboTier;
        public int SuspensionPreset;
        public bool HasNitro;
        public bool BulletproofTires;
        public bool BulletproofBody;

        // Persistence & Tracking
        public PersonalVehicleStatus Status = PersonalVehicleStatus.Stored;
        public bool IsPrimary;
        public bool HasHomeSpot;
        public float HomeX;
        public float HomeY;
        public float HomeZ;
        public float HomeHeading;

        public string StatusLabel()
        {
            if (!Occupied) return "VAZIO";
            if (Status == PersonalVehicleStatus.Destroyed) return "SEGURO";
            if (Status == PersonalVehicleStatus.ActiveOnStreet) return "NA RUA";
            return "NA GARAGEM";
        }
    }

    public class PersonalVehicleManager
    {
        public const int MAX_SLOTS = 5;

        private readonly Config _cfg;
        private readonly string _storageDir;
        private readonly string _logPath;
        private string _episodeTag = "IV";
        private string _storageFile;

        public SavedVehicle[] Slots = new SavedVehicle[MAX_SLOTS];

        // Live world tracking
        private int _activeSlot = -1;
        private int _activeHandle;
        private int _activeBlip;
        private int _pendingReplaceHandle;

        // Non-blocking spawn state machine
        private SpawnRequestMode _spawnMode = SpawnRequestMode.None;
        private int _spawnSlot = -1;
        private uint _spawnModelHash;
        private float _spawnX, _spawnY, _spawnZ, _spawnHeading;
        private int _spawnDeadlineTick;
        private bool _spawnInGarageCallback;

        // Safehouse auto-spawn once per save load
        private bool _safehouseAutoDone;
        private int _lastTrackTick;

        // Callback when a vehicle is spawned inside the LCC garage
        public Action<int, int> OnSpawnedInGarage;
        public Action<string, int, int, int> OnToast;

        public int ActiveSlot { get { return _activeSlot; } }
        public int ActiveHandle { get { return _activeHandle; } }

        public PersonalVehicleManager(Config cfg, string storageDir, string logPath)
        {
            _cfg = cfg;
            _storageDir = storageDir;
            _logPath = logPath;

            for (int i = 0; i < MAX_SLOTS; i++)
            {
                SavedVehicle sv = new SavedVehicle();
                sv.Slot = i;
                Slots[i] = sv;
            }
        }

        public void ResetForLoad()
        {
            RemoveBlip();
            _activeHandle = 0;
            _activeSlot = -1;
            _spawnMode = SpawnRequestMode.None;
            _spawnSlot = -1;
            _spawnModelHash = 0;
            _safehouseAutoDone = false;
            Load();
        }

        public void Cleanup()
        {
            RemoveBlip();
            CancelPendingSpawn();
        }

        public int CountOccupied()
        {
            int c = 0;
            for (int i = 0; i < MAX_SLOTS; i++)
            {
                if (Slots[i] != null && Slots[i].Occupied) c++;
            }
            return c;
        }

        public int FindSlotByHandle(int vehHandle)
        {
            if (vehHandle == 0) return -1;
            if (_activeHandle == vehHandle && _activeSlot >= 0 && _activeSlot < MAX_SLOTS)
                return _activeSlot;
            return -1;
        }

        public int GetPrimarySlotIndex()
        {
            for (int i = 0; i < MAX_SLOTS; i++)
            {
                if (Slots[i].Occupied && Slots[i].IsPrimary)
                    return i;
            }
            for (int i = 0; i < MAX_SLOTS; i++)
            {
                if (Slots[i].Occupied)
                    return i;
            }
            return -1;
        }

        public void SetPrimarySlot(int slot)
        {
            if (slot < 0 || slot >= MAX_SLOTS || !Slots[slot].Occupied)
                return;

            for (int i = 0; i < MAX_SLOTS; i++)
            {
                Slots[i].IsPrimary = (i == slot);
            }
            Save();
        }

        public void Load()
        {
            try
            {
                _episodeTag = GetEpisodeTag();
                if (!Directory.Exists(_storageDir))
                    Directory.CreateDirectory(_storageDir);

                _storageFile = Path.Combine(_storageDir, "garage_" + _episodeTag + ".ini");

                for (int i = 0; i < MAX_SLOTS; i++)
                {
                    SavedVehicle sv = new SavedVehicle();
                    sv.Slot = i;
                    Slots[i] = sv;
                }

                if (!File.Exists(_storageFile))
                    return;

                string[] lines = File.ReadAllLines(_storageFile);
                int curSlot = -1;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].Trim();
                    if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
                        continue;

                    if (line.StartsWith("[Slot") && line.EndsWith("]"))
                    {
                        string num = line.Substring(5, line.Length - 6).Trim();
                        int s;
                        if (int.TryParse(num, NumberStyles.Integer, CultureInfo.InvariantCulture, out s) && s >= 0 && s < MAX_SLOTS)
                            curSlot = s;
                        else
                            curSlot = -1;
                        continue;
                    }

                    if (curSlot < 0) continue;

                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;

                    string k = line.Substring(0, eq).Trim().ToLowerInvariant();
                    string v = line.Substring(eq + 1).Trim();
                    SavedVehicle sv = Slots[curSlot];

                    if (k == "occupied") sv.Occupied = ParseBool(v, false);
                    else if (k == "name") sv.DisplayName = v;
                    else if (k == "modelhash") sv.ModelHash = ParseUInt(v, 0);
                    else if (k == "c1") sv.Color1 = ParseInt(v, 0);
                    else if (k == "c2") sv.Color2 = ParseInt(v, 0);
                    else if (k == "c3") sv.Color3 = ParseInt(v, 0);
                    else if (k == "c4") sv.Color4 = ParseInt(v, 0);
                    else if (k == "livery") sv.Livery = ParseInt(v, -1);
                    else if (k == "neoncolor") sv.NeonColorIndex = ParseInt(v, 0);
                    else if (k == "neonenabled") sv.NeonEnabled = ParseBool(v, true);
                    else if (k == "handling") sv.HandlingTier = ClampInt(ParseInt(v, 0), 0, 3);
                    else if (k == "turbo") sv.TurboTier = ClampInt(ParseInt(v, 0), 0, 3);
                    else if (k == "suspension") sv.SuspensionPreset = ClampInt(ParseInt(v, 0), 0, 4);
                    else if (k == "nitro") sv.HasNitro = ParseBool(v, false);
                    else if (k == "bptires") sv.BulletproofTires = ParseBool(v, false);
                    else if (k == "bpbody") sv.BulletproofBody = ParseBool(v, false);
                    else if (k == "primary") sv.IsPrimary = ParseBool(v, false);
                    else if (k == "hashome") sv.HasHomeSpot = ParseBool(v, false);
                    else if (k == "homex") sv.HomeX = ParseFloat(v, 0f);
                    else if (k == "homey") sv.HomeY = ParseFloat(v, 0f);
                    else if (k == "homez") sv.HomeZ = ParseFloat(v, 0f);
                    else if (k == "homeh") sv.HomeHeading = ParseFloat(v, 0f);
                    else if (k == "status")
                    {
                        int stVal = ParseInt(v, 0);
                        sv.Status = (stVal == (int)PersonalVehicleStatus.Destroyed)
                            ? PersonalVehicleStatus.Destroyed
                            : PersonalVehicleStatus.Stored; // Anti-loss: any car left on street returns to garage on reload!
                    }
                    else if (k.StartsWith("extra"))
                    {
                        int exIdx;
                        if (int.TryParse(k.Substring(5), NumberStyles.Integer, CultureInfo.InvariantCulture, out exIdx) && exIdx >= 1 && exIdx <= 9)
                        {
                            sv.Extras[exIdx] = ParseBool(v, false);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log("LOAD_ERR " + ex.Message);
            }
        }

        public void Save()
        {
            try
            {
                if (!Directory.Exists(_storageDir))
                    Directory.CreateDirectory(_storageDir);

                if (string.IsNullOrEmpty(_storageFile))
                    _storageFile = Path.Combine(_storageDir, "garage_" + GetEpisodeTag() + ".ini");

                List<string> lines = new List<string>();
                lines.Add("; Liberty City Customs+ v2.0 - Veiculos Pessoais (" + _episodeTag + ")");
                lines.Add("; Nao apague se quiser manter seus carros e tunagens permanentes.");
                lines.Add("");

                for (int i = 0; i < MAX_SLOTS; i++)
                {
                    SavedVehicle sv = Slots[i];
                    lines.Add("[Slot" + i + "]");
                    lines.Add("Occupied=" + (sv.Occupied ? "true" : "false"));
                    if (sv.Occupied)
                    {
                        lines.Add("Name=" + (sv.DisplayName ?? "VEHICLE"));
                        lines.Add("ModelHash=" + sv.ModelHash.ToString(CultureInfo.InvariantCulture));
                        lines.Add("C1=" + sv.Color1.ToString(CultureInfo.InvariantCulture));
                        lines.Add("C2=" + sv.Color2.ToString(CultureInfo.InvariantCulture));
                        lines.Add("C3=" + sv.Color3.ToString(CultureInfo.InvariantCulture));
                        lines.Add("C4=" + sv.Color4.ToString(CultureInfo.InvariantCulture));
                        lines.Add("Livery=" + sv.Livery.ToString(CultureInfo.InvariantCulture));
                        for (int ex = 1; ex <= 9; ex++)
                        {
                            lines.Add("Extra" + ex + "=" + (sv.Extras[ex] ? "true" : "false"));
                        }
                        lines.Add("NeonColor=" + sv.NeonColorIndex.ToString(CultureInfo.InvariantCulture));
                        lines.Add("NeonEnabled=" + (sv.NeonEnabled ? "true" : "false"));
                        lines.Add("Handling=" + sv.HandlingTier.ToString(CultureInfo.InvariantCulture));
                        lines.Add("Turbo=" + sv.TurboTier.ToString(CultureInfo.InvariantCulture));
                        lines.Add("Suspension=" + sv.SuspensionPreset.ToString(CultureInfo.InvariantCulture));
                        lines.Add("Nitro=" + (sv.HasNitro ? "true" : "false"));
                        lines.Add("BPTires=" + (sv.BulletproofTires ? "true" : "false"));
                        lines.Add("BPBody=" + (sv.BulletproofBody ? "true" : "false"));
                        lines.Add("Status=" + ((int)sv.Status).ToString(CultureInfo.InvariantCulture));
                        lines.Add("Primary=" + (sv.IsPrimary ? "true" : "false"));
                        lines.Add("HasHome=" + (sv.HasHomeSpot ? "true" : "false"));
                        lines.Add("HomeX=" + sv.HomeX.ToString("0.000", CultureInfo.InvariantCulture));
                        lines.Add("HomeY=" + sv.HomeY.ToString("0.000", CultureInfo.InvariantCulture));
                        lines.Add("HomeZ=" + sv.HomeZ.ToString("0.000", CultureInfo.InvariantCulture));
                        lines.Add("HomeH=" + sv.HomeHeading.ToString("0.000", CultureInfo.InvariantCulture));
                    }
                    lines.Add("");
                }

                string tmp = _storageFile + ".tmp";
                File.WriteAllLines(tmp, lines.ToArray());
                if (File.Exists(_storageFile)) File.Delete(_storageFile);
                File.Move(tmp, _storageFile);
            }
            catch (Exception ex)
            {
                Log("SAVE_ERR " + ex.Message);
            }
        }

        [HandleProcessCorruptedStateExceptions]
        public bool CaptureFromLiveVehicle(int slot, int vehHandle, string displayName, TunedVehicleState ts, bool markAsPrimary, bool updateHomeSpot)
        {
            if (slot < 0 || slot >= MAX_SLOTS || vehHandle == 0 || !Natives.DOES_VEHICLE_EXIST(vehHandle))
                return false;

            try
            {
                SavedVehicle sv = Slots[slot];
                bool keptHome = sv.HasHomeSpot;
                float hx = sv.HomeX, hy = sv.HomeY, hz = sv.HomeZ, hh = sv.HomeHeading;

                uint modelHash = 0;
                Natives.GET_CAR_MODEL(vehHandle, out modelHash);

                int c1 = 0, c2 = 0, c3 = 0, c4 = 0;
                Natives.GET_CAR_COLOURS(vehHandle, out c1, out c2);
                Natives.GET_EXTRA_CAR_COLOURS(vehHandle, out c3, out c4);

                int liv = -1;
                try { Natives.GET_CAR_LIVERY(vehHandle, out liv); } catch { liv = -1; }

                sv.Occupied = true;
                sv.DisplayName = string.IsNullOrEmpty(displayName) ? ResolveVehicleDisplayName(modelHash) : displayName;
                sv.ModelHash = modelHash;
                sv.Color1 = c1;
                sv.Color2 = c2;
                sv.Color3 = c3;
                sv.Color4 = c4;
                sv.Livery = liv;

                for (int ex = 1; ex <= 9; ex++)
                {
                    sv.Extras[ex] = Natives.IS_VEHICLE_EXTRA_TURNED_ON(vehHandle, (uint)ex);
                }

                if (ts != null)
                {
                    sv.HandlingTier = ts.HandlingTier;
                    sv.TurboTier = ts.TurboTier;
                    sv.SuspensionPreset = ts.SuspensionPreset;
                    sv.HasNitro = ts.HasNitro;
                    sv.BulletproofTires = ts.BulletproofTires;
                    sv.BulletproofBody = ts.BulletproofBody;
                    sv.NeonColorIndex = ts.NeonColorIndex;
                    sv.NeonEnabled = ts.NeonEnabled;
                }

                sv.Status = PersonalVehicleStatus.ActiveOnStreet;

                if (updateHomeSpot)
                {
                    float px, py, pz, ph;
                    Natives.GET_CAR_COORDINATES(vehHandle, out px, out py, out pz);
                    Natives.GET_CAR_HEADING(vehHandle, out ph);
                    sv.HasHomeSpot = true;
                    sv.HomeX = px;
                    sv.HomeY = py;
                    sv.HomeZ = pz;
                    sv.HomeHeading = ph;
                }
                else if (keptHome)
                {
                    sv.HasHomeSpot = true;
                    sv.HomeX = hx;
                    sv.HomeY = hy;
                    sv.HomeZ = hz;
                    sv.HomeHeading = hh;
                }

                if (markAsPrimary || GetPrimarySlotIndex() < 0)
                {
                    for (int i = 0; i < MAX_SLOTS; i++)
                        Slots[i].IsPrimary = (i == slot);
                }

                // Track this live vehicle as active personal vehicle
                if (_activeHandle != vehHandle)
                {
                    if (_activeSlot >= 0 && _activeSlot < MAX_SLOTS && _activeSlot != slot && Slots[_activeSlot].Occupied)
                    {
                        if (Slots[_activeSlot].Status == PersonalVehicleStatus.ActiveOnStreet)
                            Slots[_activeSlot].Status = PersonalVehicleStatus.Stored;
                    }
                    _activeHandle = vehHandle;
                    _activeSlot = slot;
                }

                AttachPersonalBlip(vehHandle, sv.DisplayName);
                Save();
                return true;
            }
            catch (Exception ex)
            {
                Log("CAPTURE_ERR " + ex.Message);
                return false;
            }
        }

        public void SyncLiveTuningIfTracked(int vehHandle, string displayName, TunedVehicleState ts)
        {
            if (!_cfg.PersonalVehiclesEnabled || vehHandle == 0)
                return;

            int slot = FindSlotByHandle(vehHandle);
            if (slot < 0 || !Slots[slot].Occupied)
                return;

            CaptureFromLiveVehicle(slot, vehHandle, displayName, ts, false, false);
        }

        public bool SaveHomeSpotFromVehicle(int slot, int vehHandle)
        {
            if (slot < 0 || slot >= MAX_SLOTS || !Slots[slot].Occupied)
                return false;
            if (vehHandle == 0 || !Natives.DOES_VEHICLE_EXIST(vehHandle))
                return false;

            float x, y, z, h;
            Natives.GET_CAR_COORDINATES(vehHandle, out x, out y, out z);
            Natives.GET_CAR_HEADING(vehHandle, out h);

            SavedVehicle sv = Slots[slot];
            sv.HasHomeSpot = true;
            sv.HomeX = x;
            sv.HomeY = y;
            sv.HomeZ = z;
            sv.HomeHeading = h;

            for (int i = 0; i < MAX_SLOTS; i++)
                Slots[i].IsPrimary = (i == slot);

            Save();
            return true;
        }

        public void RemoveSlot(int slot)
        {
            if (slot < 0 || slot >= MAX_SLOTS)
                return;

            if (_activeSlot == slot)
            {
                RemoveBlip();
                _activeHandle = 0;
                _activeSlot = -1;
            }

            SavedVehicle sv = new SavedVehicle();
            sv.Slot = slot;
            Slots[slot] = sv;

            // Ensure another occupied car becomes primary if one exists
            int next = GetPrimarySlotIndex();
            if (next >= 0)
                Slots[next].IsPrimary = true;

            Save();
        }

        public void StoreActiveVehicle(int slot)
        {
            if (slot < 0 || slot >= MAX_SLOTS || !Slots[slot].Occupied)
                return;

            if (_activeSlot == slot)
            {
                RemoveBlip();
                if (_activeHandle != 0 && Natives.DOES_VEHICLE_EXIST(_activeHandle))
                {
                    try
                    {
                        int h = _activeHandle;
                        Natives.DELETE_CAR(ref h);
                    }
                    catch
                    {
                    }
                }
                _activeHandle = 0;
                _activeSlot = -1;
            }

            Slots[slot].Status = PersonalVehicleStatus.Stored;
            Save();
        }

        public bool QueueDirectStreetSpawn(int slot, int playerPed)
        {
            if (slot < 0 || slot >= MAX_SLOTS || !Slots[slot].Occupied)
                return false;

            SavedVehicle sv = Slots[slot];
            float px, py, pz, ph;
            Natives.GET_CHAR_COORDINATES(playerPed, out px, out py, out pz);
            Natives.GET_CHAR_HEADING(playerPed, out ph);

            float sx = 0f, sy = 0f, sz = 0f, sh = ph;
            bool foundRoadNode = false;

            // 1. Prefer a valid nearby road node at a similar elevation (prevents rooftop/alley spawns!)
            for (int n = 1; n <= 10; n++)
            {
                float nx = 0f, ny = 0f, nz = 0f, nh = 0f;
                try
                {
                    Natives.GET_NTH_CLOSEST_CAR_NODE_WITH_HEADING(px, py, pz, (uint)n, out nx, out ny, out nz, out nh);
                }
                catch
                {
                    continue;
                }

                if (Math.Abs(nx) < 0.01f && Math.Abs(ny) < 0.01f && Math.Abs(nz) < 0.01f)
                    continue;

                float dz = Math.Abs(nz - pz);
                if (dz > 8.0f)
                    continue;

                float dx = nx - px;
                float dy = ny - py;
                float distSq = dx * dx + dy * dy;
                if (distSq < 4.5f * 4.5f || distSq > 100.0f * 100.0f)
                    continue;

                sx = nx;
                sy = ny;
                sz = nz + 0.5f;
                sh = nh;
                foundRoadNode = true;
                Log("ROAD_NODE n=" + n + " dist=" + Math.Sqrt(distSq).ToString("0.0") + " dz=" + (nz - pz).ToString("0.0"));
                break;
            }

            // 2. Relaxed fallback: closest road node within reasonable elevation
            if (!foundRoadNode)
            {
                try
                {
                    float nx = 0f, ny = 0f, nz = 0f, nh = 0f;
                    Natives.GET_CLOSEST_CAR_NODE_WITH_HEADING(px, py, pz, out nx, out ny, out nz, out nh);
                    if ((Math.Abs(nx) > 0.01f || Math.Abs(ny) > 0.01f) && Math.Abs(nz - pz) <= 15.0f)
                    {
                        sx = nx;
                        sy = ny;
                        sz = nz + 0.5f;
                        sh = nh;
                        foundRoadNode = true;
                        Log("ROAD_NODE_FALLBACK dz=" + (nz - pz).ToString("0.0"));
                    }
                }
                catch
                {
                }
            }

            // 3. Last-resort fallback: close to player at player's own elevation (never jump up onto a roof!)
            if (!foundRoadNode)
            {
                double rad = ph * Math.PI / 180.0;
                float fwdX = -(float)Math.Sin(rad);
                float fwdY = (float)Math.Cos(rad);
                sx = px + fwdX * 5.0f;
                sy = py + fwdY * 5.0f;
                sz = pz + 0.35f;
                sh = ph + 90.0f;
                try
                {
                    float groundZ = pz;
                    Natives.GET_GROUND_Z_FOR_3D_COORD(sx, sy, pz + 1.5f, out groundZ);
                    if (groundZ >= pz - 3.0f && groundZ <= pz + 1.2f)
                        sz = groundZ + 0.4f;
                }
                catch
                {
                }
                Log("STREET_FALLBACK_OFFSET");
            }

            try
            {
                Natives.REQUEST_COLLISION_AT_POSN(sx, sy, sz);
            }
            catch
            {
            }

            return StartSpawn(slot, sv.ModelHash, sx, sy, sz, sh, SpawnRequestMode.DirectStreet, 0);
        }

        public bool QueueGarageSpawn(int slot, float x, float y, float z, float heading, int replaceVehHandle)
        {
            if (slot < 0 || slot >= MAX_SLOTS || !Slots[slot].Occupied)
                return false;

            return StartSpawn(slot, Slots[slot].ModelHash, x, y, z, heading, SpawnRequestMode.InsideGarage, replaceVehHandle);
        }

        private bool StartSpawn(int slot, uint modelHash, float x, float y, float z, float heading, SpawnRequestMode mode, int replaceHandle)
        {
            if (modelHash == 0)
                return false;

            CancelPendingSpawn();
            _spawnMode = mode;
            _spawnSlot = slot;
            _spawnModelHash = modelHash;
            _spawnX = x;
            _spawnY = y;
            _spawnZ = z;
            _spawnHeading = heading;
            _pendingReplaceHandle = replaceHandle;
            _spawnDeadlineTick = Environment.TickCount + 6000;
            _spawnInGarageCallback = (mode == SpawnRequestMode.InsideGarage);

            try
            {
                Natives.REQUEST_MODEL(unchecked((int)modelHash));
            }
            catch (Exception ex)
            {
                Log("REQ_MODEL_ERR " + ex.Message);
                CancelPendingSpawn();
                return false;
            }
            return true;
        }

        private void CancelPendingSpawn()
        {
            if (_spawnModelHash != 0)
            {
                try { Natives.MARK_MODEL_AS_NO_LONGER_NEEDED(unchecked((int)_spawnModelHash)); } catch { }
            }
            _spawnMode = SpawnRequestMode.None;
            _spawnSlot = -1;
            _spawnModelHash = 0;
            _pendingReplaceHandle = 0;
            _spawnInGarageCallback = false;
        }

        [HandleProcessCorruptedStateExceptions]
        public void Update(int playerPed, HandlingManager handling, NitroSystem nitro)
        {
            if (!_cfg.PersonalVehiclesEnabled)
                return;

            // 1. Handle pending async model load & spawn
            if (_spawnMode != SpawnRequestMode.None)
            {
                if (Environment.TickCount > _spawnDeadlineTick)
                {
                    Toast("FALHA AO CARREGAR MODELO DO VEICULO", 255, 85, 75);
                    CancelPendingSpawn();
                }
                else if (Natives.HAS_MODEL_LOADED(unchecked((int)_spawnModelHash)))
                {
                    CompletePendingSpawn(handling, nitro);
                }
            }

            int now = Environment.TickCount;
            if (now - _lastTrackTick < 500)
                return;
            _lastTrackTick = now;

            // 2. Safehouse auto-spawn of last active (primary) vehicle once per save load
            if (!_safehouseAutoDone && _cfg.AutoSpawnAtSafehouse && _spawnMode == SpawnRequestMode.None && _activeHandle == 0)
            {
                int primaryIdx = GetPrimarySlotIndex();
                if (primaryIdx >= 0)
                {
                    SavedVehicle sv = Slots[primaryIdx];
                    if (sv.Occupied && sv.Status == PersonalVehicleStatus.Stored && sv.HasHomeSpot)
                    {
                        float px, py, pz;
                        Natives.GET_CHAR_COORDINATES(playerPed, out px, out py, out pz);
                        float dx = px - sv.HomeX;
                        float dy = py - sv.HomeY;
                        float dz = pz - sv.HomeZ;
                        if (dx * dx + dy * dy + dz * dz <= 180f * 180f)
                        {
                            _safehouseAutoDone = true;
                            StartSpawn(primaryIdx, sv.ModelHash, sv.HomeX, sv.HomeY, sv.HomeZ + 0.35f, sv.HomeHeading, SpawnRequestMode.SafehouseAuto, 0);
                        }
                    }
                    else
                    {
                        _safehouseAutoDone = true;
                    }
                }
                else
                {
                    _safehouseAutoDone = true;
                }
            }

            // 3. Track active personal vehicle in the world
            if (_activeHandle != 0 && _activeSlot >= 0 && _activeSlot < MAX_SLOTS)
            {
                SavedVehicle sv = Slots[_activeSlot];
                if (!Natives.DOES_VEHICLE_EXIST(_activeHandle))
                {
                    // Game despawned it (mission/distance): return safely to garage!
                    RemoveBlip();
                    _activeHandle = 0;
                    _activeSlot = -1;
                    if (sv.Occupied && sv.Status == PersonalVehicleStatus.ActiveOnStreet)
                    {
                        sv.Status = PersonalVehicleStatus.Stored;
                        Save();
                    }
                }
                else if (Natives.IS_CAR_DEAD(_activeHandle) || Natives.IS_CAR_IN_WATER(_activeHandle))
                {
                    RemoveBlip();
                    _activeHandle = 0;
                    _activeSlot = -1;
                    if (sv.Occupied)
                    {
                        sv.Status = PersonalVehicleStatus.Destroyed;
                        Save();
                        Toast(sv.DisplayName + " DESTRUIDO! ACIONE O SEGURO (" + _cfg.MechanicPhoneNumber + " / " + _cfg.MechanicKey + ")", 255, 95, 80);
                    }
                }
            }
        }

        private void CompletePendingSpawn(HandlingManager handling, NitroSystem nitro)
        {
            int slot = _spawnSlot;
            uint hash = _spawnModelHash;
            float x = _spawnX, y = _spawnY, z = _spawnZ, heading = _spawnHeading;
            bool inGarage = _spawnInGarageCallback;
            int replaceHandle = _pendingReplaceHandle;
            SpawnRequestMode mode = _spawnMode;

            CancelPendingSpawn();

            if (slot < 0 || slot >= MAX_SLOTS || !Slots[slot].Occupied)
                return;

            // Remove previous active personal vehicle before spawning the replacement
            if (_activeHandle != 0 && Natives.DOES_VEHICLE_EXIST(_activeHandle))
            {
                try
                {
                    int oldH = _activeHandle;
                    if (_activeSlot >= 0 && _activeSlot < MAX_SLOTS && _activeSlot != slot && Slots[_activeSlot].Occupied)
                    {
                        if (Slots[_activeSlot].Status == PersonalVehicleStatus.ActiveOnStreet)
                            Slots[_activeSlot].Status = PersonalVehicleStatus.Stored;
                    }
                    RemoveBlip();
                    Natives.DELETE_CAR(ref oldH);
                }
                catch
                {
                }
                _activeHandle = 0;
                _activeSlot = -1;
            }

            if (inGarage && replaceHandle != 0 && Natives.DOES_VEHICLE_EXIST(replaceHandle))
            {
                try
                {
                    int rH = replaceHandle;
                    Natives.DELETE_CAR(ref rH);
                }
                catch
                {
                }
            }

            if (mode == SpawnRequestMode.DirectStreet)
            {
                try
                {
                    Natives.REQUEST_COLLISION_AT_POSN(x, y, z);
                    Natives.CLEAR_AREA_OF_CARS(x, y, z, 4.0f);
                }
                catch
                {
                }
            }

            int newVeh = 0;
            try
            {
                Natives.CREATE_CAR(unchecked((int)hash), x, y, z, out newVeh, true);
            }
            catch (Exception ex)
            {
                Log("CREATE_CAR_ERR " + ex.Message);
                return;
            }

            if (newVeh == 0 || !Natives.DOES_VEHICLE_EXIST(newVeh))
            {
                Toast("NAO FOI POSSIVEL ENTREGAR O VEICULO", 255, 85, 75);
                return;
            }

            SavedVehicle sv = Slots[slot];
            Natives.SET_CAR_HEADING(newVeh, heading);
            Natives.SET_CAR_ON_GROUND_PROPERLY(newVeh);

            // Reapply ALL saved visual, protection, and performance tuning!
            ApplySavedStateToVehicle(newVeh, sv, handling, nitro);

            sv.Status = PersonalVehicleStatus.ActiveOnStreet;
            for (int i = 0; i < MAX_SLOTS; i++)
                Slots[i].IsPrimary = (i == slot);

            _activeHandle = newVeh;
            _activeSlot = slot;
            AttachPersonalBlip(newVeh, sv.DisplayName);
            Save();

            if (mode == SpawnRequestMode.DirectStreet)
            {
                Toast(sv.DisplayName + " ENTREGUE NA RUA PROXIMA!", 95, 230, 125);
            }
            else if (mode == SpawnRequestMode.SafehouseAuto)
            {
                Toast(sv.DisplayName + " ESTACIONADO NA SAFEHOUSE", 100, 210, 255);
            }
            else if (mode == SpawnRequestMode.InsideGarage && OnSpawnedInGarage != null)
            {
                OnSpawnedInGarage(newVeh, slot);
            }
        }

        [HandleProcessCorruptedStateExceptions]
        public void ApplySavedStateToVehicle(int vehHandle, SavedVehicle sv, HandlingManager handling, NitroSystem nitro)
        {
            if (vehHandle == 0 || sv == null || !Natives.DOES_VEHICLE_EXIST(vehHandle))
                return;

            try
            {
                // Paint (4 channels) & Livery
                Natives.CHANGE_CAR_COLOUR(vehHandle, sv.Color1, sv.Color2);
                Natives.SET_EXTRA_CAR_COLOURS(vehHandle, sv.Color3, sv.Color4);
                if (sv.Livery >= 0)
                {
                    try { Natives.SET_CAR_LIVERY(vehHandle, sv.Livery); } catch { }
                }

                // Extras (1..9)
                for (int ex = 1; ex <= 9; ex++)
                {
                    Natives.TURN_OFF_VEHICLE_EXTRA(vehHandle, ex, !sv.Extras[ex]);
                }

                // Armor / Proofs
                Natives.SET_CAN_BURST_CAR_TYRES(vehHandle, !sv.BulletproofTires);
                if (sv.BulletproofBody)
                {
                    Natives.SET_CAR_PROOFS(vehHandle, true, true, true, false, true);
                }

                // Clean & Repaired
                Natives.FIX_CAR(vehHandle);
                Natives.SET_ENGINE_HEALTH(vehHandle, 1000.0f);
                Natives.SET_CAR_HEALTH(vehHandle, 1000);
                Natives.WASH_VEHICLE_TEXTURES(vehHandle, 255);
                Natives.SET_VEHICLE_DIRT_LEVEL(vehHandle, 0.0f);

                // Handling, Turbo, Suspension (tHandlingData + CWheel!)
                TunedVehicleState ts = handling.GetOrCreate(vehHandle);
                ts.HasNitro = sv.HasNitro;
                ts.BulletproofTires = sv.BulletproofTires;
                ts.BulletproofBody = sv.BulletproofBody;
                ts.NeonColorIndex = sv.NeonColorIndex;
                ts.NeonEnabled = sv.NeonEnabled;

                string err;
                handling.ApplyTuning(vehHandle, sv.HandlingTier, sv.TurboTier, sv.SuspensionPreset, out err);

                if (sv.HasNitro && nitro != null)
                {
                    nitro.Refill();
                }
            }
            catch (Exception ex)
            {
                Log("APPLY_SAVED_ERR " + ex.Message);
            }
        }

        private void AttachPersonalBlip(int vehHandle, string name)
        {
            RemoveBlip();
            try
            {
                int blip = 0;
                Natives.ADD_BLIP_FOR_CAR(vehHandle, out blip);
                if (blip != 0)
                {
                    Natives.CHANGE_BLIP_COLOUR(blip, 3); // Cyan/Light Blue personal vehicle blip
                    Natives.CHANGE_BLIP_DISPLAY(blip, 2);
                    Natives.CHANGE_BLIP_SCALE(blip, 0.85f);
                    Natives.SET_BLIP_AS_SHORT_RANGE(blip, false);
                    Natives.CHANGE_BLIP_NAME_FROM_ASCII(blip, string.IsNullOrEmpty(name) ? "Veiculo Pessoal" : name);
                    _activeBlip = blip;
                }
            }
            catch
            {
            }
        }

        private void RemoveBlip()
        {
            if (_activeBlip != 0)
            {
                try
                {
                    if (Natives.DOES_BLIP_EXIST(_activeBlip))
                        Natives.REMOVE_BLIP(_activeBlip);
                }
                catch
                {
                }
                _activeBlip = 0;
            }
        }

        public static string ResolveVehicleDisplayName(uint modelHash)
        {
            try
            {
                string disp = Natives.GET_DISPLAY_NAME_FROM_VEHICLE_MODEL(modelHash);
                string gxt = !string.IsNullOrEmpty(disp) ? Natives.GET_STRING_FROM_TEXT_FILE(disp) : "";
                if (!string.IsNullOrEmpty(gxt) && gxt != "NULL")
                    return gxt;
                if (!string.IsNullOrEmpty(disp))
                    return disp;
            }
            catch
            {
            }
            return "VEHICLE";
        }

        private static string GetEpisodeTag()
        {
            try
            {
                int ep = (int)IVGame.CurrentEpisode;
                if (ep == 1) return "TLAD";
                if (ep == 2) return "TBoGT";
            }
            catch
            {
            }
            return "IV";
        }

        private void Toast(string msg, int r, int g, int b)
        {
            if (OnToast != null) OnToast(msg, r, g, b);
        }

        private void Log(string msg)
        {
            if (string.IsNullOrEmpty(_logPath)) return;
            try
            {
                File.AppendAllText(_logPath, DateTime.UtcNow.ToString("o") + " [PV] " + msg + Environment.NewLine);
            }
            catch
            {
            }
        }

        private static int ParseInt(string s, int def)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        private static uint ParseUInt(string s, uint def)
        {
            uint v;
            return uint.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        private static float ParseFloat(string s, float def)
        {
            float v;
            return float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : def;
        }

        private static bool ParseBool(string s, bool def)
        {
            string l = s.ToLowerInvariant();
            if (l == "true" || l == "1" || l == "yes" || l == "on") return true;
            if (l == "false" || l == "0" || l == "no" || l == "off") return false;
            return def;
        }

        private static int ClampInt(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }
}
