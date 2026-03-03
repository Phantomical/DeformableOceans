using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <see cref="KerbalEVA.GetPreLoadPressure"/> that replaces the
/// hard-coded <c>0.0</c> ocean surface threshold with the actual ocean altitude from
/// <see cref="PartBuoyancy.waterLevel"/>.
/// </summary>
/// <remarks>
/// Stock code checks <c>vessel.altitude &gt;= 0.0</c> to decide whether the kerbal is
/// underwater, and computes depth as <c>0.0 - vessel.altitude</c>. This transpiler replaces
/// both <c>0.0</c> references with the part's <see cref="PartBuoyancy.waterLevel"/>, which
/// <see cref="OceanBuoyancy"/> already computes via raycasts each physics frame.
/// </remarks>
[HarmonyPatch(typeof(KerbalEVA), "GetPreLoadPressure")]
static class KerbalEVA_GetPreLoadPressure
{
    static readonly FieldInfo AltitudeField = AccessTools.Field(
        typeof(Vessel),
        nameof(Vessel.altitude)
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

        // Patch 1: Replace ldc.r8 0.0 in "altitude >= 0.0" with ldloc waterLevel.
        // IL: ldfld Vessel::altitude, ldc.r8 0.0, bge.s
        matcher
            .MatchStartForward(
                new CodeMatch(OpCodes.Ldfld, AltitudeField),
                new CodeMatch(OpCodes.Ldc_R8, 0.0),
                new CodeMatch(i => i.opcode == OpCodes.Bge || i.opcode == OpCodes.Bge_S
                                || i.opcode == OpCodes.Bge_Un || i.opcode == OpCodes.Bge_Un_S)
            )
            .ThrowIfInvalid("Could not find vessel.altitude >= 0.0 comparison");

        matcher.Advance(1);
        matcher.SetInstruction(new CodeInstruction(OpCodes.Ldloc, waterLevelLocal));

        // Patch 2: Replace depth computation from (0 - altitude) to (waterLevel - altitude).
        // IL: ldfld Vessel::altitude, neg
        // Stock "neg" gives -altitude (= 0 - altitude).
        // Insert "ldloc waterLevel, add" after neg to get (waterLevel - altitude).
        matcher
            .MatchStartForward(
                new CodeMatch(OpCodes.Ldfld, AltitudeField),
                new CodeMatch(OpCodes.Neg)
            )
            .ThrowIfInvalid("Could not find altitude neg for depth computation");

        matcher.Advance(2);
        matcher.Insert(
            new CodeInstruction(OpCodes.Ldloc, waterLevelLocal),
            new CodeInstruction(OpCodes.Add)
        );

        return matcher.InstructionEnumeration();
    }

    static double GetWaterLevel(KerbalEVA eva)
    {
        var buoyancy = eva.part.partBuoyancy;
        if (buoyancy != null)
            return buoyancy.waterLevel;
        return 0.0;
    }
}
