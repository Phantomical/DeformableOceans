using System.Runtime.CompilerServices;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony prefix on <see cref="CelestialBody.TerrainAltitude"/> that replaces the
/// <c>altitude &lt; 0</c> ocean clamp with the actual ocean surface height.
/// </summary>
[HarmonyPatch(typeof(CelestialBody), nameof(CelestialBody.TerrainAltitude))]
static class CelestialBody_TerrainAltitude
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool Prefix(
        CelestialBody __instance,
        double latitude,
        double longitude,
        bool allowNegative,
        out double __result
    )
    {
        __result = OceanUtil.TerrainAltitude(__instance, latitude, longitude, allowNegative, out _);
        return false;
    }
}
