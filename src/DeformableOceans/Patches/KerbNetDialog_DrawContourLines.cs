using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using KSP.UI.Dialogs;

namespace DeformableOceans.Patches;

/// <summary>
/// Harmony transpiler on <see cref="KerbNetDialog.DrawContourLines"/> that replaces the
/// hardcoded <c>num7 &gt; 0.0</c> ocean check with a query against the actual ocean
/// surface height.
/// </summary>
/// <remarks>
/// Stock code calls <c>CelestialUtilities.TerrainAltitude(body, lat, lon)</c> (with
/// <c>underwater: false</c>) and then checks <c>body.ocean &amp;&amp; num7 &lt;= 0.0</c>
/// to decide whether a pixel is ocean. With a deformed ocean, the terrain altitude is
/// already clamped to the ocean surface by our <see cref="CelestialUtilities_TerrainAltitude"/>
/// prefix, but the <c>&lt;= 0.0</c> threshold is still wrong.
///
/// This transpiler replaces the <c>CelestialUtilities.TerrainAltitude</c> call with
/// <see cref="OceanUtil.TerrainAltitude"/> (which outputs an <c>isOcean</c> flag), and
/// rewrites the ocean check to use that flag instead of comparing against zero.
/// </remarks>
[HarmonyPatch(typeof(KerbNetDialog), nameof(KerbNetDialog.DrawContourLines))]
static class KerbNetDialog_DrawContourLines
{
    static readonly MethodInfo CelestialUtilitiesTerrainAltitude = SymbolExtensions.GetMethodInfo(
        () =>
            FinePrint.Utilities.CelestialUtilities.TerrainAltitude(null, 0.0, 0.0, false)
    );

    static readonly MethodInfo OceanUtilTerrainAltitude = typeof(OceanUtil).GetMethod(
        nameof(OceanUtil.TerrainAltitude),
        BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public
    );

    static IEnumerable<CodeInstruction> Transpiler(
        IEnumerable<CodeInstruction> instructions,
        ILGenerator generator
    )
    {
        var isOceanLocal = generator.DeclareLocal(typeof(bool));

        var matcher = new CodeMatcher(instructions, generator);

        // Skip past the first TerrainAltitude call (the min/max scan loop,
        // called with underwater: true).
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Call, CelestialUtilitiesTerrainAltitude))
            .ThrowIfInvalid("Could not find first CelestialUtilities.TerrainAltitude call")
            .Advance(1);

        // Find the second TerrainAltitude call (the render loop, underwater: false).
        // The stack already has (body, lat, lon, false). Insert ldloca for the out
        // param, then swap the call target to OceanUtil.TerrainAltitude.
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Call, CelestialUtilitiesTerrainAltitude))
            .ThrowIfInvalid("Could not find second CelestialUtilities.TerrainAltitude call")
            .InsertAndAdvance(new CodeInstruction(OpCodes.Ldloca, isOceanLocal))
            .SetOperandAndAdvance(OceanUtilTerrainAltitude);

        // Now replace the ocean check. Stock IL (after obfuscation noise):
        //
        //   ldfld  CelestialBody::ocean    ; body.ocean
        //   brfalse -> terrainPath         ; if (!ocean) skip
        //   ...                            ; obfuscation switch
        //   ldloc.s  num7                  ; terrain altitude
        //   ldc.r8   0.0                   ; threshold
        //   ble.un.s -> oceanPath          ; if (num7 <= 0.0) → flat ocean
        //
        // Replace the 3-instruction sequence (ldloc num7, ldc.r8 0.0, ble.un.s) with
        // (ldloc isOcean, brtrue oceanPath).
        matcher
            .MatchStartForward(new CodeMatch(OpCodes.Ldc_R8, 0.0))
            .ThrowIfInvalid("Could not find ldc.r8 0.0 ocean threshold");

        // Grab the branch target from the ble.un.s that follows.
        var oceanLabel = (Label)matcher.InstructionAt(1).operand;

        // Back up to the ldloc.s num7 preceding the ldc.r8 0.0.
        matcher.Advance(-1);

        // Replace: ldloc.s num7 → ldloc isOcean
        matcher.SetAndAdvance(OpCodes.Ldloc, isOceanLocal);
        // Replace: ldc.r8 0.0 → brtrue oceanLabel
        matcher.SetAndAdvance(OpCodes.Brtrue, oceanLabel);
        // Remove the now-unnecessary ble.un.s.
        matcher.RemoveInstruction();

        return matcher.InstructionEnumeration();
    }
}
