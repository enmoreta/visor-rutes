using System.Text.Json;
using VisorRutes.Models;

namespace VisorRutes.Services;

/// <summary>Les rutes de la carpeta triada. N'hi ha una de sola per a tota l'app.</summary>
public sealed class Biblioteca(IConfiguration config, IWebHostEnvironment entorn, ILogger<Biblioteca> log)
{
    private const double ToleranciaMetres = 5;
    private readonly Lock pany = new();
    private readonly string fitxerConfig = Path.Combine(entorn.ContentRootPath, "dades", "configuracio.json");
    private bool iniciada;

    public string Carpeta { get; private set; } = "";
    public IReadOnlyList<Ruta> Rutes { get; private set; } = [];
    public IReadOnlyList<string> Errors { get; private set; } = [];
    public int SenseTracat { get; private set; }
    public int Versio { get; private set; }
    public bool Carregant { get; private set; }
    public int Fets { get; private set; }
    public int Total { get; private set; }
    public string? Avis { get; private set; }

    public event Action? Canvi;

    /// <summary>Carrega la carpeta de l'última vegada, si encara no s'ha fet.</summary>
    public void Iniciar()
    {
        lock (pany)
        {
            if (iniciada) return;
            iniciada = true;
        }
        string? desada = null;
        try
        {
            if (File.Exists(fitxerConfig)) desada = JsonSerializer.Deserialize<Configuracio>(File.ReadAllText(fitxerConfig))?.Carpeta;
        }
        catch (Exception e) when (e is JsonException or IOException) { log.LogWarning(e, "No s'ha pogut llegir la configuració"); }
        Obrir(desada ?? config["Carpeta"] ?? "");
    }

    public void Obrir(string carpeta)
    {
        carpeta = carpeta.Trim().Trim('"');
        lock (pany)
        {
            if (Carregant) return;
            if (!Directory.Exists(carpeta))
            {
                Avis = carpeta == "" ? "Escriu la carpeta on tens les rutes." : $"No trobo la carpeta «{carpeta}».";
                if (Carpeta == "") Carpeta = carpeta;
            }
            else
            {
                Avis = null;
                Carpeta = carpeta;
                Carregant = true;
                Fets = Total = 0;
            }
        }
        Canvi?.Invoke();
        if (Carregant) _ = Task.Run(() => Carregar(carpeta));
    }

    /// <summary>Torna a llegir el fitxer d'una ruta, amb tots els punts.</summary>
    public Tracat? Sencera(int id)
    {
        var (rutes, carpeta) = (Rutes, Carpeta);
        return id >= 0 && id < rutes.Count ? Lector.Llegir(Path.Combine(carpeta, rutes[id].Fitxer)) : null;
    }

    private void Carregar(string carpeta)
    {
        try
        {
            var opcions = new EnumerationOptions { RecurseSubdirectories = true, IgnoreInaccessible = true };
            var fitxers = Directory.EnumerateFiles(carpeta, "*", opcions).Where(f => Lector.Format(f) != null).ToList();
            Total = fitxers.Count;
            Canvi?.Invoke();

            var index = IndexStrava.Llegir(carpeta);
            List<Ruta> rutes = [];
            List<string> errors = [];
            int fets = 0, sense = 0;
            Parallel.ForEach(fitxers, cami =>
            {
                var relatiu = Path.GetRelativePath(carpeta, cami).Replace('\\', '/');
                Ruta? ruta = null;
                string? error = null;
                try { ruta = Fer(relatiu, Lector.Llegir(cami), index.GetValueOrDefault(relatiu)); }
                catch (Exception e) { error = $"{relatiu}: {e.Message}"; }

                lock (rutes)
                {
                    if (ruta != null) rutes.Add(ruta);
                    else if (error != null) errors.Add(error);
                    else sense++;
                    Fets = ++fets;
                }
                if (fets % 100 == 0) Canvi?.Invoke();
            });

            rutes = [.. rutes.OrderByDescending(r => r.Data ?? DateTime.MinValue).ThenBy(r => r.Fitxer)];
            for (var i = 0; i < rutes.Count; i++) rutes[i].Id = i;
            Rutes = rutes;
            Errors = [.. errors.Order()];
            SenseTracat = sense;
            Versio++;

            Directory.CreateDirectory(Path.GetDirectoryName(fitxerConfig)!);
            File.WriteAllText(fitxerConfig, JsonSerializer.Serialize(new Configuracio(carpeta)));
        }
        catch (Exception e)
        {
            log.LogError(e, "Error carregant la carpeta");
            Avis = $"No s'ha pogut carregar la carpeta: {e.Message}";
        }
        finally
        {
            Carregant = false;
            Canvi?.Invoke();
        }
    }

    private static Ruta? Fer(string relatiu, Tracat t, FitxaStrava? fitxa)
    {
        if (t.Trams.Count == 0) return null;
        var punts = t.Trams.SelectMany(x => x).ToList();
        DateTime? inici = punts[0].Hora, final = punts[^1].Hora;
        var nom = fitxa?.Nom is { Length: > 0 } n ? n : t.Nom is { Length: > 0 } m ? m : Path.GetFileName(relatiu);
        return new Ruta
        {
            Fitxer = relatiu,
            Nom = nom,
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

    private sealed record Configuracio(string Carpeta);
}
