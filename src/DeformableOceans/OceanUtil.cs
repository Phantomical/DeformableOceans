using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Kopernicus;
using UnityEngine;

namespace DeformableOceans;

internal static class OceanUtil
{
    internal const int WaterLayer = 4;
    internal const int WaterLayerMask = 1 << WaterLayer;

    static readonly Dictionary<CelestialBody, double?> OceanMaxRadius = new(
        InstanceIdEqualityComparer.Instance
    );
    static readonly Dictionary<CelestialBody, PQS> OceanSpheres = new(
        InstanceIdEqualityComparer.Instance
    );

    internal static bool GetOceanMaxRadius(this CelestialBody body, out double radius)
    {
        radius = 0.0;

        if (!body.ocean)
            return false;

        if (OceanMaxRadius.TryGetValue(body, out var radiusMax))
        {
            radius = radiusMax ?? 0.0;
            return radiusMax.HasValue;
        }

        radiusMax = GetOceanMaxRadiusImpl(body);
        OceanMaxRadius.Add(body, radiusMax);
        radius = radiusMax ?? 0.0;
        return radiusMax.HasValue;
    }

    private static double? GetOceanMaxRadiusImpl(CelestialBody body)
    {
        if (!body.ocean)
            return null;

        var pqs = body.pqsController;
        if (pqs == null)
            return null;

        double? radius = null;
        foreach (var child in pqs.ChildSpheres)
        {
            if (child == null)
                continue;

            var mod = Utility.GetMod<PQSMod_OceanCollider>(child);
            if (mod.IsNullOrDestroyed())
                continue;

            var radiusMax = child.radiusMax;
            radius = Math.Max(radius ?? 0.0, radiusMax);
        }

        return radius;
    }

    internal static PQS GetFirstOceanSphere(CelestialBody body)
    {
        if (!body.ocean)
            return null;

        if (OceanSpheres.TryGetValue(body, out var sphere))
            return sphere;

        sphere = GetFirstOceanSphereImpl(body);
        OceanSpheres.Add(body, sphere);
        return sphere;
    }

    private static PQS GetFirstOceanSphereImpl(CelestialBody body)
    {
        if (!body.ocean)
            return null;

        var pqs = body.pqsController;
        if (pqs == null)
            return null;

        foreach (var child in pqs.ChildSpheres)
        {
            if (child == null)
                continue;

            var mod = Utility.GetMod<PQSMod_OceanCollider>(child);
            if (mod.IsNullOrDestroyed())
                continue;

            return child;
        }

        return null;
    }

    internal static Vector3 GetSurfaceNVector(
        this CelestialBody body,
        Vector3 position,
        bool isRadial = false
    )
    {
        var latlon = body.GetLatitudeAndLongitude(position, isRadial);
        return body.GetSurfaceNVector(latlon.x, latlon.y);
    }

    internal static double GetSurfaceHeight(this CelestialBody body, Vector3d radial)
    {
        if (!body.ocean)
            return 0.0;

        var ocean = GetFirstOceanSphere(body);
        if (ocean.IsNullOrDestroyed())
            return 0.0;

        return ocean.GetSurfaceHeight(radial);
    }

    /// <summary>
    /// Returns the terrain altitude at the given lat/lon, clamped to the ocean surface
    /// when <paramref name="underwater"/> is <c>false</c>. Sets
    /// <paramref name="isOcean"/> to <c>true</c> when the returned height is the ocean
    /// surface rather than terrain.
    /// </summary>
    internal static double TerrainAltitude(
        CelestialBody body,
        double latitude,
        double longitude,
        bool underwater,
        out bool isOcean
    )
    {
        isOcean = false;

        var pqs = body.pqsController;
        if (pqs.IsNullOrDestroyed())
            return 0.0;

        Vector3d radial =
            QuaternionD.AngleAxis(longitude, Vector3d.down)
            * QuaternionD.AngleAxis(latitude, Vector3d.forward)
            * Vector3d.right;

        double radius = pqs.GetSurfaceHeight(radial);
        if (body.ocean && !underwater)
        {
            double oceanRadius = GetSurfaceHeight(body, radial);
            if (radius <= oceanRadius)
            {
                radius = oceanRadius;
                isOcean = true;
            }
        }

        return radius - pqs.radius;
    }

    internal static double GetWaterLevel(PartModule module)
    {
        if (module.IsNullOrDestroyed())
            return 0.0;

        return GetWaterLevel(module.part);
    }

    internal static double GetWaterLevel(Part part)
    {
        if (part.IsNullOrDestroyed())
            return 0.0;
        if (part.partBuoyancy.IsNullOrDestroyed())
            return 0.0;

        return part.partBuoyancy.waterLevel;
    }

    sealed class InstanceIdEqualityComparer : IEqualityComparer<CelestialBody>
    {
        internal static readonly InstanceIdEqualityComparer Instance = new();

        public bool Equals(CelestialBody x, CelestialBody y) =>
            x.GetInstanceID() == y.GetInstanceID();

        public int GetHashCode(CelestialBody obj) => obj.GetInstanceID();
    }
}

#pragma warning disable IDE0041 // Use 'is null' check
static class UnityExtensions
{
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool RefEquals(
        this UnityEngine.Object unityObject,
        UnityEngine.Object otherUnityObject
    )
    {
        return ReferenceEquals(unityObject, otherUnityObject);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool RefNotEquals(
        this UnityEngine.Object unityObject,
        UnityEngine.Object otherUnityObject
    )
    {
        return !ReferenceEquals(unityObject, otherUnityObject);
    }

    public static bool NotDestroyedRefEquals(
        this UnityEngine.Object unityObject,
        UnityEngine.Object otherUnityObject
    )
    {
        if (ReferenceEquals(unityObject, otherUnityObject))
            return true;

        if (ReferenceEquals(otherUnityObject, null) && unityObject.m_CachedPtr == IntPtr.Zero)
            return true;

        if (ReferenceEquals(unityObject, null) && otherUnityObject.m_CachedPtr == IntPtr.Zero)
            return true;

        return false;
    }

    public static bool NotDestroyedRefNotEquals(
        this UnityEngine.Object unityObject,
        UnityEngine.Object otherUnityObject
    )
    {
        if (ReferenceEquals(unityObject, otherUnityObject))
            return false;

        if (ReferenceEquals(otherUnityObject, null) && unityObject.m_CachedPtr == IntPtr.Zero)
            return false;

        if (ReferenceEquals(unityObject, null) && otherUnityObject.m_CachedPtr == IntPtr.Zero)
            return false;

        return true;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsDestroyed(this UnityEngine.Object unityObject)
    {
        return unityObject.m_CachedPtr == IntPtr.Zero;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNullRef(this UnityEngine.Object unityObject)
    {
        return ReferenceEquals(unityObject, null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNotNullRef(this UnityEngine.Object unityObject)
    {
        return !ReferenceEquals(unityObject, null);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNullOrDestroyed(this UnityEngine.Object unityObject)
    {
        return ReferenceEquals(unityObject, null) || unityObject.m_CachedPtr == IntPtr.Zero;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static bool IsNotNullOrDestroyed(this UnityEngine.Object unityObject)
    {
        return !ReferenceEquals(unityObject, null) && unityObject.m_CachedPtr != IntPtr.Zero;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static T DestroyedAsNull<T>(this T unityObject)
        where T : UnityEngine.Object
    {
        if (ReferenceEquals(unityObject, null) || unityObject.m_CachedPtr == IntPtr.Zero)
            return null;

        return unityObject;
    }
}
#pragma warning restore IDE0041 // Use 'is null' check
