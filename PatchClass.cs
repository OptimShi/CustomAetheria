using ACE.Server.Entity;
using ACE.Shared.Mods;

namespace CustomAetheria;

[HarmonyPatch]
public class PatchClass(BasicMod mod, string settingsName = "Settings.json") : BasicPatch<Settings>(mod, settingsName)
{
    // Auto reload WCIDs when found
    static TxtFileWatcher _contentWatcher;

    // Store our custom WCIDs
    static List<uint> CustomAetheriaWCIDs = new List<uint>(); 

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
        if (CustomAetheriaWCIDs.Contains(wcid))
        {
            ModManager.Log($"CustomAetheria: {wcid} is an Aetheria! Congratulations.");
            __result = true;

            // Return false to override original function
            return false;
        }

        // Return true to execute original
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

            // Skip comment lines
            if (line.StartsWith("#"))
                continue;

            // Try to parse a uint
            if (uint.TryParse(line, out uint value))
                CustomAetheriaWCIDs.Add(value);
        }

        var count = CustomAetheriaWCIDs.Count;
        ModManager.Log($"CustomAetheria: Loaded Aetheria from `aetheria.txt`. Found {count} WCIDs.");
    }
}
