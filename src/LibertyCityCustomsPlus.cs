using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Windows.Forms;
using IVSDKDotNet;
using IVSDKDotNet.Native;

namespace LibertyCityCustomsPlus
{
    public class Main : Script
    {
        private class GarageLocation
        {
            public string Name;
            public float EnterX, EnterY, EnterZ;
            public float InsideX, InsideY, InsideZ;
            public float InsideHeading;
            public int Blip;

            public GarageLocation(string name, float ex, float ey, float ez, float ix, float iy, float iz, float ih)
            {
                Name = name;
                EnterX = ex; EnterY = ey; EnterZ = ez;
                InsideX = ix; InsideY = iy; InsideZ = iz;
                InsideHeading = ih;
                Blip = 0;
            }
        }

        private enum MenuPage
        {
            Root,
            Performance,
            Turbo,
            Handling,
            Suspension,
            Respray,
            ColorPicker,
            Neons,
            Extras,
            Armor,
            GarageLight,
            PersonalVehicles,
            PersonalVehicleActions
        }

        private readonly Config _cfg = new Config();
        private readonly InputHelper _input = new InputHelper();
        private HandlingManager _handling;
        private NitroSystem _nitro;
        private GarageCamera _camera;
        private PersonalVehicleManager _pv;

        private bool _phoneRegistered;
        private string _targetPhoneDigits = "5225550199";
        private bool _phoneCallWasActive;
        private int _lastPhoneTriggerTick;
        private string _lastPhoneDebugKey = "";
        private bool _mechanicMenuOpen;
        private bool _mechanicInActions;
        private int _mechanicSelIndex;
        private int _selectedSlot;

        // Double-press confirmation guard (prevents accidental overwrite/remove)
        private string _pendingConfirmKey;
        private int _pendingConfirmUntilTick;
        private bool _cachedDrawMechanicMenu;
        private List<MenuItem> _cachedMechItems = new List<MenuItem>();
        private string _cachedMechSubtitle = "Veiculos Pessoais";

        private readonly List<GarageLocation> _garages = new List<GarageLocation>();
        private bool _blipsCreated;

        // Garage session state
        private bool _inGarage;
        private GarageLocation _activeGarage;
        private int _garageVeh;
        private int _playerPed;
        private int _playerIndex;
        private string _vehicleName = "VEHICLE";

        // Return position (outside garage)
        private float _exitX, _exitY, _exitZ, _exitHeading;

        // Menu state
        private MenuPage _page = MenuPage.Root;
        private int _selIndex;
        private readonly Stack<int> _indexHistory = new Stack<int>();

        // Paint preview state
        private int _paintChannel; // 0=Primary, 1=Secondary, 2=Pearlescent/Feature1, 3=Feature2
        private int _colorGroupIdx;
        private List<CarColorEntry> _filteredColors = new List<CarColorEntry>();
        private int _origC1, _origC2, _origC3, _origC4;

        // Extras preview state
        private readonly List<int> _availableExtras = new List<int>();
        private readonly Dictionary<int, bool> _origExtras = new Dictionary<int, bool>();

        // Neon preview state
        private int _origNeonIndex;

        // Wash FX timer
        private int _washFxHandle = -1;
        private int _washFxEndTick;

        // Suspension settle timer (unfreeze briefly so ride-height visibly drops/lifts)
        private int _settleUntilTick;

        // Toast notifications
        private string _toastText;
        private int _toastUntilTick;
        private int _toastR = 255, _toastG = 165, _toastB = 30;

        // Misc
        private int _lastPruneTick;
        private int _lastBlipCheckTick;
        private bool _errorLogged;
        private string _loggedPadBackend = "";
        private string _logPath;

        // Startup safety & cached render state (keeps OnDrawing free of unsafe native lookups)
        private bool _gameReady;
        private bool _isPaused;
        private bool _inGameStarted;
        private int _readyTick;

        private string _cachedPrompt;
        private bool _cachedShowNitroHud;
        private int _cachedMoney;
        private List<MenuItem> _cachedItems = new List<MenuItem>();
        private VehicleStats _cachedCurStats;
        private VehicleStats _cachedPrevStats;
        private bool _cachedShowDelta;
        private string _cachedSubtitle = "Garagem";
        private bool _cachedDrawGarageMenu;

        public Main()
        {
            OnlyRaiseKeyEventsWhenInGame = true;

            string rootDir = "";
            try { rootDir = IVGame.GameStartupPath; } catch { }
            if (string.IsNullOrEmpty(rootDir))
                rootDir = AppDomain.CurrentDomain.BaseDirectory;

            string baseDir = Path.Combine(rootDir, "IVSDKDotNet", "scripts");
            if (!Directory.Exists(baseDir))
            {
                string alt = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "IVSDKDotNet", "scripts");
                if (Directory.Exists(alt))
                    baseDir = alt;
            }
            string dataDir = Path.Combine(baseDir, "LibertyCityCustomsPlus");
            string iniPath = Path.Combine(baseDir, "LibertyCityCustomsPlus.ini");
            string wavPath = Path.Combine(dataDir, "assets", "nitro.wav");
            _logPath = Path.Combine(baseDir, "LibertyCityCustomsPlus.log");

            _cfg.Load(iniPath);
            _targetPhoneDigits = ExtractDigits(_cfg.MechanicPhoneNumber);
            _handling = new HandlingManager(_cfg, _logPath);
            _nitro = new NitroSystem(_cfg, wavPath);
            _camera = new GarageCamera(_cfg);
            _pv = new PersonalVehicleManager(_cfg, dataDir, _logPath);
            _pv.OnToast = ShowToast;
            _pv.OnSpawnedInGarage = OnPersonalVehicleSpawnedInGarage;
            _pv.Load();

            // 3 main garages (Broker/Dukes, Bohan, Alderney) + 4th classic location from 2015 mod
            _garages.Add(new GarageLocation("LCC Broker", 858.73f, -122.11f, 5.40f, 877.74f, -115.06f, 5.52f, 88.77f));
            _garages.Add(new GarageLocation("LCC Bohan", 737.59f, 1381.70f, 14.50f, 724.17f, 1381.92f, 14.50f, 359.80f));
            _garages.Add(new GarageLocation("LCC Alderney", -967.10f, 1880.72f, 21.87f, -968.58f, 1895.34f, 21.89f, 168.33f));
            if (_cfg.ShowAllFourGarages)
            {
                _garages.Add(new GarageLocation("LCC North", -475.43f, 1746.02f, 8.19f, -475.43f, 1746.02f, 8.19f, 0.0f));
            }

            _filteredColors = ColorCatalog.GetByGroup(ColorCatalog.Groups[0]);

            Initialized += OnInitialized;
            Tick += OnTick;
            Drawing += OnDrawing;
            KeyDown += OnKeyDown;
            IngameStartup += OnIngameStartup;
            GameLoad += OnGameLoad;
            Uninitialize += OnUninitialize;
        }

        private void OnInitialized(object sender, EventArgs e)
        {
            LogInfo("Initialized. logPath=" + _logPath + " targetPhone=" + _targetPhoneDigits + " pvEnabled=" + _cfg.PersonalVehiclesEnabled);
            try
            {
                if (_cfg.PersonalVehiclesEnabled && !string.IsNullOrEmpty(_targetPhoneDigits))
                {
                    _phoneRegistered = RegisterPhoneNumber(_targetPhoneDigits, OnMechanicPhoneDialed);
                    LogInfo("RegisterPhoneNumber('" + _targetPhoneDigits + "') => " + _phoneRegistered);
                }
            }
            catch (Exception ex)
            {
                _phoneRegistered = false;
                LogInfo("RegisterPhoneNumber EXC: " + ex.GetType().Name + ": " + ex.Message);
            }
        }

        private void OnGameLoad(object sender, EventArgs e)
        {
            _gameReady = false;
            _blipsCreated = false;
            _inGarage = false;
            _mechanicMenuOpen = false;
            _cachedDrawGarageMenu = false;
            _cachedDrawMechanicMenu = false;
            _cachedPrompt = null;
            _cachedShowNitroHud = false;
            _readyTick = Environment.TickCount + 2000;
            if (_pv != null) _pv.ResetForLoad();
        }

        private void OnIngameStartup(object sender, EventArgs e)
        {
            _inGameStarted = true;
            _readyTick = Environment.TickCount + 1000;
            if (_pv != null) _pv.ResetForLoad();
        }

        private void OnUninitialize(object sender, EventArgs e)
        {
            try
            {
                if (_phoneRegistered && !string.IsNullOrEmpty(_targetPhoneDigits))
                {
                    UnregisterPhoneNumber(_targetPhoneDigits);
                    _phoneRegistered = false;
                }
                if (_inGarage)
                    ForceExitGarage();
                StopWashFx();
                RemoveBlips();
                if (_pv != null) _pv.Cleanup();
                _nitro.Dispose();
                _handling.ReleaseAll();
            }
            catch
            {
            }
        }

        private void OnMechanicPhoneDialed()
        {
            try
            {
                LogInfo("OnMechanicPhoneDialed fired. ready=" + _gameReady + " inGarage=" + _inGarage + " pv=" + _cfg.PersonalVehiclesEnabled);
                if (!_gameReady || _inGarage || !_cfg.PersonalVehiclesEnabled)
                    return;

                int now = Environment.TickCount;
                if (now - _lastPhoneTriggerTick < 2500)
                    return;
                _lastPhoneTriggerTick = now;

                _mechanicMenuOpen = true;
                _mechanicInActions = false;
                _mechanicSelIndex = 0;
                _pendingConfirmKey = null;
                ShowToast("MECANICO LCC CONECTADO", 95, 210, 255);
            }
            catch (Exception ex)
            {
                LogError("PhoneDial", ex);
            }
        }

        private void OnPersonalVehicleSpawnedInGarage(int newVeh, int slot)
        {
            _garageVeh = newVeh;
            _vehicleName = _pv.Slots[slot].DisplayName;
            Natives.LOCK_CAR_DOORS(newVeh, 4);
            Natives.FREEZE_CAR_POSITION(newVeh, true);
            Natives.SET_VEH_INTERIORLIGHT(newVeh, true);
            Natives.GET_CAR_COLOURS(newVeh, out _origC1, out _origC2);
            Natives.GET_EXTRA_CAR_COLOURS(newVeh, out _origC3, out _origC4);
            ScanExtras(newVeh);
            TunedVehicleState ts = _handling.GetOrCreate(newVeh);
            _origNeonIndex = ts.NeonColorIndex;
            ShowToast(_vehicleName + " CARREGADO NA GARAGEM!", 95, 230, 125);
        }

        [HandleProcessCorruptedStateExceptions]
        private void OnKeyDown(object sender, KeyEventArgs e)
        {
            try
            {
                if (!_gameReady || _isPaused)
                    return;

                if (_inGarage)
                {
                    if (e.KeyCode == _cfg.KeyUp || e.KeyCode == Keys.Up)
                        MoveSelection(-1);
                    else if (e.KeyCode == _cfg.KeyDown || e.KeyCode == Keys.Down)
                        MoveSelection(1);
                    else if (e.KeyCode == _cfg.KeyLeft || e.KeyCode == Keys.Left)
                        HandleHorizontal(-1);
                    else if (e.KeyCode == _cfg.KeyRight || e.KeyCode == Keys.Right)
                        HandleHorizontal(1);
                    else if (e.KeyCode == _cfg.KeyConfirm || e.KeyCode == Keys.Enter)
                        ConfirmSelection();
                    else if (e.KeyCode == _cfg.KeyBack || e.KeyCode == Keys.Back)
                        GoBack();
                }
                else if (_mechanicMenuOpen)
                {
                    if (e.KeyCode == _cfg.MechanicKey || e.KeyCode == _cfg.KeyBack || e.KeyCode == Keys.Back)
                    {
                        MechanicBackOrClose();
                    }
                    else if (e.KeyCode == _cfg.KeyUp || e.KeyCode == Keys.Up)
                    {
                        MoveMechanicSelection(-1);
                    }
                    else if (e.KeyCode == _cfg.KeyDown || e.KeyCode == Keys.Down)
                    {
                        MoveMechanicSelection(1);
                    }
                    else if (e.KeyCode == _cfg.KeyConfirm || e.KeyCode == Keys.Enter)
                    {
                        ConfirmMechanicSelection();
                    }
                }
                else
                {
                    if (_cfg.PersonalVehiclesEnabled && e.KeyCode == _cfg.MechanicKey)
                    {
                        _mechanicMenuOpen = true;
                        _mechanicInActions = false;
                        _mechanicSelIndex = 0;
                        _pendingConfirmKey = null;
                    }
                    else if (e.KeyCode == _cfg.KeyEnter)
                    {
                        TryEnterNearbyGarage();
                    }
                    else if (e.KeyCode == _cfg.KeyNeonToggle)
                    {
                        ToggleNeonOnCurrentVehicle();
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("KeyDown", ex);
            }
        }

        [HandleProcessCorruptedStateExceptions]
        private void OnTick(object sender, EventArgs e)
        {
            try
            {
                // Pure memory guards BEFORE touching any native (prevents boot/load Access Violations)
                if (IVGame.IsGameRestarting() || IVTimer.GetIsPaused())
                {
                    _isPaused = true;
                    return;
                }

                IVPool pedPool = IVPools.GetPedPool();
                if (pedPool == null || IVPlayerInfo.FindThePlayerPed() == UIntPtr.Zero)
                {
                    _gameReady = false;
                    _cachedDrawGarageMenu = false;
                    _cachedPrompt = null;
                    _cachedShowNitroHud = false;
                    return;
                }

                if (!_inGameStarted)
                {
                    _inGameStarted = true;
                    _readyTick = Environment.TickCount + 1200;
                    return;
                }

                if (Environment.TickCount < _readyTick)
                {
                    return;
                }

                if (Natives.IS_PAUSE_MENU_ACTIVE())
                {
                    _isPaused = true;
                    return;
                }
                _isPaused = false;

                uint pid = Natives.GET_PLAYER_ID();
                _playerIndex = Natives.CONVERT_INT_TO_PLAYERINDEX(pid);
                Natives.GET_PLAYER_CHAR(_playerIndex, out _playerPed);

                if (_playerPed == 0 || !Natives.DOES_CHAR_EXIST(_playerPed))
                {
                    _gameReady = false;
                    _cachedDrawGarageMenu = false;
                    _cachedPrompt = null;
                    _cachedShowNitroHud = false;
                    return;
                }

                _gameReady = true;

                int now = Environment.TickCount;
                if (!_blipsCreated || now - _lastBlipCheckTick > 5000)
                {
                    EnsureBlips();
                    _lastBlipCheckTick = now;
                }

                float dt = 0.016f;
                Natives.GET_FRAME_TIME(out dt);
                if (dt <= 0f || dt > 0.2f) dt = 0.016f;

                _input.Update(_cfg.PadNitroButton, _cfg.PadNeonButton);
                if (!string.IsNullOrEmpty(_input.ActiveBackend) && _input.ActiveBackend != _loggedPadBackend)
                {
                    _loggedPadBackend = _input.ActiveBackend;
                    LogInfo("Input backend: " + _loggedPadBackend);
                }

                if (now - _lastPruneTick > 3000)
                {
                    _handling.PruneInvalid();
                    _lastPruneTick = now;
                }

                // Wash FX auto-stop
                if (_washFxHandle != -1 && now >= _washFxEndTick)
                {
                    StopWashFx();
                }

                // Render neon for all active tuned vehicles
                foreach (TunedVehicleState ts in _handling.AllStates)
                {
                    if (ts.NeonColorIndex > 0 && ts.NeonEnabled)
                    {
                        NeonSystem.RenderVehicleNeon(ts.Handle, ts.NeonColorIndex, true);
                    }
                }

                if (_pv != null)
                {
                    _pv.Update(_playerPed, _handling, _nitro);
                }

                if (_inGarage)
                {
                    TickInGarage(dt);
                }
                else
                {
                    TickOutsideGarage(dt);
                }

                // Refresh pure render cache inside Tick so OnDrawing never crashes on stale handles
                RefreshDrawCache();
            }
            catch (Exception ex)
            {
                LogError("Tick", ex);
            }
        }

        private void TickInGarage(float dt)
        {
            if (_garageVeh == 0 || !Natives.DOES_VEHICLE_EXIST(_garageVeh) || Natives.IS_CAR_DEAD(_garageVeh))
            {
                ForceExitGarage();
                return;
            }

            // Hide HUD & radar for clean showroom feel
            Natives.HIDE_HUD_AND_RADAR_THIS_FRAME();

            // Briefly unfreeze vehicle after suspension change so physics settles to new ride height
            if (_settleUntilTick > 0)
            {
                if (Environment.TickCount >= _settleUntilTick)
                {
                    Natives.FREEZE_CAR_POSITION(_garageVeh, true);
                    _settleUntilTick = 0;
                }
            }

            // Custom garage lighting
            if (_cfg.GarageLightEnabled)
            {
                float lx, ly, lz;
                Natives.GET_OFFSET_FROM_CAR_IN_WORLD_COORDS(
                    _garageVeh,
                    _cfg.GarageLightOffsetX,
                    _cfg.GarageLightOffsetY,
                    _cfg.GarageLightOffsetZ,
                    out lx, out ly, out lz);
                Natives.DRAW_LIGHT_WITH_RANGE(lx, ly, lz, _cfg.GarageLightR, _cfg.GarageLightG, _cfg.GarageLightB, _cfg.GarageLightRange, _cfg.GarageLightIntensity);
            }

            // Preview neon inside garage even if currently toggled off
            if (_page == MenuPage.Neons)
            {
                NeonSystem.RenderVehicleNeon(_garageVeh, _selIndex, true);
            }

            // Controller navigation
            if (_input.PadUpPressed) MoveSelection(-1);
            if (_input.PadDownPressed) MoveSelection(1);
            if (_input.PadLeftPressed) HandleHorizontal(-1);
            if (_input.PadRightPressed) HandleHorizontal(1);
            if (_input.PadConfirmPressed) ConfirmSelection();
            if (_input.PadBackPressed) GoBack();

            // Smooth orbital camera
            _camera.Update(_garageVeh, _input.RightStickX, _input.RightStickY, _input.TriggerZoomDelta, dt);
        }

        private void TickOutsideGarage(float dt)
        {
            PollCustomPhoneDial();

            int curVeh = GetPlayerValidVehicle();

            if (_mechanicMenuOpen)
            {
                if (_input.PadUpPressed) MoveMechanicSelection(-1);
                if (_input.PadDownPressed) MoveMechanicSelection(1);
                if (_input.PadConfirmPressed) ConfirmMechanicSelection();
                if (_input.PadBackPressed) MechanicBackOrClose();
            }
            else
            {
                if (_input.PadEnterPressed)
                    TryEnterNearbyGarage();

                if (_input.PadNeonTogglePressed)
                    ToggleNeonOnCurrentVehicle();
            }

            if (curVeh != 0)
            {
                TunedVehicleState st;
                bool hasNitro = _handling.TryGet(curVeh, out st) && st.HasNitro;
                bool nitroKeyHeld = IsKeyPressed(_cfg.KeyNitro) || _input.PadNitroHeld;
                _nitro.Update(curVeh, hasNitro, nitroKeyHeld, !Natives.IS_CHAR_DEAD(_playerPed), dt);
            }
            else
            {
                _nitro.StopEffects();
            }

            // Draw bright yellow glowing ground marker at nearby garage entrance
            float px, py, pz;
            Natives.GET_CHAR_COORDINATES(_playerPed, out px, out py, out pz);
            for (int i = 0; i < _garages.Count; i++)
            {
                GarageLocation g = _garages[i];
                float dx = px - g.EnterX;
                float dy = py - g.EnterY;
                float dz = pz - g.EnterZ;
                if (dx * dx + dy * dy + dz * dz < 65f * 65f)
                {
                    Natives.DRAW_COLOURED_CYLINDER(g.EnterX, g.EnterY, g.EnterZ - 0.5f, 2.4f, 1.3f, 255, 195, 30, 115);
                    Natives.DRAW_LIGHT_WITH_RANGE(g.EnterX, g.EnterY, g.EnterZ + 1.2f, 255, 190, 40, 7.0f, 3.0f);
                }
            }
        }

        private void RefreshDrawCache()
        {
            if (_inGarage && _garageVeh != 0 && Natives.DOES_VEHICLE_EXIST(_garageVeh))
            {
                _cachedDrawGarageMenu = true;
                _cachedPrompt = null;
                _cachedShowNitroHud = false;
                _cachedMoney = GetMoney();

                TunedVehicleState st = _handling.GetOrCreate(_garageVeh);
                List<MenuItem> items = BuildCurrentMenuItems(st);
                if (_selIndex >= items.Count) _selIndex = Math.Max(0, items.Count - 1);
                _cachedItems = items;
                _cachedSubtitle = GetPageSubtitle();

                VehicleStats curStats = _handling.ComputeStats(st, st.HandlingTier, st.TurboTier, st.SuspensionPreset);
                VehicleStats prevStats = curStats;
                bool showDelta = false;

                if (_page == MenuPage.Handling)
                {
                    int tier = _selIndex;
                    prevStats = _handling.ComputeStats(st, tier, st.TurboTier, st.SuspensionPreset);
                    showDelta = (tier != st.HandlingTier);
                }
                else if (_page == MenuPage.Turbo)
                {
                    int tier = _selIndex;
                    prevStats = _handling.ComputeStats(st, st.HandlingTier, tier, st.SuspensionPreset);
                    showDelta = (tier != st.TurboTier);
                }
                else if (_page == MenuPage.Suspension)
                {
                    int preset = _selIndex;
                    prevStats = _handling.ComputeStats(st, st.HandlingTier, st.TurboTier, preset);
                    showDelta = (preset != st.SuspensionPreset);
                }

                _cachedCurStats = curStats;
                _cachedPrevStats = prevStats;
                _cachedShowDelta = showDelta;
                _cachedDrawMechanicMenu = false;
            }
            else if (_mechanicMenuOpen)
            {
                _cachedDrawGarageMenu = false;
                _cachedDrawMechanicMenu = true;
                _cachedPrompt = null;
                _cachedMoney = GetMoney();
                List<MenuItem> mItems = BuildMechanicMenuItems();
                if (_mechanicSelIndex >= mItems.Count) _mechanicSelIndex = Math.Max(0, mItems.Count - 1);
                _cachedMechItems = mItems;
                _cachedMechSubtitle = _mechanicInActions ? ("Slot " + (_selectedSlot + 1) + " - " + (_pv.Slots[_selectedSlot].Occupied ? _pv.Slots[_selectedSlot].DisplayName : "Vazio")) : ("Veiculos Pessoais (" + _pv.CountOccupied() + "/" + PersonalVehicleManager.MAX_SLOTS + ")");
            }
            else
            {
                _cachedDrawGarageMenu = false;
                _cachedDrawMechanicMenu = false;
                _cachedPrompt = null;
                _cachedShowNitroHud = false;

                int curVeh = GetPlayerValidVehicle();
                if (curVeh != 0)
                {
                    GarageLocation near = FindNearbyGarage(curVeh, 5.5f);
                    if (near != null)
                    {
                        uint wanted = 0;
                        Natives.STORE_WANTED_LEVEL(_playerIndex, out wanted);
                        _cachedPrompt = wanted > 0
                            ? "Despiste a policia para entrar na " + near.Name
                            : "Pressione [" + _cfg.KeyEnter.ToString().ToUpperInvariant() + "] ou [X] para entrar na " + near.Name;
                    }

                    TunedVehicleState st;
                    if (_handling.TryGet(curVeh, out st) && st.HasNitro)
                    {
                        _cachedShowNitroHud = true;
                    }
                }
            }
        }

        [HandleProcessCorruptedStateExceptions]
        private void OnDrawing(object sender, EventArgs e)
        {
            try
            {
                if (!_gameReady || _isPaused)
                    return;

                string toast = (Environment.TickCount < _toastUntilTick) ? _toastText : null;

                if (_cachedDrawGarageMenu)
                {
                    MenuUI.DrawMenu(
                        "Liberty City Customs+",
                        _cachedSubtitle,
                        _cachedItems,
                        _selIndex,
                        _cachedMoney,
                        _vehicleName,
                        _cachedCurStats,
                        _cachedPrevStats,
                        _cachedShowDelta,
                        toast,
                        _toastR, _toastG, _toastB,
                        _input.UsingController);
                }
                else if (_cachedDrawMechanicMenu)
                {
                    MenuUI.DrawMechanicMenu(
                        _cfg.MechanicPhoneNumber,
                        _cachedMechSubtitle,
                        _cachedMechItems,
                        _mechanicSelIndex,
                        _cachedMoney,
                        toast,
                        _toastR, _toastG, _toastB,
                        _input.UsingController);
                }
                else
                {
                    if (!string.IsNullOrEmpty(_cachedPrompt))
                    {
                        MenuUI.DrawEntrancePrompt(_cachedPrompt);
                    }
                    if (_cachedShowNitroHud)
                    {
                        _nitro.DrawHud(false, false);
                    }
                    if (!string.IsNullOrEmpty(toast))
                    {
                        MenuUI.DrawToast(toast, _toastR, _toastG, _toastB);
                    }
                }
            }
            catch (Exception ex)
            {
                LogError("Drawing", ex);
            }
        }

        private void TryEnterNearbyGarage()
        {
            if (_inGarage) return;
            int veh = GetPlayerValidVehicle();
            if (veh == 0) return;

            GarageLocation g = FindNearbyGarage(veh, 5.5f);
            if (g == null) return;

            uint wanted = 0;
            Natives.STORE_WANTED_LEVEL(_playerIndex, out wanted);
            if (wanted > 0)
            {
                ShowToast("DESPISTE A POLICIA PRIMEIRO", 255, 85, 75);
                return;
            }

            EnterGarage(g, veh);
        }

        private void EnterGarage(GarageLocation g, int veh)
        {
            _activeGarage = g;
            _garageVeh = veh;
            _nitro.StopEffects();

            Natives.GET_CAR_COORDINATES(veh, out _exitX, out _exitY, out _exitZ);
            Natives.GET_CAR_HEADING(veh, out _exitHeading);

            uint modelHash = 0;
            Natives.GET_CAR_MODEL(veh, out modelHash);
            string disp = Natives.GET_DISPLAY_NAME_FROM_VEHICLE_MODEL(modelHash);
            string gxt = !string.IsNullOrEmpty(disp) ? Natives.GET_STRING_FROM_TEXT_FILE(disp) : "";
            _vehicleName = !string.IsNullOrEmpty(gxt) && gxt != "NULL" ? gxt : (disp ?? "VEHICLE");

            // Smooth showroom transition (fade in from brief dip only via non-conflicting call)
            Natives.SET_PLAYER_CONTROL(_playerIndex, false);
            Natives.LOCK_CAR_DOORS(veh, 4);
            Natives.FREEZE_CAR_POSITION(veh, true);

            // Only reposition if inside coordinate differs from entrance
            if (Math.Abs(g.InsideX - g.EnterX) > 0.5f || Math.Abs(g.InsideY - g.EnterY) > 0.5f)
            {
                Natives.SET_CAR_COORDINATES_NO_OFFSET(veh, g.InsideX, g.InsideY, g.InsideZ);
                Natives.SET_CAR_HEADING(veh, g.InsideHeading);
            }
            Natives.SET_CAR_ON_GROUND_PROPERLY(veh);
            Natives.SET_VEH_INTERIORLIGHT(veh, true);

            // Snapshot original colors & extras
            Natives.GET_CAR_COLOURS(veh, out _origC1, out _origC2);
            Natives.GET_EXTRA_CAR_COLOURS(veh, out _origC3, out _origC4);
            ScanExtras(veh);

            TunedVehicleState st = _handling.GetOrCreate(veh);
            _origNeonIndex = st.NeonColorIndex;

            _page = MenuPage.Root;
            _selIndex = 0;
            _indexHistory.Clear();
            _mechanicMenuOpen = false;
            _pendingConfirmKey = null;
            _inGarage = true;

            _camera.Activate(veh);
        }

        private void ForceExitGarage()
        {
            if (!_inGarage) return;

            int veh = _garageVeh;
            GarageLocation g = _activeGarage;

            _inGarage = false;
            _camera.Deactivate(_playerPed);

            if (veh != 0 && Natives.DOES_VEHICLE_EXIST(veh))
            {
                // Restore unsaved paint/extra previews just in case
                Natives.CHANGE_CAR_COLOUR(veh, _origC1, _origC2);
                Natives.SET_EXTRA_CAR_COLOURS(veh, _origC3, _origC4);
                Natives.SET_VEH_INTERIORLIGHT(veh, false);
                Natives.FREEZE_CAR_POSITION(veh, false);
                Natives.LOCK_CAR_DOORS(veh, 1);

                if (g != null && (Math.Abs(g.InsideX - g.EnterX) > 0.5f || Math.Abs(g.InsideY - g.EnterY) > 0.5f))
                {
                    Natives.SET_CAR_COORDINATES_NO_OFFSET(veh, _exitX, _exitY, _exitZ);
                    Natives.SET_CAR_HEADING(veh, _exitHeading);
                    Natives.SET_CAR_ON_GROUND_PROPERLY(veh);
                }

                // Refill nitro when leaving the garage
                TunedVehicleState st;
                if (_handling.TryGet(veh, out st) && st.HasNitro)
                {
                    _nitro.Refill();
                }
            }

            Natives.SET_PLAYER_CONTROL(_playerIndex, true);
            _garageVeh = 0;
            _activeGarage = null;
        }

        private List<MenuItem> BuildCurrentMenuItems(TunedVehicleState st)
        {
            List<MenuItem> items = new List<MenuItem>();

            switch (_page)
            {
                case MenuPage.Root:
                    items.Add(new MenuItem("Reparar veiculo", RepairPriceLabel()));
                    items.Add(new MenuItem("Lavar veiculo", PriceLabel(_cfg.PriceWash)));
                    items.Add(new MenuItem("Performance (Turbo/Handling/Susp)", ">"));
                    items.Add(new MenuItem("Pintura (4 canais)", ">"));
                    items.Add(new MenuItem("Neons (underglow)", st.NeonColorIndex > 0 ? NeonCatalog.Colors[st.NeonColorIndex].Name : "Desligado"));
                    items.Add(new MenuItem("Extras do veiculo", _availableExtras.Count > 0 ? (_availableExtras.Count + " disp.") : "Nenhum"));
                    items.Add(new MenuItem("Nitro (NOS)", st.HasNitro ? "INSTALADO" : PriceLabel(_cfg.PriceNitro)) { Installed = st.HasNitro });
                    items.Add(new MenuItem("Blindagem", ">"));
                    items.Add(new MenuItem("Veiculos pessoais (" + _pv.CountOccupied() + "/" + PersonalVehicleManager.MAX_SLOTS + ")", ">"));
                    items.Add(new MenuItem("Iluminacao da garagem", ">"));
                    items.Add(new MenuItem("Sair da garagem", ""));
                    break;

                case MenuPage.PersonalVehicles:
                    for (int i = 0; i < PersonalVehicleManager.MAX_SLOTS; i++)
                    {
                        SavedVehicle sv = _pv.Slots[i];
                        string label = sv.Occupied ? ((i + 1) + ". " + sv.DisplayName + (sv.IsPrimary ? " *" : "")) : ((i + 1) + ". [Vazio]");
                        string badge = sv.StatusLabel();
                        MenuItem mi = new MenuItem(label, badge);
                        mi.Installed = sv.Occupied && (sv.Status == PersonalVehicleStatus.Stored || sv.Status == PersonalVehicleStatus.ActiveOnStreet);
                        mi.Unavailable = sv.Occupied && sv.Status == PersonalVehicleStatus.Destroyed;
                        items.Add(mi);
                    }
                    break;

                case MenuPage.PersonalVehicleActions:
                    SavedVehicle selSv = _pv.Slots[_selectedSlot];
                    items.Add(new MenuItem("Salvar veiculo atual aqui", selSv.Occupied ? "SUBSTITUIR" : "SALVAR"));
                    items.Add(new MenuItem("Trazer para esta garagem", selSv.Occupied ? "CARREGAR" : "-") { Unavailable = !selSv.Occupied });
                    items.Add(new MenuItem("Definir como principal (*)", (selSv.Occupied && selSv.IsPrimary) ? "ATIVO" : (selSv.Occupied ? "MARCAR" : "-")) { Installed = selSv.Occupied && selSv.IsPrimary, Unavailable = !selSv.Occupied });
                    items.Add(new MenuItem("Remover dos pessoais", selSv.Occupied ? "REMOVER" : "-") { Unavailable = !selSv.Occupied });
                    break;

                case MenuPage.Performance:
                    items.Add(new MenuItem("Turbo / Motor", st.TurboTier == 0 ? "Original" : ("Estagio " + st.TurboTier)));
                    items.Add(new MenuItem("Handling / Freios / Tracao", st.HandlingTier == 0 ? "Original" : ("Nivel " + st.HandlingTier)));
                    items.Add(new MenuItem("Suspensao / Altura", _cfg.SuspensionPresets[st.SuspensionPreset].Name));
                    break;

                case MenuPage.Turbo:
                    items.Add(new MenuItem("Original", st.TurboTier == 0 ? "INSTALADO" : "GRATIS") { Installed = (st.TurboTier == 0) });
                    AddTierItem(items, "Estagio 1 - Street", 1, st.TurboTier, _cfg.TurboPrices);
                    AddTierItem(items, "Estagio 2 - Sport", 2, st.TurboTier, _cfg.TurboPrices);
                    AddTierItem(items, "Estagio 3 - Race", 3, st.TurboTier, _cfg.TurboPrices);
                    break;

                case MenuPage.Handling:
                    items.Add(new MenuItem("Original", st.HandlingTier == 0 ? "INSTALADO" : "GRATIS") { Installed = (st.HandlingTier == 0) });
                    AddTierItem(items, "Nivel 1 - Street", 1, st.HandlingTier, _cfg.HandlingPrices);
                    AddTierItem(items, "Nivel 2 - Sport", 2, st.HandlingTier, _cfg.HandlingPrices);
                    AddTierItem(items, "Nivel 3 - Track", 3, st.HandlingTier, _cfg.HandlingPrices);
                    break;

                case MenuPage.Suspension:
                    for (int i = 0; i < _cfg.SuspensionPresets.Length; i++)
                    {
                        bool inst = (st.SuspensionPreset == i);
                        items.Add(new MenuItem(_cfg.SuspensionPresets[i].Name, inst ? "INSTALADO" : PriceLabel(_cfg.SuspensionPrices[i])) { Installed = inst });
                    }
                    break;

                case MenuPage.Respray:
                    items.Add(new MenuItem("Cor primaria", ColorCatalog.GetNameByIndex(_origC1)));
                    items.Add(new MenuItem("Cor secundaria", ColorCatalog.GetNameByIndex(_origC2)));
                    items.Add(new MenuItem("Perolado / Extra 1", ColorCatalog.GetNameByIndex(_origC3)));
                    items.Add(new MenuItem("Detalhe / Extra 2", ColorCatalog.GetNameByIndex(_origC4)));
                    break;

                case MenuPage.ColorPicker:
                    for (int i = 0; i < _filteredColors.Count; i++)
                    {
                        CarColorEntry c = _filteredColors[i];
                        int curCol = GetChannelColor(_paintChannel);
                        bool inst = (curCol == c.Index);
                        MenuItem mi = new MenuItem(c.Name, inst ? "ATUAL" : PriceLabel(_cfg.PricePaint));
                        mi.Installed = inst;
                        mi.HasSwatch = true;
                        mi.SwatchR = c.R;
                        mi.SwatchG = c.G;
                        mi.SwatchB = c.B;
                        items.Add(mi);
                    }
                    break;

                case MenuPage.Neons:
                    for (int i = 0; i < NeonCatalog.Colors.Length; i++)
                    {
                        NeonColorEntry nc = NeonCatalog.Colors[i];
                        bool inst = (st.NeonColorIndex == i);
                        string val = inst ? "ATUAL" : (i == 0 ? "GRATIS" : PriceLabel(_cfg.PriceNeon));
                        MenuItem mi = new MenuItem(nc.Name, val);
                        mi.Installed = inst;
                        if (i > 0)
                        {
                            mi.HasSwatch = true;
                            mi.SwatchR = nc.R;
                            mi.SwatchG = nc.G;
                            mi.SwatchB = nc.B;
                        }
                        items.Add(mi);
                    }
                    break;

                case MenuPage.Extras:
                    for (int i = 0; i < _availableExtras.Count; i++)
                    {
                        int ex = _availableExtras[i];
                        bool on = Natives.IS_VEHICLE_EXTRA_TURNED_ON(_garageVeh, (uint)ex);
                        items.Add(new MenuItem("Extra " + ex, on ? "ATIVADO" : PriceLabel(_cfg.PriceExtra)) { Installed = on });
                    }
                    if (_availableExtras.Count == 0)
                    {
                        items.Add(new MenuItem("Sem extras neste modelo", "") { Unavailable = true });
                    }
                    break;

                case MenuPage.Armor:
                    items.Add(new MenuItem("Pneus a prova de balas", st.BulletproofTires ? "INSTALADO" : PriceLabel(_cfg.PriceBulletproofTires)) { Installed = st.BulletproofTires });
                    items.Add(new MenuItem("Carroceria blindada", st.BulletproofBody ? "INSTALADO" : PriceLabel(_cfg.PriceBulletproofBody)) { Installed = st.BulletproofBody });
                    break;

                case MenuPage.GarageLight:
                    items.Add(new MenuItem("Luz da garagem", _cfg.GarageLightEnabled ? "LIGADA" : "DESLIGADA") { Installed = _cfg.GarageLightEnabled });
                    items.Add(new MenuItem("Intensidade", _cfg.GarageLightIntensity.ToString("0.0", CultureInfo.InvariantCulture)));
                    items.Add(new MenuItem("Alcance", _cfg.GarageLightRange.ToString("0.0", CultureInfo.InvariantCulture)));
                    items.Add(new MenuItem("Vermelho (R)", _cfg.GarageLightR.ToString(CultureInfo.InvariantCulture)));
                    items.Add(new MenuItem("Verde (G)", _cfg.GarageLightG.ToString(CultureInfo.InvariantCulture)));
                    items.Add(new MenuItem("Azul (B)", _cfg.GarageLightB.ToString(CultureInfo.InvariantCulture)));
                    items.Add(new MenuItem("Salvar no .ini", "APLICAR"));
                    break;
            }

            return items;
        }

        private void AddTierItem(List<MenuItem> items, string label, int tier, int currentTier, int[] prices)
        {
            if (currentTier == tier)
            {
                items.Add(new MenuItem(label, "INSTALADO") { Installed = true });
            }
            else if (currentTier > tier)
            {
                items.Add(new MenuItem(label, "INCLUSO") { Installed = true });
            }
            else
            {
                int diff = prices[tier] - prices[currentTier];
                if (diff < 0) diff = prices[tier];
                items.Add(new MenuItem(label, PriceLabel(diff)));
            }
        }

        private void MoveSelection(int delta)
        {
            if (!_inGarage || _garageVeh == 0) return;
            TunedVehicleState st = _handling.GetOrCreate(_garageVeh);
            int count = BuildCurrentMenuItems(st).Count;
            if (count <= 0) return;

            _selIndex = (_selIndex + delta) % count;
            if (_selIndex < 0) _selIndex += count;

            ApplyLivePreview();
        }

        private void HandleHorizontal(int delta)
        {
            if (!_inGarage) return;

            if (_page == MenuPage.ColorPicker)
            {
                _colorGroupIdx = (_colorGroupIdx + delta) % ColorCatalog.Groups.Length;
                if (_colorGroupIdx < 0) _colorGroupIdx += ColorCatalog.Groups.Length;
                _filteredColors = ColorCatalog.GetByGroup(ColorCatalog.Groups[_colorGroupIdx]);
                _selIndex = 0;
                ApplyLivePreview();
            }
            else if (_page == MenuPage.GarageLight)
            {
                switch (_selIndex)
                {
                    case 0: _cfg.GarageLightEnabled = !_cfg.GarageLightEnabled; break;
                    case 1: _cfg.GarageLightIntensity = ClampFloat(_cfg.GarageLightIntensity + delta * 0.5f, 0.5f, 15f); break;
                    case 2: _cfg.GarageLightRange = ClampFloat(_cfg.GarageLightRange + delta * 0.5f, 2f, 30f); break;
                    case 3: _cfg.GarageLightR = ClampInt(_cfg.GarageLightR + delta * 15, 0, 255); break;
                    case 4: _cfg.GarageLightG = ClampInt(_cfg.GarageLightG + delta * 15, 0, 255); break;
                    case 5: _cfg.GarageLightB = ClampInt(_cfg.GarageLightB + delta * 15, 0, 255); break;
                }
            }
        }

        private void ApplyLivePreview()
        {
            if (_page == MenuPage.ColorPicker && _selIndex >= 0 && _selIndex < _filteredColors.Count)
            {
                ApplyPaintChannel(_paintChannel, _filteredColors[_selIndex].Index);
            }
            else if (_page == MenuPage.Extras && _availableExtras.Count > 0)
            {
                for (int i = 0; i < _availableExtras.Count; i++)
                {
                    int ex = _availableExtras[i];
                    bool origOn;
                    _origExtras.TryGetValue(ex, out origOn);
                    bool shouldOn = (i == _selIndex) ? true : origOn;
                    Natives.TURN_OFF_VEHICLE_EXTRA(_garageVeh, ex, !shouldOn);
                }
            }
        }

        private void ConfirmSelection()
        {
            if (!_inGarage || _garageVeh == 0) return;
            TunedVehicleState st = _handling.GetOrCreate(_garageVeh);

            switch (_page)
            {
                case MenuPage.Root:
                    switch (_selIndex)
                    {
                        case 0: PurchaseRepair(); break;
                        case 1: PurchaseWash(); break;
                        case 2: PushPage(MenuPage.Performance, CameraPreset.FrontEngine); break;
                        case 3: PushPage(MenuPage.Respray, CameraPreset.Paint); break;
                        case 4:
                            _origNeonIndex = st.NeonColorIndex;
                            PushPage(MenuPage.Neons, CameraPreset.LowNeon);
                            break;
                        case 5:
                            if (_availableExtras.Count > 0)
                            {
                                ScanExtras(_garageVeh);
                                PushPage(MenuPage.Extras, CameraPreset.Overview);
                                ApplyLivePreview();
                            }
                            else ShowToast("MODELO SEM EXTRAS", 220, 160, 70);
                            break;
                        case 6: PurchaseNitro(st); break;
                        case 7: PushPage(MenuPage.Armor, CameraPreset.Overview); break;
                        case 8:
                            if (_cfg.PersonalVehiclesEnabled) PushPage(MenuPage.PersonalVehicles, CameraPreset.Overview);
                            else ShowToast("VEICULOS PESSOAIS DESATIVADOS NO .INI", 220, 160, 70);
                            break;
                        case 9: PushPage(MenuPage.GarageLight, CameraPreset.Overview); break;
                        case 10: ForceExitGarage(); break;
                    }
                    break;

                case MenuPage.PersonalVehicles:
                    _selectedSlot = _selIndex;
                    _pendingConfirmKey = null;
                    PushPage(MenuPage.PersonalVehicleActions, CameraPreset.Overview);
                    break;

                case MenuPage.PersonalVehicleActions:
                    HandleGaragePersonalVehicleAction(_selIndex, st);
                    break;

                case MenuPage.Performance:
                    if (_selIndex == 0) PushPage(MenuPage.Turbo, CameraPreset.FrontEngine);
                    else if (_selIndex == 1) PushPage(MenuPage.Handling, CameraPreset.Overview);
                    else if (_selIndex == 2) PushPage(MenuPage.Suspension, CameraPreset.WheelsSide);
                    break;

                case MenuPage.Turbo:
                    PurchaseTurbo(st, _selIndex);
                    break;

                case MenuPage.Handling:
                    PurchaseHandling(st, _selIndex);
                    break;

                case MenuPage.Suspension:
                    PurchaseSuspension(st, _selIndex);
                    break;

                case MenuPage.Respray:
                    _paintChannel = _selIndex;
                    _colorGroupIdx = 0;
                    _filteredColors = ColorCatalog.GetByGroup(ColorCatalog.Groups[0]);
                    PushPage(MenuPage.ColorPicker, CameraPreset.Paint);
                    ApplyLivePreview();
                    break;

                case MenuPage.ColorPicker:
                    PurchasePaint();
                    break;

                case MenuPage.Neons:
                    PurchaseNeon(st, _selIndex);
                    break;

                case MenuPage.Extras:
                    if (_availableExtras.Count > 0)
                        PurchaseExtra(_availableExtras[_selIndex]);
                    break;

                case MenuPage.Armor:
                    if (_selIndex == 0) PurchaseBulletproofTires(st);
                    else if (_selIndex == 1) PurchaseBulletproofBody(st);
                    break;

                case MenuPage.GarageLight:
                    if (_selIndex == 0) _cfg.GarageLightEnabled = !_cfg.GarageLightEnabled;
                    else if (_selIndex == 6)
                    {
                        _cfg.SaveGarageLighting();
                        ShowToast("ILUMINACAO SALVA NO .INI", 95, 230, 125);
                    }
                    break;
            }
        }

        private void GoBack()
        {
            if (!_inGarage) return;

            if (_page == MenuPage.ColorPicker)
            {
                // Restore saved colors on cancel
                Natives.CHANGE_CAR_COLOUR(_garageVeh, _origC1, _origC2);
                Natives.SET_EXTRA_CAR_COLOURS(_garageVeh, _origC3, _origC4);
                _page = MenuPage.Respray;
                _selIndex = PopIndex();
                _camera.SetPreset(CameraPreset.Paint);
            }
            else if (_page == MenuPage.Extras)
            {
                RestoreExtras();
                _page = MenuPage.Root;
                _selIndex = PopIndex();
                _camera.SetPreset(CameraPreset.Overview);
            }
            else if (_page == MenuPage.PersonalVehicleActions)
            {
                _pendingConfirmKey = null;
                _page = MenuPage.PersonalVehicles;
                _selIndex = PopIndex();
                _camera.SetPreset(CameraPreset.Overview);
            }
            else if (_page == MenuPage.Turbo || _page == MenuPage.Handling || _page == MenuPage.Suspension)
            {
                _page = MenuPage.Performance;
                _selIndex = PopIndex();
                _camera.SetPreset(CameraPreset.FrontEngine);
            }
            else if (_page == MenuPage.Root)
            {
                ForceExitGarage();
            }
            else
            {
                _page = MenuPage.Root;
                _selIndex = PopIndex();
                _camera.SetPreset(CameraPreset.Overview);
            }
        }

        private void PushPage(MenuPage next, CameraPreset camPreset)
        {
            _indexHistory.Push(_selIndex);
            _page = next;
            _selIndex = 0;
            _camera.SetPreset(camPreset);
        }

        private int PopIndex()
        {
            return _indexHistory.Count > 0 ? _indexHistory.Pop() : 0;
        }

        private string GetPageSubtitle()
        {
            switch (_page)
            {
                case MenuPage.Root: return _activeGarage != null ? _activeGarage.Name : "Garagem";
                case MenuPage.Performance: return "Performance";
                case MenuPage.Turbo: return "Turbo / Motor";
                case MenuPage.Handling: return "Handling / Freios";
                case MenuPage.Suspension: return "Suspensao / Altura";
                case MenuPage.Respray: return "Pintura";
                case MenuPage.ColorPicker: return ColorCatalog.Groups[_colorGroupIdx] + " (A/D)";
                case MenuPage.Neons: return "Neons (Underglow)";
                case MenuPage.Extras: return "Extras";
                case MenuPage.Armor: return "Blindagem";
                case MenuPage.PersonalVehicles: return "Veiculos Pessoais";
                case MenuPage.PersonalVehicleActions: return "Slot " + (_selectedSlot + 1);
                case MenuPage.GarageLight: return "Iluminacao (A/D)";
                default: return "Garagem";
            }
        }

        private void PurchaseRepair()
        {
            int price = ComputeRepairPrice();
            if (price <= 0)
            {
                ShowToast("VEICULO NAO PRECISA REPARO", 255, 195, 70);
                return;
            }
            if (!TryPay(price)) return;

            Natives.FIX_CAR(_garageVeh);
            Natives.SET_ENGINE_HEALTH(_garageVeh, 1000.0f);
            Natives.SET_CAR_HEALTH(_garageVeh, 1000);
            ShowToast(_cfg.FreeMode ? "VEICULO REPARADO (GRATIS)!" : ("REPARADO POR $" + price.ToString("N0")), 95, 230, 125);
        }

        private void PurchaseWash()
        {
            if (!TryPay(_cfg.PriceWash)) return;
            Natives.WASH_VEHICLE_TEXTURES(_garageVeh, 255);
            Natives.SET_VEHICLE_DIRT_LEVEL(_garageVeh, 0.0f);

            // Water spray FX inspired by 2015 mod
            try
            {
                StopWashFx();
                _washFxHandle = Natives.START_PTFX_ON_VEH("shot_directed_water", _garageVeh, 0f, 0f, 1.8f, 0f, 1.57f, 0f, 1.2f);
                _washFxEndTick = Environment.TickCount + 1800;
            }
            catch
            {
            }

            ShowToast("VEICULO LAVADO!", 95, 225, 255);
        }

        private void PurchaseTurbo(TunedVehicleState st, int tier)
        {
            if (tier == st.TurboTier)
            {
                ShowToast("JA INSTALADO", 255, 195, 70);
                return;
            }
            int cost = _cfg.FreeMode ? 0 : (tier > st.TurboTier ? Math.Max(0, _cfg.TurboPrices[tier] - _cfg.TurboPrices[st.TurboTier]) : 0);
            if (cost > 0 && GetMoney() < cost)
            {
                ShowToast("DINHEIRO INSUFICIENTE", 255, 85, 75);
                return;
            }

            string err;
            if (!_handling.ApplyTuning(_garageVeh, st.HandlingTier, tier, st.SuspensionPreset, out err))
            {
                ShowToast(err ?? "FALHA NO TURBO", 255, 85, 75);
                return;
            }
            if (cost > 0) AddMoney(-cost);
            SyncCurrentVehicleIfSaved(st);
            ShowToast(tier == 0 ? "TURBO REMOVIDO" : ("TURBO ESTAGIO " + tier + " INSTALADO!"), 95, 230, 125);
        }

        private void PurchaseHandling(TunedVehicleState st, int tier)
        {
            if (tier == st.HandlingTier)
            {
                ShowToast("JA INSTALADO", 255, 195, 70);
                return;
            }
            int cost = _cfg.FreeMode ? 0 : (tier > st.HandlingTier ? Math.Max(0, _cfg.HandlingPrices[tier] - _cfg.HandlingPrices[st.HandlingTier]) : 0);
            if (cost > 0 && GetMoney() < cost)
            {
                ShowToast("DINHEIRO INSUFICIENTE", 255, 85, 75);
                return;
            }

            string err;
            if (!_handling.ApplyTuning(_garageVeh, tier, st.TurboTier, st.SuspensionPreset, out err))
            {
                ShowToast(err ?? "FALHA NO HANDLING", 255, 85, 75);
                return;
            }
            if (cost > 0) AddMoney(-cost);
            SyncCurrentVehicleIfSaved(st);
            ShowToast(tier == 0 ? "HANDLING ORIGINAL RESTAURADO" : ("HANDLING NIVEL " + tier + " INSTALADO!"), 95, 230, 125);
        }

        private void PurchaseSuspension(TunedVehicleState st, int preset)
        {
            if (preset == st.SuspensionPreset)
            {
                ShowToast("JA INSTALADO", 255, 195, 70);
                return;
            }
            int cost = _cfg.FreeMode ? 0 : _cfg.SuspensionPrices[preset];
            if (cost > 0 && GetMoney() < cost)
            {
                ShowToast("DINHEIRO INSUFICIENTE", 255, 85, 75);
                return;
            }

            string err;
            if (!_handling.ApplyTuning(_garageVeh, st.HandlingTier, st.TurboTier, preset, out err))
            {
                ShowToast(err ?? "FALHA NA SUSPENSAO", 255, 85, 75);
                return;
            }
            if (cost > 0) AddMoney(-cost);
            // Briefly unfreeze + nudge down so the car visibly settles at the new ride height!
            TriggerSuspensionSettle();
            SyncCurrentVehicleIfSaved(st);
            ShowToast(_cfg.SuspensionPresets[preset].Name.ToUpperInvariant(), 95, 230, 125);
        }

        private void TriggerSuspensionSettle()
        {
            if (_garageVeh == 0 || !Natives.DOES_VEHICLE_EXIST(_garageVeh)) return;
            Natives.FREEZE_CAR_POSITION(_garageVeh, false);
            Natives.APPLY_FORCE_TO_CAR(_garageVeh, 1, 0f, 0f, -0.20f, 0f, 0f, 0f, 0, 1, 1, 1);
            _settleUntilTick = Environment.TickCount + 500;
        }

        private void PurchasePaint()
        {
            if (_selIndex < 0 || _selIndex >= _filteredColors.Count) return;
            CarColorEntry c = _filteredColors[_selIndex];
            if (GetChannelColor(_paintChannel) == c.Index)
            {
                ShowToast("COR JA APLICADA", 255, 195, 70);
                return;
            }
            if (!TryPay(_cfg.PricePaint)) return;

            SetSavedChannelColor(_paintChannel, c.Index);
            Natives.CHANGE_CAR_COLOUR(_garageVeh, _origC1, _origC2);
            Natives.SET_EXTRA_CAR_COLOURS(_garageVeh, _origC3, _origC4);
            SyncCurrentVehicleIfSaved(_handling.GetOrCreate(_garageVeh));
            ShowToast("PINTURA APLICADA: " + c.Name, 95, 230, 125);
        }

        private void PurchaseNeon(TunedVehicleState st, int neonIdx)
        {
            if (st.NeonColorIndex == neonIdx)
            {
                ShowToast("JA SELECIONADO", 255, 195, 70);
                return;
            }
            if (neonIdx > 0 && !TryPay(_cfg.PriceNeon)) return;

            st.NeonColorIndex = neonIdx;
            st.NeonEnabled = (neonIdx > 0);
            _origNeonIndex = neonIdx;
            SyncCurrentVehicleIfSaved(st);
            ShowToast(neonIdx == 0 ? "NEON REMOVIDO" : ("NEON: " + NeonCatalog.Colors[neonIdx].Name + " [" + _cfg.KeyNeonToggle + "]"), 95, 230, 125);
        }

        private void PurchaseExtra(int extraId)
        {
            bool origOn;
            _origExtras.TryGetValue(extraId, out origOn);
            if (!origOn && !TryPay(_cfg.PriceExtra)) return;

            bool newOn = !origOn;
            _origExtras[extraId] = newOn;
            Natives.TURN_OFF_VEHICLE_EXTRA(_garageVeh, extraId, !newOn);
            SyncCurrentVehicleIfSaved(_handling.GetOrCreate(_garageVeh));
            ShowToast("EXTRA " + extraId + (newOn ? " INSTALADO" : " REMOVIDO"), 95, 230, 125);
        }

        private void PurchaseNitro(TunedVehicleState st)
        {
            if (st.HasNitro)
            {
                ShowToast("NITRO JA INSTALADO", 255, 195, 70);
                return;
            }
            if (!TryPay(_cfg.PriceNitro)) return;

            st.HasNitro = true;
            _nitro.Refill();
            SyncCurrentVehicleIfSaved(st);
            ShowToast("NITRO INSTALADO! SEGURE " + _cfg.KeyNitro.ToString().ToUpperInvariant(), 95, 225, 255);
        }

        private void PurchaseBulletproofTires(TunedVehicleState st)
        {
            if (st.BulletproofTires)
            {
                ShowToast("PNEUS JA BLINDADOS", 255, 195, 70);
                return;
            }
            if (!TryPay(_cfg.PriceBulletproofTires)) return;

            st.BulletproofTires = true;
            Natives.SET_CAN_BURST_CAR_TYRES(_garageVeh, false);
            SyncCurrentVehicleIfSaved(st);
            ShowToast("PNEUS BLINDADOS INSTALADOS!", 95, 230, 125);
        }

        private void PurchaseBulletproofBody(TunedVehicleState st)
        {
            if (st.BulletproofBody)
            {
                ShowToast("CARROCERIA JA BLINDADA", 255, 195, 70);
                return;
            }
            if (!TryPay(_cfg.PriceBulletproofBody)) return;

            st.BulletproofBody = true;
            Natives.SET_CAR_PROOFS(_garageVeh, true, true, true, false, true);
            SyncCurrentVehicleIfSaved(st);
            ShowToast("CARROCERIA BLINDADA INSTALADA!", 95, 230, 125);
        }

        private void SyncCurrentVehicleIfSaved(TunedVehicleState st)
        {
            if (_pv != null && _garageVeh != 0)
            {
                _pv.SyncLiveTuningIfTracked(_garageVeh, _vehicleName, st);
            }
        }

        private bool ConfirmTwice(string key, string warningMsg)
        {
            int now = Environment.TickCount;
            if (_pendingConfirmKey == key && now <= _pendingConfirmUntilTick)
            {
                _pendingConfirmKey = null;
                return true;
            }
            _pendingConfirmKey = key;
            _pendingConfirmUntilTick = now + 3500;
            ShowToast(warningMsg, 255, 195, 65);
            return false;
        }

        private void HandleGaragePersonalVehicleAction(int actionIdx, TunedVehicleState st)
        {
            SavedVehicle sv = _pv.Slots[_selectedSlot];
            if (actionIdx == 0)
            {
                if (sv.Occupied && !ConfirmTwice("g_ovr_" + _selectedSlot, "CONFIRME PARA SUBSTITUIR " + sv.DisplayName))
                    return;

                if (_pv.CaptureFromLiveVehicle(_selectedSlot, _garageVeh, _vehicleName, st, true, false))
                    ShowToast(_vehicleName + " SALVO NO SLOT " + (_selectedSlot + 1) + "!", 95, 230, 125);
                else
                    ShowToast("FALHA AO SALVAR VEICULO", 255, 85, 75);
            }
            else if (actionIdx == 1)
            {
                if (!sv.Occupied) return;
                if (sv.Status == PersonalVehicleStatus.Destroyed)
                {
                    if (!TryPay(_cfg.PriceInsurance)) return;
                }
                float gx, gy, gz, gh;
                Natives.GET_CAR_COORDINATES(_garageVeh, out gx, out gy, out gz);
                Natives.GET_CAR_HEADING(_garageVeh, out gh);
                if (_pv.QueueGarageSpawn(_selectedSlot, gx, gy, gz + 0.3f, gh, _garageVeh))
                {
                    ShowToast("CHAMANDO " + sv.DisplayName + "...", 100, 210, 255);
                    _page = MenuPage.Root;
                    _selIndex = 0;
                    _indexHistory.Clear();
                }
            }
            else if (actionIdx == 2)
            {
                if (!sv.Occupied) return;
                _pv.SetPrimarySlot(_selectedSlot);
                ShowToast(sv.DisplayName + " DEFINIDO COMO PRINCIPAL!", 95, 230, 125);
            }
            else if (actionIdx == 3)
            {
                if (!sv.Occupied) return;
                if (!ConfirmTwice("g_del_" + _selectedSlot, "CONFIRME PARA REMOVER " + sv.DisplayName))
                    return;

                _pv.RemoveSlot(_selectedSlot);
                ShowToast("VEICULO REMOVIDO DOS PESSOAIS", 255, 195, 70);
            }
        }

        private List<MenuItem> BuildMechanicMenuItems()
        {
            List<MenuItem> items = new List<MenuItem>();
            if (!_mechanicInActions)
            {
                for (int i = 0; i < PersonalVehicleManager.MAX_SLOTS; i++)
                {
                    SavedVehicle sv = _pv.Slots[i];
                    string label = sv.Occupied ? ((i + 1) + ". " + sv.DisplayName + (sv.IsPrimary ? " *" : "")) : ((i + 1) + ". [Vazio]");
                    MenuItem mi = new MenuItem(label, sv.StatusLabel());
                    mi.Installed = sv.Occupied && (sv.Status == PersonalVehicleStatus.Stored || sv.Status == PersonalVehicleStatus.ActiveOnStreet);
                    mi.Unavailable = sv.Occupied && sv.Status == PersonalVehicleStatus.Destroyed;
                    items.Add(mi);
                }
                items.Add(new MenuItem("Fechar", ""));
            }
            else
            {
                SavedVehicle sv = _pv.Slots[_selectedSlot];
                int curVeh = GetPlayerValidVehicle();
                if (sv.Occupied)
                {
                    if (sv.Status == PersonalVehicleStatus.Destroyed)
                    {
                        items.Add(new MenuItem("Acionar seguro e entregar", PriceLabel(_cfg.PriceInsurance)) { Unavailable = false });
                    }
                    else
                    {
                        items.Add(new MenuItem("Chamar veiculo (entrega direta)", PriceLabel(_cfg.PriceDelivery)));
                        if (sv.Status == PersonalVehicleStatus.ActiveOnStreet)
                            items.Add(new MenuItem("Guardar na garagem", "RECOLHER"));
                    }
                    items.Add(new MenuItem("Definir vaga da safehouse aqui", sv.HasHomeSpot ? "ATUALIZAR" : "MARCAR"));
                    items.Add(new MenuItem("Definir como principal (*)", sv.IsPrimary ? "ATIVO" : "MARCAR") { Installed = sv.IsPrimary });
                    if (curVeh != 0)
                        items.Add(new MenuItem("Substituir pelo carro atual", "SUBSTITUIR"));
                    items.Add(new MenuItem("Remover dos pessoais", "REMOVER"));
                }
                else
                {
                    items.Add(new MenuItem("Salvar carro atual aqui", curVeh != 0 ? "SALVAR" : "ENTRE NUM CARRO") { Unavailable = (curVeh == 0) });
                }
                items.Add(new MenuItem("Voltar", ""));
            }
            return items;
        }

        private void MoveMechanicSelection(int delta)
        {
            List<MenuItem> items = BuildMechanicMenuItems();
            if (items.Count <= 0) return;
            _mechanicSelIndex = (_mechanicSelIndex + delta) % items.Count;
            if (_mechanicSelIndex < 0) _mechanicSelIndex += items.Count;
        }

        private void MechanicBackOrClose()
        {
            _pendingConfirmKey = null;
            if (_mechanicInActions)
            {
                _mechanicInActions = false;
                _mechanicSelIndex = _selectedSlot;
            }
            else
            {
                _mechanicMenuOpen = false;
            }
        }

        private void ConfirmMechanicSelection()
        {
            if (!_mechanicInActions)
            {
                if (_mechanicSelIndex >= PersonalVehicleManager.MAX_SLOTS)
                {
                    _mechanicMenuOpen = false;
                    return;
                }
                _selectedSlot = _mechanicSelIndex;
                _mechanicInActions = true;
                _mechanicSelIndex = 0;
                _pendingConfirmKey = null;
                return;
            }

            List<MenuItem> items = BuildMechanicMenuItems();
            if (_mechanicSelIndex < 0 || _mechanicSelIndex >= items.Count) return;
            string lbl = items[_mechanicSelIndex].Label;
            SavedVehicle sv = _pv.Slots[_selectedSlot];
            int curVeh = GetPlayerValidVehicle();

            if (lbl == "Voltar")
            {
                MechanicBackOrClose();
            }
            else if (lbl == "Chamar veiculo (entrega direta)")
            {
                if (!TryPay(_cfg.PriceDelivery)) return;
                if (_pv.QueueDirectStreetSpawn(_selectedSlot, _playerPed))
                {
                    ShowToast("ENTREGANDO " + sv.DisplayName + "...", 100, 210, 255);
                    _mechanicMenuOpen = false;
                }
            }
            else if (lbl == "Acionar seguro e entregar")
            {
                if (!TryPay(_cfg.PriceInsurance)) return;
                sv.Status = PersonalVehicleStatus.Stored;
                _pv.Save();
                if (_pv.QueueDirectStreetSpawn(_selectedSlot, _playerPed))
                {
                    ShowToast("SEGURO ACIONADO! ENTREGANDO " + sv.DisplayName + "...", 95, 230, 125);
                    _mechanicMenuOpen = false;
                }
            }
            else if (lbl == "Guardar na garagem")
            {
                _pv.StoreActiveVehicle(_selectedSlot);
                ShowToast(sv.DisplayName + " GUARDADO NA GARAGEM!", 95, 230, 125);
                MechanicBackOrClose();
            }
            else if (lbl == "Definir vaga da safehouse aqui")
            {
                int refVeh = curVeh != 0 ? curVeh : _pv.ActiveHandle;
                if (refVeh != 0 && _pv.SaveHomeSpotFromVehicle(_selectedSlot, refVeh))
                    ShowToast("VAGA DA SAFEHOUSE SALVA!", 95, 230, 125);
                else
                    ShowToast("ENTRE NO CARRO NA VAGA DA SAFEHOUSE", 255, 195, 70);
            }
            else if (lbl == "Definir como principal (*)")
            {
                _pv.SetPrimarySlot(_selectedSlot);
                ShowToast(sv.DisplayName + " DEFINIDO COMO PRINCIPAL!", 95, 230, 125);
            }
            else if (lbl == "Salvar carro atual aqui" || lbl == "Substituir pelo carro atual")
            {
                if (curVeh == 0)
                {
                    ShowToast("ENTRE EM UM CARRO PRIMEIRO", 255, 195, 70);
                    return;
                }
                if (sv.Occupied && !ConfirmTwice("m_ovr_" + _selectedSlot, "CONFIRME PARA SUBSTITUIR " + sv.DisplayName))
                    return;

                uint mh = 0;
                Natives.GET_CAR_MODEL(curVeh, out mh);
                string nm = PersonalVehicleManager.ResolveVehicleDisplayName(mh);
                TunedVehicleState ts = _handling.GetOrCreate(curVeh);
                if (_pv.CaptureFromLiveVehicle(_selectedSlot, curVeh, nm, ts, true, false))
                {
                    ShowToast(nm + " SALVO NO SLOT " + (_selectedSlot + 1) + "!", 95, 230, 125);
                    MechanicBackOrClose();
                }
            }
            else if (lbl == "Remover dos pessoais")
            {
                if (!ConfirmTwice("m_del_" + _selectedSlot, "CONFIRME PARA REMOVER " + sv.DisplayName))
                    return;

                _pv.RemoveSlot(_selectedSlot);
                ShowToast("VEICULO REMOVIDO DOS PESSOAIS", 255, 195, 70);
                MechanicBackOrClose();
            }
        }

        private void ToggleNeonOnCurrentVehicle()
        {
            int veh = GetPlayerValidVehicle();
            if (veh == 0) return;

            TunedVehicleState st;
            if (_handling.TryGet(veh, out st) && st.NeonColorIndex > 0)
            {
                st.NeonEnabled = !st.NeonEnabled;
                ShowToast(st.NeonEnabled ? "NEON LIGADO" : "NEON DESLIGADO", 95, 215, 255);
            }
        }

        private void ScanExtras(int veh)
        {
            _availableExtras.Clear();
            _origExtras.Clear();
            for (int ex = 1; ex <= 9; ex++)
            {
                bool wasOn = Natives.IS_VEHICLE_EXTRA_TURNED_ON(veh, (uint)ex);
                if (wasOn)
                {
                    _availableExtras.Add(ex);
                    _origExtras[ex] = true;
                }
                else
                {
                    // Probe if turning extra on actually enables it on this model
                    Natives.TURN_OFF_VEHICLE_EXTRA(veh, ex, false);
                    bool nowOn = Natives.IS_VEHICLE_EXTRA_TURNED_ON(veh, (uint)ex);
                    Natives.TURN_OFF_VEHICLE_EXTRA(veh, ex, true);
                    if (nowOn)
                    {
                        _availableExtras.Add(ex);
                        _origExtras[ex] = false;
                    }
                }
            }
        }

        private void RestoreExtras()
        {
            for (int i = 0; i < _availableExtras.Count; i++)
            {
                int ex = _availableExtras[i];
                bool origOn;
                _origExtras.TryGetValue(ex, out origOn);
                Natives.TURN_OFF_VEHICLE_EXTRA(_garageVeh, ex, !origOn);
            }
        }

        private void ApplyPaintChannel(int channel, int colorIdx)
        {
            int c1 = _origC1, c2 = _origC2, c3 = _origC3, c4 = _origC4;
            if (channel == 0) c1 = colorIdx;
            else if (channel == 1) c2 = colorIdx;
            else if (channel == 2) c3 = colorIdx;
            else if (channel == 3) c4 = colorIdx;
            Natives.CHANGE_CAR_COLOUR(_garageVeh, c1, c2);
            Natives.SET_EXTRA_CAR_COLOURS(_garageVeh, c3, c4);
        }

        private int GetChannelColor(int channel)
        {
            if (channel == 0) return _origC1;
            if (channel == 1) return _origC2;
            if (channel == 2) return _origC3;
            return _origC4;
        }

        private void SetSavedChannelColor(int channel, int colorIdx)
        {
            if (channel == 0) _origC1 = colorIdx;
            else if (channel == 1) _origC2 = colorIdx;
            else if (channel == 2) _origC3 = colorIdx;
            else _origC4 = colorIdx;
        }

        private int ComputeRepairPrice()
        {
            uint bodyHp = 1000;
            Natives.GET_CAR_HEALTH(_garageVeh, out bodyHp);
            float engHp = Natives.GET_ENGINE_HEALTH(_garageVeh);
            float damage = Math.Max(0f, 1000f - bodyHp) + Math.Max(0f, 1000f - engHp) * 0.5f;
            if (damage < 25f) return 0;
            int cost = (int)(damage * 0.65f);
            if (cost < 150) cost = 150;
            if (cost > 2500) cost = 2500;
            return cost;
        }

        private string RepairPriceLabel()
        {
            int p = ComputeRepairPrice();
            return p <= 0 ? "PERFEITO" : PriceLabel(p);
        }

        private string PriceLabel(int price)
        {
            if (_cfg.FreeMode || price <= 0) return "GRATIS";
            return "$" + price.ToString("N0");
        }

        private int GetMoney()
        {
            uint m = 0;
            Natives.STORE_SCORE(_playerIndex, out m);
            return unchecked((int)m);
        }

        private void AddMoney(int delta)
        {
            Natives.ADD_SCORE(_playerIndex, delta);
        }

        private bool TryPay(int price)
        {
            if (_cfg.FreeMode || price <= 0) return true;
            if (GetMoney() < price)
            {
                ShowToast("DINHEIRO INSUFICIENTE", 255, 85, 75);
                return false;
            }
            AddMoney(-price);
            return true;
        }

        private void ShowToast(string msg, int r, int g, int b)
        {
            _toastText = msg;
            _toastR = r;
            _toastG = g;
            _toastB = b;
            _toastUntilTick = Environment.TickCount + 2600;
        }

        private void StopWashFx()
        {
            if (_washFxHandle != -1)
            {
                try { Natives.STOP_PTFX(_washFxHandle); } catch { }
                _washFxHandle = -1;
            }
        }

        private int GetPlayerValidVehicle()
        {
            if (!Natives.IS_CHAR_IN_ANY_CAR(_playerPed))
                return 0;

            int veh = 0;
            Natives.GET_CAR_CHAR_IS_USING(_playerPed, out veh);
            if (veh == 0 || !Natives.DOES_VEHICLE_EXIST(veh) || Natives.IS_CAR_DEAD(veh))
                return 0;

            int driver = 0;
            Natives.GET_DRIVER_OF_CAR(veh, out driver);
            if (driver != _playerPed)
                return 0;

            uint model = 0;
            Natives.GET_CAR_MODEL(veh, out model);
            if (!Natives.IS_THIS_MODEL_A_CAR(model))
                return 0;

            return veh;
        }

        private GarageLocation FindNearbyGarage(int veh, float maxDist)
        {
            float vx, vy, vz;
            Natives.GET_CAR_COORDINATES(veh, out vx, out vy, out vz);
            for (int i = 0; i < _garages.Count; i++)
            {
                GarageLocation g = _garages[i];
                float dx = vx - g.EnterX;
                float dy = vy - g.EnterY;
                float dz = vz - g.EnterZ;
                if (dx * dx + dy * dy + dz * dz <= maxDist * maxDist)
                    return g;
            }
            return null;
        }

        private void EnsureBlips()
        {
            for (int i = 0; i < _garages.Count; i++)
            {
                GarageLocation g = _garages[i];
                if (g.Blip != 0 && Natives.DOES_BLIP_EXIST(g.Blip))
                    continue;

                int blip = 0;
                Natives.ADD_BLIP_FOR_COORD(g.EnterX, g.EnterY, g.EnterZ, out blip);
                if (blip != 0)
                {
                    Natives.CHANGE_BLIP_SPRITE(blip, 56); // Pay'n'Spray / Customs wrench icon
                    Natives.CHANGE_BLIP_COLOUR(blip, 5);  // Yellow
                    Natives.CHANGE_BLIP_DISPLAY(blip, 2); // Show on both radar and map
                    Natives.CHANGE_BLIP_SCALE(blip, 1.0f);
                    Natives.SET_BLIP_AS_SHORT_RANGE(blip, false); // Always visible across entire map
                    Natives.CHANGE_BLIP_NAME_FROM_ASCII(blip, g.Name);
                    g.Blip = blip;
                }
            }
            _blipsCreated = true;
        }

        private void RemoveBlips()
        {
            for (int i = 0; i < _garages.Count; i++)
            {
                if (_garages[i].Blip != 0 && Natives.DOES_BLIP_EXIST(_garages[i].Blip))
                {
                    Natives.REMOVE_BLIP(_garages[i].Blip);
                    _garages[i].Blip = 0;
                }
            }
            _blipsCreated = false;
        }

        private static int ToVk(Keys k)
        {
            return (int)k;
        }

        private static int ClampInt(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static float ClampFloat(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private void PollCustomPhoneDial()
        {
            if (!_cfg.PersonalVehiclesEnabled || string.IsNullOrEmpty(_targetPhoneDigits))
                return;

            try
            {
                IVPhoneInfo phone = IVPhoneInfo.ThePhoneInfo;
                if (phone == null)
                    return;

                string raw = phone.CurrentNumberInput;
                string digits = ExtractDigits(raw);
                bool calling = (phone._f1B0 == 1 || phone._f1F8 == 1 || phone._f1B8 == 56);

                if (digits == _targetPhoneDigits)
                {
                    string dbgKey = digits + "|" + phone.State + "|" + phone._f1B0 + "|" + phone._f1B8 + "|" + phone._f1F8;
                    if (dbgKey != _lastPhoneDebugKey)
                    {
                        _lastPhoneDebugKey = dbgKey;
                        LogInfo("PhoneMatch raw='" + (raw ?? "") + "' state=" + phone.State + " f1B0=" + phone._f1B0 + " f1B8=" + phone._f1B8 + " f1F8=" + phone._f1F8);
                    }

                    if (calling && !_phoneCallWasActive)
                    {
                        _phoneCallWasActive = true;
                        OnMechanicPhoneDialed();
                    }
                    else if (!calling)
                    {
                        _phoneCallWasActive = false;
                    }
                }
                else
                {
                    _phoneCallWasActive = false;
                }
            }
            catch
            {
            }
        }

        private static string ExtractDigits(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            char[] buf = new char[s.Length];
            int n = 0;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c >= '0' && c <= '9')
                    buf[n++] = c;
            }
            return n == 0 ? "" : new string(buf, 0, n);
        }

        private void LogInfo(string msg)
        {
            try
            {
                string dir = Path.GetDirectoryName(_logPath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);
                string line = DateTime.UtcNow.ToString("o") + " [INFO] " + msg + Environment.NewLine;
                File.AppendAllText(_logPath, line);
            }
            catch
            {
            }
        }

        private void LogError(string where, Exception ex)
        {
            if (_errorLogged) return;
            _errorLogged = true;
            try
            {
                string line = DateTime.UtcNow.ToString("o") + " [" + where + "] " + ex.ToString() + Environment.NewLine;
                File.AppendAllText(_logPath, line);
            }
            catch
            {
            }
        }
    }
}
