// SPDX-License-Identifier: CC0-1.0
using System.Net;
using System.Net.Http.Headers;
using Microsoft.Extensions.FileProviders;
using Microsoft.AspNetCore.StaticFiles;
var builder=WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.WebHost.ConfigureKestrel(k=>k.Limits.MaxRequestBodySize=8192);
string upstream=Environment.GetEnvironmentVariable("GP_STAGE_UPSTREAM")??throw new Exception("Missing authority");
string key=Environment.GetEnvironmentVariable("GP_STAGE_KEY")??throw new Exception("Missing key");
int parent=int.Parse(Environment.GetEnvironmentVariable("GP_STAGE_PARENT")??"0");
using var http=new HttpClient{Timeout=TimeSpan.FromSeconds(8)};
var app=builder.Build();
app.Use(async(context,next)=>{
 context.Response.Headers.CacheControl="no-store";
 context.Response.Headers["X-Content-Type-Options"]="nosniff";
 bool unity=context.Request.Path.StartsWithSegments("/web");
 context.Response.Headers["Content-Security-Policy"]=unity?
  "default-src 'self'; script-src 'self' 'unsafe-inline' 'wasm-unsafe-eval'; style-src 'self' 'unsafe-inline'; connect-src 'self' blob:; img-src 'self' data: blob:; worker-src 'self' blob:; media-src 'self' blob:; frame-ancestors 'none'":
  "default-src 'self'; script-src 'self' 'unsafe-inline'; style-src 'self' 'unsafe-inline'; connect-src 'self'; img-src 'self' data:; frame-ancestors 'none'";
 if(context.Request.Method=="POST"){
  if(!context.Request.HasJsonContentType()){context.Response.StatusCode=415;return;}
  string origin=context.Request.Headers.Origin.ToString();
  if(origin.Length>0&&origin!=$"{context.Request.Scheme}://{context.Request.Host}"){context.Response.StatusCode=403;return;}
 }
 await next();
});
app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(Path.Combine(AppContext.BaseDirectory,"portrait")),RequestPath="/portrait"});
string webRoot=Environment.GetEnvironmentVariable("GP_STAGE_WEB_ROOT")??Path.Combine(AppContext.BaseDirectory,"web");
if(Directory.Exists(webRoot)){
 var types=new FileExtensionContentTypeProvider();types.Mappings[".data"]="application/octet-stream";types.Mappings[".wasm"]="application/wasm";types.Mappings[".gz"]="application/octet-stream";
 app.UseStaticFiles(new StaticFileOptions{FileProvider=new PhysicalFileProvider(Path.GetFullPath(webRoot)),RequestPath="/web",ContentTypeProvider=types,
  OnPrepareResponse=c=>{
   if(c.File.Name.EndsWith(".gz",StringComparison.Ordinal)){
    c.Context.Response.Headers.ContentEncoding="gzip";
    c.Context.Response.ContentType=c.File.Name.EndsWith(".wasm.gz",StringComparison.Ordinal)?"application/wasm":c.File.Name.EndsWith(".js.gz",StringComparison.Ordinal)?"application/javascript":"application/octet-stream";
   }
  }});
 app.MapGet("/web",IResult(HttpContext c)=>c.Request.Path.Value!.EndsWith("/",StringComparison.Ordinal)?
  Results.File(Path.Combine(webRoot,"index.html"),"text/html; charset=utf-8"):Results.Redirect("/web/"));
}
app.MapGet("/",()=>Results.File(Path.Combine(AppContext.BaseDirectory,"stage-product.html"),"text/html; charset=utf-8"));
app.MapGet("/classic-controller",()=>Results.File(Path.Combine(AppContext.BaseDirectory,"stage.html"),"text/html; charset=utf-8"));
foreach(string route in new[]{"claim","me","action","portrait/claim","portrait/me","portrait/action","portrait/public","web/claim","web/me","web/action","web/public","board.jpg"})app.MapMethods("/api/"+route,route.EndsWith("claim")||route.EndsWith("action")?new[]{"POST"}:new[]{"GET"},async(HttpContext c)=>{
 using var req=new HttpRequestMessage(new HttpMethod(c.Request.Method),upstream+"/"+route);
 req.Headers.Add("X-Stage-Key",key);
 if(c.Request.Headers.TryGetValue("Authorization",out var auth))req.Headers.TryAddWithoutValidation("Authorization",auth.ToArray());
 if(c.Request.Method=="POST"){using var reader=new StreamReader(c.Request.Body);req.Content=new StringContent(await reader.ReadToEndAsync(),System.Text.Encoding.UTF8,"application/json");}
 try{using var res=await http.SendAsync(req,c.RequestAborted);c.Response.StatusCode=(int)res.StatusCode;c.Response.ContentType=res.Content.Headers.ContentType?.ToString()??"application/json; charset=utf-8";c.Response.ContentLength=res.Content.Headers.ContentLength;await res.Content.CopyToAsync(c.Response.Body,c.RequestAborted);}
 catch(HttpRequestException){c.Response.StatusCode=503;await c.Response.WriteAsJsonAsync(new{ok=false,error="主机暂不可用，请等候主持接管"});}
 catch(TaskCanceledException){if(!c.RequestAborted.IsCancellationRequested){c.Response.StatusCode=503;await c.Response.WriteAsJsonAsync(new{ok=false,error="主机忙碌，请稍后重连"});}}
});
if(parent>0)_=Task.Run(async()=>{while(true){await Task.Delay(2000);try{if(System.Diagnostics.Process.GetProcessById(parent).HasExited)break;}catch(ArgumentException){break;}}app.Lifetime.StopApplication();});
await app.RunAsync();
