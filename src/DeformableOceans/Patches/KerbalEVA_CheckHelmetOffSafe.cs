using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <see cref="KerbalEVA.CheckHelmetOffSafe"/> that replaces
/// the hard-coded <c>0.0</c> ocean surface threshold with the actual ocean altitude from
/// <see cref="PartBuoyancy.waterLevel"/>.
/// </summary>
/// <remarks>
/// Stock code checks <c>vessel.altitude &lt; 0.0 &amp;&amp; mainBody.ocean</c> to decide
/// whether the kerbal is starting EVA underwater (and should keep their helmet on). This
/// patch replaces the <c>0.0</c> with the part's <see cref="PartBuoyancy.waterLevel"/>,
/// which <see cref="OceanBuoyancy"/> already computes via raycasts each physics frame.
/// </remarks>
[HarmonyPatch(typeof(KerbalEVA), "CheckHelmetOffSafe")]
static class KerbalEVA_CheckHelmetOffSafe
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

        // Match: ldfld Vessel::altitude, ldc.r8 0.0, bge.un.s
        // followed later by ldfld CelestialBody::ocean
        // Replace ldc.r8 0.0 with a call to GetWaterLevel(this).
        matcher
            .MatchStartForward(
                new CodeMatch(OpCodes.Ldfld, AltitudeField),
                new CodeMatch(OpCodes.Ldc_R8, 0.0),
                new CodeMatch(i => i.opcode == OpCodes.Bge_Un || i.opcode == OpCodes.Bge_Un_S)
            )
            .ThrowIfInvalid("Could not find vessel.altitude < 0.0 comparison");

        // Advance past ldfld altitude to the ldc.r8 0.0
        matcher.Advance(1);

        // Replace ldc.r8 0.0 with ldarg.0 + call GetWaterLevel
        matcher.SetInstruction(new CodeInstruction(OpCodes.Ldarg_0));
        matcher.Advance(1);
        matcher.Insert(new CodeInstruction(OpCodes.Call, GetWaterLevelMethod));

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
