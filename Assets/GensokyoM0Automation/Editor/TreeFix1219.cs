// SPDX-License-Identifier: CC0-1.0
using System.Reflection;
using Unity.Pipeline.Commands;

internal static class TreeFix1219
{
    [CliCommand("gp_tree1219_windows", "Build the isolated complete-crown tree correction.")]
    static object Windows()=>typeof(StageWebProduction).GetMethod("Build",BindingFlags.NonPublic|BindingFlags.Static)
        .Invoke(null,new object[]{false,"Builds/Tree-Detail-1219-R2"});
}
