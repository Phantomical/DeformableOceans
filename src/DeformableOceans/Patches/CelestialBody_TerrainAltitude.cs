using System.Runtime.CompilerServices;
using HarmonyLib;
using UnityEngine;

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
        __result = TerrainAltitude(__instance, latitude, longitude, allowNegative);
        return false;
    }

    static double TerrainAltitude(
        CelestialBody body,
        double latitude,
        double longitude,
        bool allowNegative
    )
    {
        if (body.pqsController.IsNullOrDestroyed())
            return 0.0;

        Vector3d radial = body.GetRelSurfaceNVector(latitude, longitude);

        double radius = body.pqsController.GetSurfaceHeight(radial);
        if (body.ocean && !allowNegative)
        {
            double oceanRadius = OceanUtil.GetSurfaceHeight(body, radial);
            if (radius <= oceanRadius)
                radius = oceanRadius;
        }

        return radius - body.pqsController.radius;
    }
}
