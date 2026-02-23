using HarmonyLib;
using UnityEngine;

namespace DeformableOceans;

[KSPAddon(KSPAddon.Startup.Instantly, once: true)]
public class HarmonyPatcher : MonoBehaviour
{
    public void Awake()
    {
        var harmony = new Harmony("DeformableOceans");
        harmony.PatchAll();
    }
}
