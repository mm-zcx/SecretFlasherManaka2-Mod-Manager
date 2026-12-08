using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;

namespace Sfm2HelloMod
{
    // Fixture C: a plugin with a SOFT dependency on fixture A (com.example.hello).
    // A soft dependency does not have to be declared in mod.json "depends" (the launcher does not
    // force it), but the GUID string still sits in the DLL's attribute blob as plain UTF-8, so the
    // Python byte scan emits W_PLUGIN_HARD_DEP_HEURISTIC for it (case valid/warn-plugin-hard-dep-heuristic).
    [BepInPlugin(Guid, Name, Version)]
    // The game's own BepInEx.Core 6.0.0.0 has no (guid, version, flags) constructor (only (guid, flags) and
    // (guid, minimumVersion)) and the Flags setter is not public, so a soft dependency carries no version floor:
    [BepInDependency("com.example.hello", BepInDependency.DependencyFlags.SoftDependency)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "com.example.depends-soft";
        public const string Name = "SFM2 Depends Soft";
        public const string Version = "1.0.0";

        public override void Load()
        {
            Log.LogInfo($"{Name} {Version} loaded");
        }
    }
}
