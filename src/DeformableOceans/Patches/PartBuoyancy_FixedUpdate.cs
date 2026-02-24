using HarmonyLib;
using UnityEngine;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony prefix on <see cref="PartBuoyancy.FixedUpdate"/> that skips the stock buoyancy
/// integrator for parts whose vessel is safely above the maximum ocean radius.
///
/// Uses the same per-vessel caching strategy as KSPCommunityFixes OnDemandPartBuoyancy.
/// </summary>
[HarmonyPatch(typeof(PartBuoyancy), nameof(PartBuoyancy.FixedUpdate))]
static class PartBuoyancy_FixedUpdate
{
    private const double CutoffThresholdSquared = 10.0 * 10.0;

    private static Vessel lastVessel;
    private static bool lastVesselIsCloseToOcean;
    private static float lastFixedTime;

    static bool Prefix(PartBuoyancy __instance, Part ___part)
    {
        // If the part was in water previously, always let the integrator run.
        if (__instance.splashed || __instance.depth > 0.0 || __instance.body.IsNullRef())
            return true;

        Vessel vessel = ___part.vessel;

        if (vessel.IsNullRef())
            return true;

        CelestialBody body = vessel.mainBody;

        // No ocean on this body — set body to replicate stock behavior, then skip.
        if (!body.ocean)
        {
            __instance.body = body;
            return false;
        }

        // If the planet doesn't have a deformable ocean then the max radius is just
        // planet radius.
        if (!OceanUtil.GetOceanMaxRadius(body, out double radiusMax))
            radiusMax = body.pqsController.radius;

        // Only evaluate once per vessel per FixedUpdate tick.
        if (lastFixedTime != Time.fixedTime)
        {
            lastFixedTime = Time.fixedTime;
            lastVessel = null;
        }

        if (lastVessel != vessel)
        {
            lastVessel = vessel;

            var maxOceanAltitude = radiusMax - body.pqsController.radius;
            var margin = vessel.altitude - maxOceanAltitude;

            lastVesselIsCloseToOcean =
                margin <= 0.0
                || margin * margin - vessel.vesselSize.sqrMagnitude < CutoffThresholdSquared;
        }

        return lastVesselIsCloseToOcean;
    }
}
