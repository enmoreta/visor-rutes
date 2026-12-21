using System.Diagnostics;
using System.Text;
using Microsoft.JSInterop;
using VisorRutes.Models;

namespace VisorRutes.Services;

/// <summary>Un fitxer que l'usuari ha obert. El contingut es queda al navegador i es demana pel número.</summary>
public sealed record FitxerObert(int Num, string Cami, long Mida);

/// <summary>Les rutes obertes. Tot passa dins del navegador: els fitxers no s'envien enlloc.</summary>
public sealed class Biblioteca
{
    private const double ToleranciaMetres = 5;
    private readonly List<Ruta> rutes = [];
    private readonly HashSet<(string, long)> oberts = [];

    public IReadOnlyList<Ruta> Rutes => rutes;
    public List<string> Errors { get; } = [];
    public int SenseTracat { get; private set; }
    public bool Carregant { get; private set; }
    public int Fets { get; private set; }
    public int Total { get; private set; }

    /// <summary>Llegeix els fitxers i n'afegeix les rutes. Torna les noves.</summary>
    public async Task<List<Ruta>> Afegir(IReadOnlyList<FitxerObert> fitxers, IJSObjectReference js, Func<Task> progres)
    {
        List<Ruta> noves = [];
        if (Carregant) return noves;
        Carregant = true;
        Errors.Clear();
        SenseTracat = 0;
        try
        {
            // L'índex de Strava pot ser dins d'una subcarpeta de la que s'ha obert
            Dictionary<string, FitxaStrava> index = [];
            var arrel = "";
            if (fitxers.FirstOrDefault(f => Path.GetFileName(f.Cami).Equals("activities.csv", StringComparison.OrdinalIgnoreCase)) is { } csv)
            {
                arrel = csv.Cami[..^"activities.csv".Length];
                index = IndexStrava.Llegir(Encoding.UTF8.GetString(await Bytes(js, csv.Num)));
            }

            var perLlegir = fitxers.Where(f => Lector.Format(f.Cami) != null && oberts.Add((f.Cami, f.Mida))).ToList();
            (Fets, Total) = (0, perLlegir.Count);
            await progres();
            var rellotge = Stopwatch.StartNew();
            foreach (var f in perLlegir)
            {
                try
                {
                    var relatiu = f.Cami.StartsWith(arrel) ? f.Cami[arrel.Length..] : f.Cami;
                    if (Fer(f, Lector.Llegir(f.Cami, await Bytes(js, f.Num)), index.GetValueOrDefault(relatiu)) is { } ruta)
                    {
                        rutes.Add(ruta);
                        noves.Add(ruta);
                    }
                    else SenseTracat++;
                }
                catch (Exception e)
                {
                    Errors.Add($"{f.Cami}: {e.Message}");
                    oberts.Remove((f.Cami, f.Mida));
                }
                Fets++;
                // Només hi ha un fil: de tant en tant cal deixar que la pantalla es refresqui
                if (rellotge.ElapsedMilliseconds < 250) continue;
                await progres();
                await Task.Delay(1);
                rellotge.Restart();
            }
        }
        finally { Carregant = false; }
        return noves;
    }

    public void Buidar()
    {
        rutes.Clear();
        oberts.Clear();
        Errors.Clear();
        SenseTracat = 0;
    }

    /// <summary>Torna a llegir el fitxer d'una ruta, amb tots els punts.</summary>
    public static async Task<Tracat> Sencera(Ruta r, IJSObjectReference js) => Lector.Llegir(r.Fitxer, await Bytes(js, r.Id));

    private static ValueTask<byte[]> Bytes(IJSObjectReference js, int num) => js.InvokeAsync<byte[]>("llegirFitxer", num);

    private static Ruta? Fer(FitxerObert f, Tracat t, FitxaStrava? fitxa)
    {
        if (t.Trams.Count == 0) return null;
        var punts = t.Trams.SelectMany(x => x).ToList();
        DateTime? inici = punts[0].Hora, final = punts[^1].Hora;
        return new Ruta
        {
            Id = f.Num,
            Fitxer = f.Cami,
            Nom = fitxa?.Nom is { Length: > 0 } n ? n : t.Nom is { Length: > 0 } m ? m : Path.GetFileName(f.Cami),
            Tipus = Tipus.Normalitzar(fitxa?.Tipus is { Length: > 0 } tipus ? tipus : t.Tipus),
            Data = fitxa?.Data ?? inici?.ToLocalTime(),
            Metres = fitxa?.Metres is > 0 and var metres ? metres : Geo.Llargada(t),
            Pujada = fitxa?.Pujada ?? Geo.Pujada(t),
            Temps = fitxa?.Temps ?? (final > inici ? final - inici : null),
            Limits = new Zona(punts.Min(p => p.Lat), punts.Min(p => p.Lon), punts.Max(p => p.Lat), punts.Max(p => p.Lon)),
            Trams = [.. t.Trams.Select(x => Geo.Simplificar(x, ToleranciaMetres)
                .SelectMany(p => new[] { (int)Math.Round(p.Lat * 1e5), (int)Math.Round(p.Lon * 1e5) }).ToArray())],
        };
    }
}
