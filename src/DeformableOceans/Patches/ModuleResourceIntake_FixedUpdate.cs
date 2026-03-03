using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <see cref="ModuleResourceIntake.FixedUpdate"/> that replaces the
/// hard-coded <c>0.0</c> ocean surface threshold with the actual ocean altitude from
/// <see cref="PartBuoyancy.waterLevel"/>.
/// </summary>
/// <remarks>
/// Stock code checks <c>getAltitudeAtPos(intakeTransform.position, body) &gt;= 0.0</c> to
/// decide whether an intake is above or below water. This patch replaces the <c>0.0</c>
/// with a call that returns the part's <see cref="PartBuoyancy.waterLevel"/>, which
/// <see cref="OceanBuoyancy"/> already computes via raycasts each physics frame.
/// </remarks>
[HarmonyPatch(typeof(ModuleResourceIntake), nameof(ModuleResourceIntake.FixedUpdate))]
static class ModuleResourceIntake_FixedUpdate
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

        // Match: call getAltitudeAtPos ... ldc.r8 0.0
        // Replace the ldc.r8 0.0 with: ldarg.0, call GetWaterLevel
        // This pattern appears twice (disableUnderwater and underwaterOnly paths).
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Call, GetAltitudeAtPosMethod))
            .Repeat(m =>
            {
                m.Advance(1);

                // Find the ldc.r8 0.0 that follows (may have dup/pop in between).
                m.MatchStartForward(new CodeMatch(OpCodes.Ldc_R8, 0.0));
                m.ThrowIfInvalid("Could not find ldc.r8 0.0 after getAltitudeAtPos");

                m.SetInstruction(new CodeInstruction(OpCodes.Ldarg_0));
                m.Advance(1);
                m.Insert(new CodeInstruction(OpCodes.Call, GetWaterLevelMethod));
            });

        return matcher.InstructionEnumeration();
    }

    static double GetWaterLevel(ModuleResourceIntake intake)
    {
        var buoyancy = intake.part.partBuoyancy;
        if (buoyancy != null)
            return buoyancy.waterLevel;
        return 0.0;
    }
}
