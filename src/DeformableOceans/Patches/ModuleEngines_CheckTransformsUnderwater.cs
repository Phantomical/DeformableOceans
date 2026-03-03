using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <see cref="ModuleEngines.CheckTransformsUnderwater"/> that replaces
/// the hard-coded <c>0.0</c> ocean surface threshold with the actual ocean altitude from
/// <see cref="PartBuoyancy.waterLevel"/>.
/// </summary>
/// <remarks>
/// Stock code checks <c>getAltitudeAtPos(transform.position, body) &lt; 0.0</c> for each
/// thrust transform to decide whether the engine is underwater. This patch replaces the
/// <c>0.0</c> with the part's <see cref="PartBuoyancy.waterLevel"/>, which
/// <see cref="OceanBuoyancy"/> already computes via raycasts each physics frame.
/// </remarks>
[HarmonyPatch(typeof(ModuleEngines), nameof(ModuleEngines.CheckTransformsUnderwater))]
static class ModuleEngines_CheckTransformsUnderwater
{
    static readonly MethodInfo GetAltitudeAtPosMethod = SymbolExtensions.GetMethodInfo(() =>
        FlightGlobals.getAltitudeAtPos(default(Vector3d), default(CelestialBody))
    );

    static readonly MethodInfo GetWaterLevelMethod = SymbolExtensions.GetMethodInfo(() =>
        GetWaterLevel(null)
    );

    static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator
    )
    {
        var matcher = new CodeMatcher(instructions, generator);

        // Compute water level once at the top and store in a local.
        var waterLevelLocal = generator.DeclareLocal(typeof(double));

        matcher.Insert(
            new CodeInstruction(OpCodes.Ldarg_0),
            new CodeInstruction(OpCodes.Call, GetWaterLevelMethod),
            new CodeInstruction(OpCodes.Stloc, waterLevelLocal)
        );

        // Replace each ldc.r8 0.0 after getAltitudeAtPos with ldloc waterLevelLocal.
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Call, GetAltitudeAtPosMethod))
            .Repeat(m =>
            {
                m.Advance(1);

                m.MatchStartForward(new CodeMatch(OpCodes.Ldc_R8, 0.0));
                m.ThrowIfInvalid("Could not find ldc.r8 0.0 after getAltitudeAtPos");

                m.SetInstruction(new CodeInstruction(OpCodes.Ldloc, waterLevelLocal));
            });

        return matcher.InstructionEnumeration();
    }

    static double GetWaterLevel(ModuleEngines engine)
    {
        var buoyancy = engine.part.partBuoyancy;
        if (buoyancy != null)
            return buoyancy.waterLevel;
        return 0.0;
    }
}
