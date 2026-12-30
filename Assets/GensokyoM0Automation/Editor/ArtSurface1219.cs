// SPDX-License-Identifier: CC0-1.0
using System.Reflection;
using Unity.Pipeline.Commands;

internal static class ArtSurface1219
{
    [CliCommand("gp_surface1219_windows", "Build an isolated grass, water and architectural-detail art candidate; preserve previous players.")]
    static object Windows()=>typeof(StageWebProduction).GetMethod("Build",BindingFlags.NonPublic|BindingFlags.Static)
        .Invoke(null,new object[]{false,"Builds/Art-Surface-1219-R4"});
}
