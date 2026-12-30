// SPDX-License-Identifier: CC0-1.0
using System.Reflection;
using Unity.Pipeline.Commands;
internal static class ArtFrame1219
{
    [CliCommand("gp_frame1219_windows","Build the isolated whole-frame art correction candidate.")]
    static object Windows()=>typeof(StageWebProduction).GetMethod("Build",BindingFlags.NonPublic|BindingFlags.Static)
        .Invoke(null,new object[]{false,"Builds/Art-Frame-1219-R4"});
}
