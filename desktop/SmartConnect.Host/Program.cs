using Microsoft.Extensions.FileProviders;
using SmartConnect.Host.Services;

var builder = WebApplication.CreateBuilder(args);

builder.WebHost.UseUrls($"http://0.0.0.0:{PairingManager.DefaultWsPort}");

builder.Services.AddSingleton<PairingManager>();
builder.Services.AddSingleton<Win32InputInjector>();
builder.Services.AddSingleton<AudioStreamService>();
builder.Services.AddSingleton<ControlWebSocketHandler>();
builder.Services.AddHostedService<UdpInputService>();
builder.Services.AddCors(o => o.AddDefaultPolicy(p => p.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod()));

var app = builder.Build();
app.UseCors();
app.UseWebSockets();

// Serve built React UI if present at ../SmartConnect.UI/dist
var uiDistPath = Path.GetFullPath(Path.Combine(builder.Environment.ContentRootPath, "..", "SmartConnect.UI", "dist"));
if (Directory.Exists(uiDistPath))
{
    var provider = new PhysicalFileProvider(uiDistPath);
    app.UseDefaultFiles(new DefaultFilesOptions { FileProvider = provider });
    app.UseStaticFiles(new StaticFileOptions { FileProvider = provider });
}

app.MapGet("/api/status", (PairingManager pairing) => Results.Ok(new
{
    qr = pairing.GetQrInfo(),
    devices = pairing.GetActiveDevices()
}));

app.MapPost("/api/pairing/rotate", (PairingManager pairing) =>
{
    pairing.RotatePairingCode();
    return Results.Ok(pairing.GetQrInfo());
});

app.Map("/ws", (HttpContext ctx, ControlWebSocketHandler handler) => handler.HandleAsync(ctx));

app.Run();
