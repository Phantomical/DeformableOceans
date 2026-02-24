using HarmonyLib;
using UnityEngine;

namespace DeformableOceans;

[KSPAddon(KSPAddon.Startup.Instantly, once: true)]
public class Loader : MonoBehaviour
{
    public void Awake()
    {
        var harmony = new Harmony("DeformableOceans");
        harmony.PatchAll();
    }

    public void OnStart()
    {
        // Disable all collisions between the water layer and everything else.
        for (int i = 0; i < 32; ++i)
            Physics.IgnoreLayerCollision(OceanUtil.WaterLayer, i, true);
    }
}
