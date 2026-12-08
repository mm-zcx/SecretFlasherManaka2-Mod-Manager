using BepInEx;
using BepInEx.Logging;
using BepInEx.Unity.IL2CPP;
using Il2CppInterop.Runtime.Injection;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Sfm2HelloMod
{
    // Reference plugin: proves that a plugin built against the installed game's own
    // BepInEx 6 + interop assemblies loads, injects a component and runs in the scene.
    [BepInPlugin(Guid, Name, Version)]
    public class Plugin : BasePlugin
    {
        public const string Guid = "mm-zcx.sfm2-hellomod";
        public const string Name = "SFM2 Hello Mod";
        public const string Version = "0.1.0";

        public override void Load()
        {
            try
            {
                HelloBehaviour.Log = Log;
                ClassInjector.RegisterTypeInIl2Cpp<HelloBehaviour>();
                AddComponent<HelloBehaviour>();
                Log.LogInfo($"{Name} {Version} loaded: Unity {Application.unityVersion}, open scenes: {SceneManager.sceneCount}");
            }
            catch (System.Exception e)
            {
                Log.LogError($"{Name} failed to start: {e}");
            }
        }
    }

    public class HelloBehaviour : MonoBehaviour
    {
        internal static ManualLogSource Log;

        private void Start()
        {
            var scene = SceneManager.GetActiveScene();
            Log.LogInfo($"{Plugin.Name} is running in scene '{scene.name}'");
        }
    }
}
