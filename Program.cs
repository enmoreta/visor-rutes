using System.Globalization;
using VisorRutes.Components;
using VisorRutes.Services;

CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("ca-ES");

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents();
builder.Services.AddSingleton<Biblioteca>();

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}
app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

// Els traçats van per HTTP i no per SignalR, que no està pensat per a tantes dades
app.MapGet("/api/tracats", (Biblioteca b) =>
    b.Rutes.Select(r => new { id = r.Id, nom = r.Nom, color = Tipus.Color(r.Tipus), trams = r.Trams }));

app.MapGet("/api/tracats/{id:int}", (int id, Biblioteca b) =>
{
    if (b.Sencera(id) is not { } t) return Results.NotFound();
    // Cada punt: lat, lon, metres des de la sortida, altitud (o null)
    double metres = 0;
    return Results.Ok(t.Trams.Select(tram => tram.Select((p, i) =>
    {
        if (i > 0) metres += Geo.Metres(tram[i - 1], p);
        return new double?[] { Math.Round(p.Lat, 6), Math.Round(p.Lon, 6), Math.Round(metres), p.Ele is { } e ? Math.Round(e, 1) : null };
    }).ToArray()).ToArray());
});

app.MapStaticAssets();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode();

app.Run();
