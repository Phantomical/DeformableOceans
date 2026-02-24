using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <c>UnderwaterFog.LateUpdate</c> that replaces reads of
/// <see cref="FlightCamera.cameraAlt"/> with a corrected altitude relative to the
/// deformed ocean surface.
/// </summary>
[HarmonyPatch(typeof(UnderwaterFog), "LateUpdate")]
static class UnderwaterFog_LateUpdate
{
    static readonly FieldInfo CameraAltField = typeof(FlightCamera).GetField(
        nameof(FlightCamera.cameraAlt)
    );

    static readonly MethodInfo GetCameraAltMethod = SymbolExtensions.GetMethodInfo(() =>
        GetCameraAlt(null)
    );

    static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator
    )
    {
        var correctedAlt = generator.DeclareLocal(typeof(float));

        var matcher = new CodeMatcher(instructions, generator);

        // After the FlightCamera null check (first brfalse), inject the
        // one-time computation of corrected altitude.
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Brfalse))
            .ThrowIfInvalid("Could not find FlightCamera null-check brfalse")
            .Advance(1)
            .InsertAndAdvance(
                new CodeInstruction(OpCodes.Ldloc_0), // FlightCamera local
                new CodeInstruction(OpCodes.Call, GetCameraAltMethod),
                new CodeInstruction(OpCodes.Stloc, correctedAlt)
            );

        // After each ldfld FlightCamera::cameraAlt, swap with our corrected value.
        matcher
            .Start()
            .MatchStartForward(new CodeMatch(OpCodes.Ldfld, CameraAltField))
            .Repeat(m =>
                m.Advance(1)
                    .InsertAndAdvance(
                        new CodeInstruction(OpCodes.Pop),
                        new CodeInstruction(OpCodes.Ldloc, correctedAlt)
                    )
            );

        return matcher.InstructionEnumeration();
    }

    static float GetCameraAlt(FlightCamera cam)
    {
        var body = FlightGlobals.currentMainBody;
        if (body == null)
            return cam.cameraAlt;

        if (!OceanUtil.GetOceanMaxRadius(body, out double radiusMax))
            return cam.cameraAlt;

        var deformity = radiusMax - body.pqsController.radius;
        if (cam.cameraAlt > deformity)
            return cam.cameraAlt;

        var camPos = cam.transform.position;
        var up = body.GetSurfaceNVector(camPos);
        var rayLength = (float)radiusMax;

        if (
            Physics.Raycast(
                camPos + up * rayLength,
                -up,
                out RaycastHit hit,
                rayLength * 2f,
                OceanUtil.WaterLayerMask
            )
        )
        {
            return Vector3.Distance(camPos, hit.point);
        }

        return cam.cameraAlt;
    }
}
