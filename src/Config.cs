using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace LibertyCityCustomsPlus
{
    public class Config
    {
        public bool FreeMode = true;

        // Prices
        public int PricePaint = 800;
        public int PriceExtra = 2500;
        public int PriceBulletproofTires = 15000;
        public int PriceBulletproofBody = 30000;
        public int PriceNitro = 40000;
        public int PriceWash = 100;
        public int PriceNeon = 5000;

        public int[] HandlingPrices = new int[] { 0, 5000, 10000, 18000 };
        public int[] TurboPrices = new int[] { 0, 8000, 16000, 28000 };
        public int[] SuspensionPrices = new int[] { 0, 3500, 5500, 4500, 4500 };

        // Handling multipliers (index 1..3) - balanced grip, strong brakes, planted feel
        public HandlingMultipliers[] HandlingTiers = new HandlingMultipliers[]
        {
            new HandlingMultipliers(1.0f, 1.0f, 1.0f, 1.0f, 1.0f),
            new HandlingMultipliers(1.12f, 1.30f, 1.06f, 1.12f, 1.12f),
            new HandlingMultipliers(1.24f, 1.55f, 1.12f, 1.24f, 1.24f),
            new HandlingMultipliers(1.36f, 1.85f, 1.20f, 1.36f, 1.38f)
        };

        // Turbo multipliers (index 1..3) - punchy but controllable with matching traction
        public TurboMultipliers[] TurboTiers = new TurboMultipliers[]
        {
            new TurboMultipliers(1.0f, 1.0f, 1.0f),
            new TurboMultipliers(1.15f, 1.15f, 1.06f),
            new TurboMultipliers(1.30f, 1.28f, 1.12f),
            new TurboMultipliers(1.48f, 1.42f, 1.18f)
        };

        // Suspension presets: 0=Original, 1=Rebaixada, 2=Slam, 3=Esportiva, 4=Off-Road
        public SuspensionPreset[] SuspensionPresets = new SuspensionPreset[]
        {
            new SuspensionPreset("Original", 0.0f, 1.0f, 1.0f, 1.0f),
            new SuspensionPreset("Rebaixada (Street)", -0.075f, 1.08f, 1.20f, 1.20f),
            new SuspensionPreset("Muito Baixa (Slam)", -0.135f, 1.12f, 1.32f, 1.32f),
            new SuspensionPreset("Esportiva (Rigida)", -0.055f, 1.28f, 1.42f, 1.42f),
            new SuspensionPreset("Alta (Off-Road)", 0.135f, 1.08f, 1.12f, 1.12f)
        };

        // Nitro
        public float NitroPowerMultiplier = 1.0f;
        public float NitroDurationSeconds = 5.0f;
        public float NitroRechargeSeconds = 12.0f;
        public bool NitroUseCustomParticles = false;
        public bool NitroShowHud = true;

        // Garage Lighting
        public bool GarageLightEnabled = true;
        public float GarageLightOffsetX = 0.0f;
        public float GarageLightOffsetY = 0.0f;
        public float GarageLightOffsetZ = 3.6f;
        public float GarageLightRange = 9.0f;
        public float GarageLightIntensity = 3.5f;
        public int GarageLightR = 255;
        public int GarageLightG = 248;
        public int GarageLightB = 232;

        // Camera
        public float CameraSensitivity = 1.0f;
        public float CameraZoomSpeed = 0.45f;

        // Controls
        public Keys KeyEnter = Keys.E;
        public Keys KeyUp = Keys.W;
        public Keys KeyDown = Keys.S;
        public Keys KeyLeft = Keys.A;
        public Keys KeyRight = Keys.D;
        public Keys KeyConfirm = Keys.E;
        public Keys KeyBack = Keys.Q;
        public Keys KeyNitro = Keys.LShiftKey;
        public Keys KeyNeonToggle = Keys.N;

        // Controller buttons (LS = L3, RS = R3, X, Y, LB, RB)
        public string PadNitroButton = "LS";
        public string PadNeonButton = "RS";

        public bool AllowMouseOrbit = true;
        public bool ShowAllFourGarages = true;

        // Personal Vehicles (v2.0)
        public bool PersonalVehiclesEnabled = true;
        public bool AutoSpawnAtSafehouse = true;
        public string MechanicPhoneNumber = "5225550199";
        public Keys MechanicKey = Keys.F6;
        public int PriceDelivery = 0;
        public int PriceInsurance = 500;

        private string _path;

        public void Load(string path)
        {
            _path = path;
            if (!File.Exists(path))
                return;

            string section = "";
            string[] lines = File.ReadAllLines(path);
            for (int i = 0; i < lines.Length; i++)
            {
                string line = lines[i].Trim();
                if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#"))
                    continue;

                if (line.StartsWith("[") && line.EndsWith("]"))
                {
                    section = line.Substring(1, line.Length - 2).Trim();
                    continue;
                }

                int eq = line.IndexOf('=');
                if (eq <= 0)
                    continue;

                string key = line.Substring(0, eq).Trim();
                string val = line.Substring(eq + 1).Trim();
                int semi = val.IndexOf(';');
                if (semi >= 0)
                    val = val.Substring(0, semi).Trim();

                ApplyValue(section, key, val);
            }
        }

        private void ApplyValue(string section, string key, string val)
        {
            string s = section.ToLowerInvariant();
            string k = key.ToLowerInvariant();

            if (s == "general")
            {
                if (k == "freemode") FreeMode = ParseBool(val, FreeMode);
            }
            else if (s == "prices")
            {
                if (k == "paint") PricePaint = ClampInt(ParseInt(val, PricePaint), 0, 1000000);
                else if (k == "vehicleextra") PriceExtra = ClampInt(ParseInt(val, PriceExtra), 0, 1000000);
                else if (k == "bulletprooftires") PriceBulletproofTires = ClampInt(ParseInt(val, PriceBulletproofTires), 0, 1000000);
                else if (k == "bulletproofbody") PriceBulletproofBody = ClampInt(ParseInt(val, PriceBulletproofBody), 0, 1000000);
                else if (k == "nitrousoxide" || k == "nitro") PriceNitro = ClampInt(ParseInt(val, PriceNitro), 0, 1000000);
                else if (k == "wash") PriceWash = ClampInt(ParseInt(val, PriceWash), 0, 1000000);
                else if (k == "neon") PriceNeon = ClampInt(ParseInt(val, PriceNeon), 0, 1000000);
                else if (k == "handling1") HandlingPrices[1] = ClampInt(ParseInt(val, HandlingPrices[1]), 0, 1000000);
                else if (k == "handling2") HandlingPrices[2] = ClampInt(ParseInt(val, HandlingPrices[2]), 0, 1000000);
                else if (k == "handling3") HandlingPrices[3] = ClampInt(ParseInt(val, HandlingPrices[3]), 0, 1000000);
                else if (k == "turbo1") TurboPrices[1] = ClampInt(ParseInt(val, TurboPrices[1]), 0, 1000000);
                else if (k == "turbo2") TurboPrices[2] = ClampInt(ParseInt(val, TurboPrices[2]), 0, 1000000);
                else if (k == "turbo3") TurboPrices[3] = ClampInt(ParseInt(val, TurboPrices[3]), 0, 1000000);
                else if (k == "suspensionlower") SuspensionPrices[1] = ClampInt(ParseInt(val, SuspensionPrices[1]), 0, 1000000);
                else if (k == "suspensionslam") SuspensionPrices[2] = ClampInt(ParseInt(val, SuspensionPrices[2]), 0, 1000000);
                else if (k == "suspensionsport") SuspensionPrices[3] = ClampInt(ParseInt(val, SuspensionPrices[3]), 0, 1000000);
                else if (k == "suspensionoffroad") SuspensionPrices[4] = ClampInt(ParseInt(val, SuspensionPrices[4]), 0, 1000000);
            }
            else if (s == "nitro")
            {
                if (k == "powermultiplier") NitroPowerMultiplier = ClampFloat(ParseFloat(val, NitroPowerMultiplier), 0.25f, 3.0f);
                else if (k == "durationseconds") NitroDurationSeconds = ClampFloat(ParseFloat(val, NitroDurationSeconds), 1.5f, 15.0f);
                else if (k == "rechargeseconds") NitroRechargeSeconds = ClampFloat(ParseFloat(val, NitroRechargeSeconds), 3.0f, 60.0f);
                else if (k == "usecustomparticles") NitroUseCustomParticles = ParseBool(val, NitroUseCustomParticles);
                else if (k == "showhud") NitroShowHud = ParseBool(val, NitroShowHud);
            }
            else if (s == "handling1" || s == "handling2" || s == "handling3")
            {
                int tier = int.Parse(s.Substring(8), CultureInfo.InvariantCulture);
                HandlingMultipliers m = HandlingTiers[tier];
                if (k == "gripmultiplier") m.Grip = ClampFloat(ParseFloat(val, m.Grip), 0.5f, 2.5f);
                else if (k == "brakemultiplier") m.Brake = ClampFloat(ParseFloat(val, m.Brake), 0.5f, 3.0f);
                else if (k == "springmultiplier") m.Spring = ClampFloat(ParseFloat(val, m.Spring), 0.5f, 2.5f);
                else if (k == "compressionmultiplier") m.Compression = ClampFloat(ParseFloat(val, m.Compression), 0.5f, 2.5f);
                else if (k == "reboundmultiplier") m.Rebound = ClampFloat(ParseFloat(val, m.Rebound), 0.5f, 2.5f);
            }
            else if (s == "turbo1" || s == "turbo2" || s == "turbo3")
            {
                int tier = int.Parse(s.Substring(5), CultureInfo.InvariantCulture);
                TurboMultipliers m = TurboTiers[tier];
                if (k == "driveforcemultiplier") m.DriveForce = ClampFloat(ParseFloat(val, m.DriveForce), 1.0f, 2.5f);
                else if (k == "inertiamultiplier") m.DriveInertia = ClampFloat(ParseFloat(val, m.DriveInertia), 1.0f, 2.5f);
                else if (k == "topspeedmultiplier") m.TopSpeed = ClampFloat(ParseFloat(val, m.TopSpeed), 1.0f, 1.8f);
            }
            else if (s == "garagelighting")
            {
                if (k == "enabled") GarageLightEnabled = ParseBool(val, GarageLightEnabled);
                else if (k == "offsetx") GarageLightOffsetX = ClampFloat(ParseFloat(val, GarageLightOffsetX), -10f, 10f);
                else if (k == "offsety") GarageLightOffsetY = ClampFloat(ParseFloat(val, GarageLightOffsetY), -10f, 10f);
                else if (k == "offsetz") GarageLightOffsetZ = ClampFloat(ParseFloat(val, GarageLightOffsetZ), 0.5f, 10f);
                else if (k == "range") GarageLightRange = ClampFloat(ParseFloat(val, GarageLightRange), 1f, 30f);
                else if (k == "intensity") GarageLightIntensity = ClampFloat(ParseFloat(val, GarageLightIntensity), 0.1f, 15f);
                else if (k == "r") GarageLightR = ClampInt(ParseInt(val, GarageLightR), 0, 255);
                else if (k == "g") GarageLightG = ClampInt(ParseInt(val, GarageLightG), 0, 255);
                else if (k == "b") GarageLightB = ClampInt(ParseInt(val, GarageLightB), 0, 255);
            }
            else if (s == "camera")
            {
                if (k == "sensitivity") CameraSensitivity = ClampFloat(ParseFloat(val, CameraSensitivity), 0.2f, 4.0f);
                else if (k == "zoomspeed") CameraZoomSpeed = ClampFloat(ParseFloat(val, CameraZoomSpeed), 0.1f, 2.0f);
                else if (k == "allowmouseorbit") AllowMouseOrbit = ParseBool(val, AllowMouseOrbit);
            }
            else if (s == "controls")
            {
                if (k == "enter") KeyEnter = ParseKey(val, KeyEnter);
                else if (k == "up") KeyUp = ParseKey(val, KeyUp);
                else if (k == "down") KeyDown = ParseKey(val, KeyDown);
                else if (k == "left") KeyLeft = ParseKey(val, KeyLeft);
                else if (k == "right") KeyRight = ParseKey(val, KeyRight);
                else if (k == "confirm") KeyConfirm = ParseKey(val, KeyConfirm);
                else if (k == "back") KeyBack = ParseKey(val, KeyBack);
                else if (k == "nitro") KeyNitro = ParseKey(val, KeyNitro);
                else if (k == "neontoggle") KeyNeonToggle = ParseKey(val, KeyNeonToggle);
                else if (k == "padnitro") PadNitroButton = val.ToUpperInvariant();
                else if (k == "padneon") PadNeonButton = val.ToUpperInvariant();
            }
            else if (s == "garages")
            {
                if (k == "showallfour") ShowAllFourGarages = ParseBool(val, ShowAllFourGarages);
            }
            else if (s == "personalvehicles")
            {
                if (k == "enabled") PersonalVehiclesEnabled = ParseBool(val, PersonalVehiclesEnabled);
                else if (k == "autospawnatsafehouse") AutoSpawnAtSafehouse = ParseBool(val, AutoSpawnAtSafehouse);
                else if (k == "mechanicphonenumber") MechanicPhoneNumber = val.Replace("-", "").Trim();
                else if (k == "mechanickey") MechanicKey = ParseKey(val, MechanicKey);
                else if (k == "deliveryfee") PriceDelivery = ClampInt(ParseInt(val, PriceDelivery), 0, 100000);
                else if (k == "insurancefee") PriceInsurance = ClampInt(ParseInt(val, PriceInsurance), 0, 100000);
            }
        }

        public void SaveGarageLighting()
        {
            if (string.IsNullOrEmpty(_path) || !File.Exists(_path))
                return;

            try
            {
                List<string> lines = new List<string>(File.ReadAllLines(_path));
                SetIniValue(lines, "GarageLighting", "Enabled", GarageLightEnabled ? "true" : "false");
                SetIniValue(lines, "GarageLighting", "Intensity", GarageLightIntensity.ToString("0.00", CultureInfo.InvariantCulture));
                SetIniValue(lines, "GarageLighting", "Range", GarageLightRange.ToString("0.00", CultureInfo.InvariantCulture));
                SetIniValue(lines, "GarageLighting", "R", GarageLightR.ToString(CultureInfo.InvariantCulture));
                SetIniValue(lines, "GarageLighting", "G", GarageLightG.ToString(CultureInfo.InvariantCulture));
                SetIniValue(lines, "GarageLighting", "B", GarageLightB.ToString(CultureInfo.InvariantCulture));
                File.WriteAllLines(_path, lines.ToArray());
            }
            catch
            {
            }
        }

        private static void SetIniValue(List<string> lines, string section, string key, string value)
        {
            bool inSec = false;
            int secEnd = -1;
            for (int i = 0; i < lines.Count; i++)
            {
                string t = lines[i].Trim();
                if (t.StartsWith("[") && t.EndsWith("]"))
                {
                    if (inSec)
                    {
                        secEnd = i;
                        break;
                    }
                    inSec = t.Substring(1, t.Length - 2).Trim().Equals(section, StringComparison.OrdinalIgnoreCase);
                }
                else if (inSec)
                {
                    int eq = t.IndexOf('=');
                    if (eq > 0 && t.Substring(0, eq).Trim().Equals(key, StringComparison.OrdinalIgnoreCase))
                    {
                        lines[i] = key + "=" + value;
                        return;
                    }
                }
            }
            if (inSec)
            {
                if (secEnd < 0) lines.Add(key + "=" + value);
                else lines.Insert(secEnd, key + "=" + value);
            }
            else
            {
                lines.Add("");
                lines.Add("[" + section + "]");
                lines.Add(key + "=" + value);
            }
        }

        private static int ParseInt(string s, int def)
        {
            int v;
            return int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out v) ? v : def;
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

        private static Keys ParseKey(string s, Keys def)
        {
            try
            {
                return (Keys)Enum.Parse(typeof(Keys), s, true);
            }
            catch
            {
                return def;
            }
        }

        private static int ClampInt(int v, int min, int max)
        {
            return v < min ? min : (v > max ? max : v);
        }

        private static float ClampFloat(float v, float min, float max)
        {
            return v < min ? min : (v > max ? max : v);
        }
    }

    public class HandlingMultipliers
    {
        public float Grip;
        public float Brake;
        public float Spring;
        public float Compression;
        public float Rebound;

        public HandlingMultipliers(float grip, float brake, float spring, float comp, float rebound)
        {
            Grip = grip;
            Brake = brake;
            Spring = spring;
            Compression = comp;
            Rebound = rebound;
        }
    }

    public class TurboMultipliers
    {
        public float DriveForce;
        public float DriveInertia;
        public float TopSpeed;

        public TurboMultipliers(float driveForce, float driveInertia, float topSpeed)
        {
            DriveForce = driveForce;
            DriveInertia = driveInertia;
            TopSpeed = topSpeed;
        }
    }

    public class SuspensionPreset
    {
        public string Name;
        public float RaiseDelta;
        public float SpringMult;
        public float CompMult;
        public float ReboundMult;

        public SuspensionPreset(string name, float raiseDelta, float springMult, float compMult, float reboundMult)
        {
            Name = name;
            RaiseDelta = raiseDelta;
            SpringMult = springMult;
            CompMult = compMult;
            ReboundMult = reboundMult;
        }
    }
}
