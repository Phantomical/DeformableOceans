using Kopernicus.ConfigParser.Attributes;
using Kopernicus.ConfigParser.BuiltinTypeParsers;
using Kopernicus.ConfigParser.Enumerations;
using Kopernicus.Configuration.ModLoader;
using UnityEngine;

namespace DeformableOceans;

public class PQSMod_OceanCollider : PQSMod
{
    public int maxLevelOffset;
    public PhysicMaterial physicsMaterial;

    private int minLevel;

    public override void OnSetup()
    {
        minLevel = sphere.maxLevel - Mathf.Abs(maxLevelOffset);
    }

    public override void OnQuadBuilt(PQ quad)
    {
        if (quad.subdivision < minLevel)
            return;

        if (quad.meshCollider == null)
            quad.meshCollider = quad.gameObject.AddComponent<MeshCollider>();

        quad.meshCollider.enabled = true;
        quad.meshCollider.sharedMesh = quad.mesh;
        quad.meshCollider.sharedMaterial = physicsMaterial;
    }

    public override void OnQuadDestroy(PQ quad)
    {
        if (quad.meshCollider == null)
            return;

        quad.meshCollider.enabled = false;
        quad.meshCollider.sharedMesh = null;
        quad.meshCollider.sharedMaterial = null;
    }
}

[RequireConfigType(ConfigType.Node)]
public class OceanCollider : ModLoader<PQSMod_OceanCollider>
{
    [ParserTarget("maxLevelOffset")]
    public NumericParser<int> MaxLevelOffset
    {
        get => Mod.maxLevelOffset;
        set => Mod.maxLevelOffset = value;
    }
}
