using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <c>KerbalEVA.&lt;SetupFSM&gt;b__424_48</c> (the clamber state
/// condition) that replaces the hard-coded <c>0.0</c> ocean surface threshold with the
/// actual ocean altitude from <see cref="PartBuoyancy.waterLevel"/>.
/// </summary>
/// <remarks>
/// Stock code uses <c>vessel.terrainAltitude &lt; 0.0</c> to detect ocean, then uses
/// <c>vessel.altitude</c> as the height above surface. With deformable oceans, the ocean
/// surface is not at altitude 0, so:
/// <list type="number">
///   <item>The <c>terrainAltitude &lt; 0.0</c> check is replaced with
///         <c>terrainAltitude &lt; waterLevel</c>.</item>
///   <item>The <c>vessel.altitude</c> height is adjusted to
///         <c>vessel.altitude - waterLevel</c> (height above actual ocean surface).</item>
/// </list>
/// </remarks>
[HarmonyPatch(typeof(KerbalEVA), "<SetupFSM>b__424_48")]
static class KerbalEVA_ClamberCheck
{
    static readonly FieldInfo TerrainAltitudeField = AccessTools.Field(
        typeof(Vessel),
        nameof(Vessel.terrainAltitude)
    );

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

        // Patch 1: Replace ldc.r8 0.0 in "terrainAltitude < 0.0" with ldloc waterLevel
        // IL: ldfld Vessel::terrainAltitude, ldc.r8 0.0, bge.un.s
        matcher
            .MatchStartForward(
                new CodeMatch(OpCodes.Ldfld, TerrainAltitudeField),
                new CodeMatch(OpCodes.Ldc_R8, 0.0),
                new CodeMatch(i => i.opcode == OpCodes.Bge_Un || i.opcode == OpCodes.Bge_Un_S)
            )
            .ThrowIfInvalid("Could not find terrainAltitude < 0.0 comparison");

        matcher.Advance(1);
        matcher.SetInstruction(new CodeInstruction(OpCodes.Ldloc, waterLevelLocal));

        // Patch 2: After ldfld Vessel::altitude (the ocean height path), subtract waterLevel
        // IL: ldfld Vessel::altitude (at IL_0083 in stock)
        // We need the second occurrence of ldfld altitude — the one in the ocean branch
        // right before the clamberMaxAlt comparison.
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Ldfld, AltitudeField))
            .ThrowIfInvalid("Could not find vessel.altitude load in ocean branch");

        matcher.Advance(1);
        matcher.Insert(
            new CodeInstruction(OpCodes.Ldloc, waterLevelLocal),
            new CodeInstruction(OpCodes.Sub)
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
