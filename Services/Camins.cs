using System.Diagnostics;
using VisorRutes.Models;

namespace VisorRutes.Services;

/// <summary>Rutes que fan gairebé tot el camí però no l'acaben, i fins on hi arriba la majoria.</summary>
public sealed record GairebePassen(int Rutes, double Metres);

/// <summary>Els camins desats i les seves passades. Busca les que falten i les desa.</summary>
public sealed class Camins(Nuvol nuvol, Biblioteca biblioteca)
{
    private const int PerBaixar = 50;
    private List<Cami> camins = [];
    private List<PassadaDesada> passades = [];
    private readonly Dictionary<Guid, string> punts = [];     // els que ja s'han baixat en aquesta sessió
    private readonly Dictionary<Guid, GairebePassen> gairebe = [];
    private bool tornar;
    private int vegada;                                       // canvia en sortir: el que estava a mitges ja no compta

    public IReadOnlyList<Cami> Tots => camins;
    public bool Buscant { get; private set; }
    public string Buscat { get; private set; } = "";
    public int Fets { get; private set; }
    public int Total { get; private set; }

    public IEnumerable<PassadaDesada> De(Cami c) => passades.Where(p => p.CamiId == c.Id);
    public IEnumerable<PassadaDesada> De(Ruta r) => passades.Where(p => p.RutaId == r.NuvolId);
    public GairebePassen? NoAcaben(Cami c) => gairebe.GetValueOrDefault(c.Id);

    public async Task Carregar()
    {
        var v = vegada;
        var (c, p) = (await nuvol.LlistarCamins(), await nuvol.LlistarPassades());
        if (v != vegada) return;
        (camins, passades) = (c, p);
    }

    public void Buidar()
    {
        vegada++;
        (camins, passades) = ([], []);
        punts.Clear();
        gairebe.Clear();
    }

    public async Task Afegir(Cami c)
    {
        await nuvol.AfegirCami(c);
        camins.Add(c);
    }

    /// <summary>Si ha canviat el recorregut o el marge, caldrà tornar-lo a buscar a totes les rutes.</summary>
    public async Task Canviar(Cami c)
    {
        var i = camins.FindIndex(x => x.Id == c.Id);
        var abans = camins[i];
        if ((abans.Primer, abans.Ultim, abans.Marge) != (c.Primer, c.Ultim, c.Marge)) c = c with { Revisat = false };
        await nuvol.CanviarCami(c);
        camins[i] = c;
        if (c.Revisat) return;
        passades.RemoveAll(p => p.CamiId == c.Id);
        gairebe.Remove(c.Id);
    }

    public async Task Esborrar(Cami c)
    {
        await nuvol.EsborrarCami(c.Id);
        camins.RemoveAll(x => x.Id == c.Id);
        passades.RemoveAll(p => p.CamiId == c.Id);
    }

    /// <summary>S'ha esborrat una ruta: a la base de dades, les seves passades ja han marxat soles.</summary>
    public void Oblidar(Ruta r) => passades.RemoveAll(p => p.RutaId == r.NuvolId);

    /// <summary>
    /// Busca els camins nous a totes les rutes, i tots els camins a les rutes noves. El que ja està fet queda marcat
    /// a la base de dades: si es talla, la propera vegada continua.
    /// </summary>
    public async Task BuscarPendents(Func<Task> progres)
    {
        if (Buscant) { tornar = true; return; }
        Buscant = true;
        var v = vegada;
        try
        {
            do
            {
                tornar = false;
                if (camins.Count == 0) return;
                var rutes = biblioteca.Rutes.Where(r => r.NuvolId != null).ToList();
                var noves = rutes.Where(r => !r.Buscada).ToList();
                var coneguts = camins.Where(c => c.Revisat).ToList();

                foreach (var c in camins.Where(c => !c.Revisat).ToList())
                {
                    Buscat = $"Buscant «{c.Nom}»";
                    var (trobades, lluny) = await Buscar([c], rutes, v, progres);
                    if (v != vegada) return;
                    if (!camins.Contains(c)) continue;
                    await nuvol.EsborrarPassades(c.Id);       // potser n'hi havia d'un intent a mitges
                    await nuvol.AfegirPassades(trobades);
                    await nuvol.CanviarCami(c with { Revisat = true });
                    if (v != vegada) return;
                    c.Revisat = true;
                    passades.RemoveAll(p => p.CamiId == c.Id);
                    passades.AddRange(trobades);
                    // Si moltes rutes es perden just al final, segurament és que el camí acaba en un mal lloc
                    if (lluny.Count >= 3 && lluny.Count * 5 >= trobades.Count)
                        gairebe[c.Id] = new GairebePassen(lluny.Count, Math.Floor(lluny.Order().ElementAt(lluny.Count / 10) / 5) * 5);
                }
                if (noves.Count == 0) continue;
                if (coneguts.Count > 0)
                {
                    Buscat = "Buscant els teus camins a les rutes noves";
                    var (trobades, _) = await Buscar(coneguts, noves, v, progres);
                    if (v != vegada) return;
                    await nuvol.AfegirPassades(trobades);
                    if (v != vegada) return;
                    passades = [.. passades.Concat(trobades).DistinctBy(p => (p.CamiId, p.RutaId, p.Ordre))];
                }
                await nuvol.MarcarBuscades(noves.Select(r => r.NuvolId!.Value));
                foreach (var r in noves) r.Buscada = true;
            } while (tornar && v == vegada);
        }
        finally { Buscant = false; }
    }

    private async Task<(List<PassadaDesada> Trobades, List<double> Lluny)> Buscar(List<Cami> quins, List<Ruta> rutes, int v, Func<Task> progres)
    {
        List<PassadaDesada> trobades = [];
        List<double> lluny = [];
        var cercadors = quins.Select(c => (Cami: c, Cercador: new CercadorCamins(c.Tros, c.Marge))).ToList();
        var feina = rutes.Select(r => (Ruta: r, Quins: cercadors.Where(c => c.Cercador.PotPassar(r)).ToList())).Where(f => f.Quins.Count > 0).ToList();
        (Fets, Total) = (0, feina.Count);
        await progres();
        var rellotge = Stopwatch.StartNew();
        foreach (var tros in feina.Chunk(PerBaixar))
        {
            if (tros.Select(f => f.Ruta.NuvolId!.Value).Where(id => !punts.ContainsKey(id)).ToList() is { Count: > 0 } falten)
                foreach (var (id, p) in await nuvol.BaixarPunts(falten)) punts[id] = p;
            foreach (var (ruta, seus) in tros)
            {
                if (v != vegada) return ([], []);
                var id = ruta.NuvolId!.Value;
                if (punts.TryGetValue(id, out var compacte))
                {
                    var t = Compacte.Descodificar(compacte);
                    foreach (var (cami, cercador) in seus)
                    {
                        var p = cercador.Buscar(t, out var finsOn);
                        if (p.Count == 0 && finsOn >= cercador.Llargada * CercadorCamins.GairebeTot) lluny.Add(finsOn);
                        trobades.AddRange(p.Select((x, i) => new PassadaDesada(cami.Id, id, i, x.Inici?.ToLocalTime(), x.Temps, x.Metres)));
                    }
                }
                Fets++;
                // Només hi ha un fil: de tant en tant cal deixar que la pantalla es refresqui
                if (rellotge.ElapsedMilliseconds < 200) continue;
                await progres();
                await Task.Delay(1);
                rellotge.Restart();
            }
        }
        return (trobades, lluny);
    }
}
