using ACE.Server.Entity;
using ACE.Server.WorldObjects;
using ACE.Shared.Mods;
using System.IO;

namespace CustomAetheria;

[HarmonyPatch]
public class PatchClass(BasicMod mod, string settingsName = "Settings.json") : BasicPatch<Settings>(mod, settingsName)
{
    // Auto reload WCIDs when found
    static TxtFileWatcher _contentWatcher;

    // Store our custom WCIDs
    static Dictionary<uint, MyCustomAetheria> CustomAetheriaWCIDs = new Dictionary<uint, MyCustomAetheria>(); 

    // Mod dir as defined by our settings
    static string ModDir => ModManager.GetModContainerByName("CustomAetheria").FolderPath;

    public override Task OnWorldOpen()
    {
        Settings = SettingsContainer.Settings;

        if (Settings.WatchContent)
        {
            _contentWatcher = new(ModDir);
            ModManager.Log($"CustomAetheria: Watching for weenie changes in:{ModDir}");
        }

        ReloadAetheria();

        return base.OnWorldOpen();
    }

    public override void Stop()
    {
        _contentWatcher?.Dispose();

        base.Stop();
    }

    #region Patches
    /// <summary>
    /// Aetheria.IsAetheria. Check against our custom list first. If we find one, great, it's Aetheria! Otherwise, pass back to original function
    /// </summary>
    /// <param name="reader"></param>
    /// <param name="__instance"></param>
    /// 
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Aetheria), nameof(Aetheria.IsAetheria), new Type[] { typeof(uint) })]
    public static bool PreIsAetheria(uint wcid, ref Aetheria __instance, ref bool __result)
    {
        // Check if our WCID is in our Custom list
        if (CustomAetheriaWCIDs.ContainsKey(wcid))
        {
            // ModManager.Log($"CustomAetheria: {wcid} is an Aetheria! Congratulations.");
            __result = true;

            // Return false to override original function
            return false;
        }

        // Return true to execute original
        return true;
    }

    /// <summary>
    /// Check to see if we need to override the default proc rate with our own
    /// </summary>
    /// <param name="aetheria"></param>
    /// <param name="wielder"></param>
    /// <param name="__instance"></param>
    /// <param name="__result"></param>
    /// <returns></returns>
    [HarmonyPrefix]
    [HarmonyPatch(typeof(Aetheria), nameof(Aetheria.CalcProcRate), new Type[] { typeof(WorldObject), typeof(Creature) })]
    public static bool PreCalcProcRate(WorldObject aetheria, Creature wielder, ref Aetheria __instance, ref float __result)
    {
        // Check if are tracking this as a CustomAetheria
        if (CustomAetheriaWCIDs.ContainsKey(aetheria.WeenieClassId))
        {
            var myAetheria = CustomAetheriaWCIDs[aetheria.WeenieClassId];

            // if we have no custom ProcRate, let the original function do the calculation
            if (myAetheria.ProcRate == null)
                return true;

            float procRate;
            if (myAetheria.IsStatic)
                procRate = (float)myAetheria.ProcRate;
            else
                procRate = (aetheria.ItemLevel ?? 0) * (float)myAetheria.ProcRate;


            // The following is copied from ACE.Server/Entity/Aetheria.cs
            if (wielder is Player player)
            {
                // +0.1% per luminance aug?
                var augBonus = player.LumAugSurgeChanceRating * 0.001f;
                procRate += augBonus;
            }

            // The proc rates depend on the attack type. Magic is best, then missile is slightly lower, then Melee is slightly lower than missile.
            switch (wielder.CombatMode)
            {
                case CombatMode.Magic:
                    procRate *= 2.0f;
                    break;

                case CombatMode.Missile:
                    procRate *= 1.5f;
                    break;
            }

            __result = procRate;
            return false; // Skips the original function and use __result as the result
        }

        //Return true to execute original
        return true;
    }

    #endregion


    /// <summary>
    /// Forces a reload of our Aetheria.txt file
    /// </summary>
    /// <param name="session"></param>
    /// <param name="parameters"></param>
    [CommandHandler("reload-aetheria-weenies", AccessLevel.Admin, CommandHandlerFlag.None, 0, "Forces a reload of the `aetheria.txt` file.")]
    public static void HandleReloadAetheriaWeenies(Session session, params string[] parameters)
    {
        ReloadAetheria();
    }


    public static void ReloadAetheria()
    {
        CustomAetheriaWCIDs.Clear();
        string path = Path.Combine(ModDir, "aetheria.txt");

        if (!File.Exists(path))
        {
            ModManager.Log($"CustomAetheria: Could not find file: `{path}`.", ModManager.LogLevel.Error);
            return;
        }

        foreach (var rawLine in File.ReadLines(path))
        {
            if (string.IsNullOrWhiteSpace(rawLine))
                continue;

            string line = rawLine.Trim();

            // Skip comments and blank lines
            if (line.StartsWith("#") || line == "")
                continue;

            var myAetheria = ParseLine(line);
            if (myAetheria.IsValid)
            {
                CustomAetheriaWCIDs.Add((uint)myAetheria.WCID, myAetheria);
            }
        }

        ModManager.Log($"CustomAetheria: Loaded Aetheria from `aetheria.txt`. Found {CustomAetheriaWCIDs.Count} WCIDs.");
    }

    public class MyCustomAetheria
    {
        public bool IsValid { get; set; }
        public uint? WCID { get; set; }
        public float? ProcRate { get; set; }
        public bool IsStatic { get; set; }
    }

    public static MyCustomAetheria ParseLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
            return new MyCustomAetheria { IsValid = false };

        string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var result = new MyCustomAetheria();

        // 1. First value: integer required
        if (parts.Length < 1 || !uint.TryParse(parts[0], out uint uintVal))
            return new MyCustomAetheria { IsValid = false };

        result.WCID = uintVal;

        // 2. Second value: optional float
        if (parts.Length >= 2)
        {
            if (!float.TryParse(parts[1], out float floatVal))
            {
                ModManager.Log($"CustomAetheria: Not a valid float ({parts[1]}) for proc rate for WCID {result.WCID}.", ModManager.LogLevel.Warn);
                return new MyCustomAetheria { IsValid = false };
            }

            result.ProcRate = floatVal;
        }

        // 3. Third value: optional "static"
        if (parts.Length >= 3)
        {
            result.IsStatic = string.Equals(parts[2], "static", StringComparison.OrdinalIgnoreCase);
        }

        result.IsValid = true;
        return result;
    }
}
