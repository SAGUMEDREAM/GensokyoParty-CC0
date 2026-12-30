// SPDX-License-Identifier: CC0-1.0
using System.Collections.Concurrent;
using System.Text.Json;
using GP.Session;

var builder=WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:18741");
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(k=>k.Limits.MaxRequestBodySize=8192);
builder.Services.ConfigureHttpJsonOptions(o=>o.SerializerOptions.IncludeFields=true);
var app=builder.Build();
var sessions=new ConcurrentDictionary<string,PreviewSession>();
app.Use(async(c,next)=>{
    c.Response.Headers.CacheControl="no-store";
    c.Response.Headers["X-Content-Type-Options"]="nosniff";
    c.Response.Headers["Content-Security-Policy"]="default-src 'self'; img-src 'self' data:; style-src 'self'; script-src 'self'; connect-src 'self'; frame-ancestors 'none'";
    if(c.Request.Method=="POST"){
        if(!c.Request.HasJsonContentType()){c.Response.StatusCode=415;return;}
        string origin=c.Request.Headers.Origin.ToString();
        if(origin.Length>0&&origin!=$"{c.Request.Scheme}://{c.Request.Host}"){c.Response.StatusCode=403;return;}
    }
    await next();
});
app.UseDefaultFiles();app.UseStaticFiles();
app.MapGet("/health",()=>new{kind="gensokyo-portrait-preview",rules=QuickMatch.StageRuleset});
string Token(HttpContext c)=>c.Request.Headers.Authorization.ToString().Replace("Bearer ","",StringComparison.Ordinal);
app.MapPost("/api/preview",(PreviewStart start)=>{
    if(start.seat<0||start.seat>3||!new[]{"normal","economy","route","last","heat","flower"}.Contains(start.scenario))return Results.BadRequest();
    var session=new PreviewSession(start);string id=Guid.NewGuid().ToString("N");sessions[id]=session;
    return Results.Json(new{id,token=session.OwnToken,snapshot=session.Snapshot(session.OwnToken)});
});
app.MapGet("/api/preview/{id}",(string id,HttpContext c)=>sessions.TryGetValue(id,out var s)?Results.Json(s.Snapshot(Token(c))):Results.NotFound());
app.MapGet("/api/preview/{id}/public",(string id)=>sessions.TryGetValue(id,out var s)?Results.Json(s.Snapshot("",true)):Results.NotFound());
app.MapPost("/api/preview/{id}/action",(string id,StageCommand command,HttpContext c)=>{
    if(!sessions.TryGetValue(id,out var session))return Results.NotFound();
    command.token=Token(c);return Results.Json(session.Action(command));
});
using var timer=new PeriodicTimer(TimeSpan.FromMilliseconds(100));
_ = Task.Run(async()=>{while(await timer.WaitForNextTickAsync(app.Lifetime.ApplicationStopping))foreach(var s in sessions.Values)s.Tick();});
Console.WriteLine("GensokyoParty portrait preview: http://127.0.0.1:18741 (local preview authority, shared C# rules)");
await app.RunAsync();

public sealed class PreviewStart
{
    public int seat {get;set;}
    public int? seed {get;set;}
    public string scenario {get;set;}="normal";
    public bool bots {get;set;}=true;
}
