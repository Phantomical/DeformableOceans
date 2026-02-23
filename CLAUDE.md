# CLAUDE.md

KSP mod that implements deformable oceans via Harmony.

## Build

IMPORTANT: Always build the solution, never individual csproj files:

```
dotnet build DeformableOceans.sln
```

Requires `KSPRoot` MSBuild property pointing to a KSP install with Harmony. Build output goes to `GameData/DeformableOceans/` at the repo root.
