using System.Runtime.CompilerServices;
using FinePrint.Utilities;
using HarmonyLib;
using UnityEngine;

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
        __result = TerrainAltitude(body, latitude, longitude, underwater);
        return false;
    }

    static double TerrainAltitude(
        CelestialBody body,
        double latitude,
        double longitude,
        bool underwater
    )
    {
        if (body.pqsController.IsNullOrDestroyed())
            return 0.0;

        Vector3d radial =
            QuaternionD.AngleAxis(longitude, Vector3d.down)
            * QuaternionD.AngleAxis(latitude, Vector3d.forward)
            * Vector3d.right;

        double radius = body.pqsController.GetSurfaceHeight(radial);
        if (body.ocean && !underwater)
        {
            double oceanRadius = OceanUtil.GetSurfaceHeight(body, radial);
            if (radius <= oceanRadius)
                radius = oceanRadius;
        }

        return radius - body.pqsController.radius;
    }
}
