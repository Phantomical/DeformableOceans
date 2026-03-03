using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;
using System.Reflection.Emit;
using Expansions.Missions.Editor;
using HarmonyLib;
using UnityEngine;
using SurfaceType = ModuleSurfaceFX.SurfaceType;

namespace DeformableOceans.Patches;

/// <summary>
/// This patch rewrites <see cref="ModuleSurfaceFX.Update"/> to properly work on
/// deformed oceans.
/// </summary>
[HarmonyPatch(typeof(ModuleSurfaceFX), "Update")]
static class ModuleSurfaceFX_Update
{
    const int RaycastMask = 0x40008000 | OceanUtil.WaterLayerMask;

    static bool Prefix(ModuleSurfaceFX __instance)
    {
        if (!HighLogic.LoadedSceneIsFlight || !GameSettings.SURFACE_FX)
            return false;

        Update(__instance);
        __instance.UpdateSrfFX(__instance.hitInfo);

        return false;
    }

    static void Update(ModuleSurfaceFX module)
    {
        var engine = module.engineModule;

        module.fxScale = 0f;
        if (engine is not null)
            module.fxScale = engine.GetCurrentThrust() / engine.GetMaxThrust() * module.fxMax;

        if (module.fxScale <= 0f)
        {
            module.hit = SurfaceType.None;
            module.Vsrf = Vector3.zero;
            module.ScaledFX = 0f;
            return;
        }

        module.raycastHit = Physics.Raycast(
            module.trf.position,
            module.trf.forward,
            out module.hitInfo,
            module.maxDistance,
            RaycastMask
        );

        var hitInfo = module.hitInfo;
        if (module.raycastHit)
        {
            var layer = hitInfo.collider.gameObject.layer;
            if (layer == OceanUtil.WaterLayer)
                module.hit = SurfaceType.Water;
            else if (hitInfo.collider.CompareTag("LaunchpadFX"))
                module.hit = SurfaceType.Launchpad;
            else if (hitInfo.collider.CompareTag("Wheel_Piston_Collider"))
                module.hit = SurfaceType.None;
            else
                module.hit = SurfaceType.Terrain;

            module.point = hitInfo.point;
            module.normal = hitInfo.normal;
            module.distance = hitInfo.distance;
        }
        else if (module.part.vessel.mainBody.ocean)
        {
            module.hit = SurfaceType.None;
            UpdateUnmodifiedOcean(module);
        }
        else
        {
            module.hit = SurfaceType.None;
        }

        module.scaledDistance = Mathf.Pow(
            1f - module.distance / module.maxDistance,
            module.falloff
        );
        module.ScaledFX = module.fxScale * module.scaledDistance;
        module.rDir = module.point - module.trf.position;
        module.Vsrf =
            Vector3.ProjectOnPlane(module.rDir, module.normal).normalized * module.fxScale;
    }

    static void UpdateUnmodifiedOcean(ModuleSurfaceFX module)
    {
        var cosAngle = Vector3.Dot(module.trf.forward, -module.vessel.upAxis);
        if (cosAngle > 0f)
            return;

        var altitude = FlightGlobals.getAltitudeAtPos(module.trf.position, module.vessel.mainBody);
        var waterLevel = (float)OceanUtil.GetWaterLevel(module);
        if (altitude > module.maxDistance + waterLevel)
            return;
        if (altitude < waterLevel)
            return;

        var trf = module.trf;

        module.normal = module.vessel.upAxis;
        module.distance = (altitude - waterLevel) / cosAngle;
        module.point = trf.position + trf.forward * module.distance;
        module.hit = SurfaceType.Water;
    }
}
