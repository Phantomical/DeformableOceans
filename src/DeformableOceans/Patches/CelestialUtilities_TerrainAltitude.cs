using System.Runtime.CompilerServices;
using FinePrint.Utilities;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony prefix on <see cref="CelestialUtilities.TerrainAltitude"/> that replaces the
/// <c>altitude &lt; 0</c> ocean clamp with the actual ocean surface height.
/// </summary>
[HarmonyPatch(typeof(CelestialUtilities), nameof(CelestialUtilities.TerrainAltitude))]
static class CelestialUtilities_TerrainAltitude
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    static bool Prefix(
        CelestialBody body,
        double latitude,
        double longitude,
        bool underwater,
        out double __result
    )
    {
        __result = OceanUtil.TerrainAltitude(body, latitude, longitude, underwater, out _);
        return false;
    }
}
