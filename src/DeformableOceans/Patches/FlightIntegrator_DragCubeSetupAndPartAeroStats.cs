using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <see cref="FlightIntegrator.DragCubeSetupAndPartAeroStats"/> that
/// replaces the hardcoded <c>0.0</c> ocean surface altitude with the per-part water level
/// computed by <see cref="OceanBuoyancy"/>.
/// </summary>
[HarmonyPatch(typeof(FlightIntegrator), nameof(FlightIntegrator.DragCubeSetupAndPartAeroStats))]
static class FlightIntegrator_DragCubeSetupAndPartAeroStats
{
    static readonly FieldInfo AtmDensityField = typeof(Part).GetField(nameof(Part.atmDensity));

    static readonly MethodInfo GetWaterLevelMethod = SymbolExtensions.GetMethodInfo(() =>
        GetWaterLevel(null)
    );

    static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator
    )
    {
        var matcher = new CodeMatcher(instructions, generator);

        // Find stfld Part::atmDensity to extract the Part local operand.
        // The IL sequence is:
        //   ldloc.s <part>    ← -3
        //   ldarg.0           ← -2
        //   ldfld density     ← -1
        //   stfld atmDensity  ← matched
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Stfld, AtmDensityField))
            .ThrowIfInvalid("Could not find stfld Part::atmDensity");

        var partLocal = matcher.InstructionAt(-3).operand;

        // Replace ldc.r8 0.0 (ocean altitude comparison) with GetWaterLevel(part).
        //
        // Stock:   ldloc.s <altitudeAtPos>; ldc.r8 0.0;                  bge.un.s
        // Patched: ldloc.s <altitudeAtPos>; ldloc.s <part>; call GetWL;  bge.un.s
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Ldc_R8, 0.0))
            .ThrowIfInvalid("Could not find ldc.r8 0.0 for ocean altitude comparison")
            .SetInstructionAndAdvance(new CodeInstruction(OpCodes.Ldloc_S, partLocal))
            .Insert(new CodeInstruction(OpCodes.Call, GetWaterLevelMethod));

        // Replace depth calculation: stock computes 0 - altitudeAtPos via neg.
        // We need waterLevel - altitudeAtPos = -altitudeAtPos + waterLevel.
        // So after neg, insert: ldloc.s <part>; call GetWaterLevel; add.
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Neg))
            .ThrowIfInvalid("Could not find neg for depth calculation")
            .Advance(1)
            .Insert(
                new CodeInstruction(OpCodes.Ldloc_S, partLocal),
                new CodeInstruction(OpCodes.Call, GetWaterLevelMethod),
                new CodeInstruction(OpCodes.Add)
            );

        return matcher.InstructionEnumeration();
    }

    static double GetWaterLevel(Part part)
    {
        var buoyancy = part.partBuoyancy;
        if (buoyancy.IsNullOrDestroyed())
            return 0.0;

        return buoyancy.waterLevel;
    }
}
