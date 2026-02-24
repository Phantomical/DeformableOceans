using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;

namespace DeformableOceans;

[KSPAddon(KSPAddon.Startup.Flight, once: false)]
internal class OceanBuoyancy : MonoBehaviour
{
    internal static OceanBuoyancy Instance;

    private List<PartBuoyancy> buoyancies = [];

    void Awake()
    {
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance.RefEquals(this))
            Instance = null;
    }

    void FixedUpdate()
    {
        if (!FlightGlobals.ready)
            return;

        buoyancies.Clear();

        if (FlightGlobals.ActiveVessel == null)
            return;

        var body = FlightGlobals.ActiveVessel.mainBody;

        // Avoid doing any work if the body we are orbiting around does not have an active
        // OceanCollider PQSMod.
        if (!OceanUtil.GetOceanMaxRadius(body, out var radiusMax))
            return;

        var bodyPos = body.transform.position;

        foreach (var vessel in FlightGlobals.VesselsLoaded)
        {
            if (vessel.packed)
                continue;
            if (!vessel.mainBody.RefEquals(body))
                continue;

            // Skip vessels that are definitely outside of the ocean radius.
            var margin = (vessel.transform.position - bodyPos).magnitude - radiusMax;
            if (margin > 0.0 && margin * margin > vessel.vesselSize.sqrMagnitude)
                continue;

            foreach (var part in vessel.parts)
            {
                var buoyancy = part.partBuoyancy;
                if (buoyancy == null)
                    continue;

                buoyancies.Add(buoyancy);
            }
        }

        if (buoyancies.Count == 0)
            return;

        var count = buoyancies.Count;
        var commands = new NativeArray<RaycastCommand>(count, Allocator.Temp);
        var results = new NativeArray<RaycastHit>(count, Allocator.Temp);

        var rayLength = (float)radiusMax;

        for (int i = 0; i < count; ++i)
        {
            var partPos = buoyancies[i].part.transform.position;
            var up = body.GetSurfaceNVector(partPos);

            commands[i] = new RaycastCommand(
                bodyPos + up * rayLength,
                -up,
                rayLength * 2f,
                OceanUtil.WaterLayerMask
            );
        }

        RaycastCommand.ScheduleBatch(commands, results, 1).Complete();

        for (int i = 0; i < count; i++)
        {
            var result = results[i];
            var buoyancy = buoyancies[i];

            if (result.collider.IsNullOrDestroyed())
                buoyancy.waterLevel = 0.0;
            else
                buoyancy.waterLevel = FlightGlobals.getAltitudeAtPos(result.point, body);
        }

        buoyancies.Clear();
    }
}
