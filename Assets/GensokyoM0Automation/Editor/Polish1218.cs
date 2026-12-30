// SPDX-License-Identifier: CC0-1.0
using System.Reflection;
using Unity.Pipeline.Commands;

internal static class Polish1218
{
    [CliCommand("gp_polish1218_windows", "Build an isolated paper-response Windows candidate, preserving previous deliveries.")]
    static object Windows()=>Build(false);

    [CliCommand("gp_polish1218_web", "Build the matching Unity Web candidate into the isolated polish delivery.")]
    static object Web()=>Build(true);

    static object Build(bool web)=>typeof(StageWebProduction).GetMethod("Build",BindingFlags.NonPublic|BindingFlags.Static)
        .Invoke(null,new object[]{web,"Builds/Polish-1218-R2"});
}
