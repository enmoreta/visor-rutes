using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using VisorRutes.Models;

namespace VisorRutes.Services;

// Els camins i les passades (supabase/03-camins.sql)
public sealed partial class Nuvol
{
    private const string CampsPassada = "cami_id,ruta_id,ordre,inici,temps_s,metres";

    private sealed record FilaCami(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("nom")] string Nom,
        [property: JsonPropertyName("punts")] string Punts,
        [property: JsonPropertyName("primer")] int Primer,
        [property: JsonPropertyName("ultim")] int Ultim,
        [property: JsonPropertyName("marge")] int Marge,
        [property: JsonPropertyName("revisat")] bool Revisat);

    private sealed record FilaPassada(
        [property: JsonPropertyName("cami_id")] Guid Cami,
        [property: JsonPropertyName("ruta_id")] Guid Ruta,
        [property: JsonPropertyName("ordre")] int Ordre,
        [property: JsonPropertyName("inici")] DateTimeOffset? Inici,
        [property: JsonPropertyName("temps_s")] double? Temps,
        [property: JsonPropertyName("metres")] double Metres);

    private sealed record FilaPunts([property: JsonPropertyName("id")] Guid Id, [property: JsonPropertyName("punts")] string? Punts);

    public async Task<List<Cami>> LlistarCamins() =>
        [.. (await Demanar<FilaCami[]>(HttpMethod.Get, "/rest/v1/camins?select=id,nom,punts,primer,ultim,marge,revisat&order=creat,id"))!.Select(f => new Cami
        {
            Id = f.Id, Nom = f.Nom, Punts = Compacte.Descodificar(f.Punts).Trams[0],
            Primer = f.Primer, Ultim = f.Ultim, Marge = f.Marge, Revisat = f.Revisat,
        })];

    public async Task<List<PassadaDesada>> LlistarPassades()
    {
        List<PassadaDesada> passades = [];
        for (;;)
        {
            var files = (await Demanar<FilaPassada[]>(HttpMethod.Get,
                $"/rest/v1/passades?select={CampsPassada}&order=cami_id,ruta_id,ordre&limit={PerPagina}&offset={passades.Count}"))!;
            passades.AddRange(files.Select(f => new PassadaDesada(f.Cami, f.Ruta, f.Ordre, f.Inici?.LocalDateTime,
                f.Temps is { } t ? TimeSpan.FromSeconds(t) : null, f.Metres)));
            if (files.Length < PerPagina) return passades;
        }
    }

    public Task AfegirCami(Cami c)
    {
        var t = new Tracat();
        t.Trams.Add(c.Punts);
        return Demanar<JsonElement>(HttpMethod.Post, "/rest/v1/camins", JsonContent.Create(new
        {
            id = c.Id, nom = c.Nom, punts = Compacte.Codificar(t), primer = c.Primer, ultim = c.Ultim, marge = c.Marge,
        }));
    }

    public Task CanviarCami(Cami c) => Demanar<JsonElement>(HttpMethod.Patch, $"/rest/v1/camins?id=eq.{c.Id}",
        JsonContent.Create(new { nom = c.Nom, primer = c.Primer, ultim = c.Ultim, marge = c.Marge, revisat = c.Revisat }));

    public Task EsborrarCami(Guid id) => Demanar<JsonElement>(HttpMethod.Delete, $"/rest/v1/camins?id=eq.{id}");

    public Task EsborrarPassades(Guid cami) => Demanar<JsonElement>(HttpMethod.Delete, $"/rest/v1/passades?cami_id=eq.{cami}");

    /// <summary>Les que ja hi són es deixen com estan.</summary>
    public async Task AfegirPassades(IReadOnlyList<PassadaDesada> passades)
    {
        foreach (var tros in passades.Chunk(PerPagina))
        {
            try
            {
                await Demanar<JsonElement>(HttpMethod.Post, "/rest/v1/passades?on_conflict=cami_id,ruta_id,ordre", JsonContent.Create(tros.Select(p => new
                {
                    cami_id = p.CamiId, ruta_id = p.RutaId, ordre = p.Ordre, inici = Utc(p.Inici), temps_s = p.Temps?.TotalSeconds, metres = p.Metres,
                })), prefer: "resolution=ignore-duplicates");
            }
            catch (JaDesadaException) { throw new NuvolException("Hi ha rutes o camins que ja no existeixen. Recarrega la pàgina."); }
        }
    }

    public async Task MarcarBuscades(IEnumerable<Guid> rutes)
    {
        foreach (var tros in rutes.Chunk(100))
            await Demanar<JsonElement>(HttpMethod.Patch, $"/rest/v1/rutes?id=in.({string.Join(',', tros)})", JsonContent.Create(new { buscada = true }));
    }

    /// <summary>Tots els punts d'unes quantes rutes, en format compacte.</summary>
    public async Task<Dictionary<Guid, string>> BaixarPunts(IEnumerable<Guid> rutes) =>
        (await Demanar<FilaPunts[]>(HttpMethod.Get, $"/rest/v1/rutes?select=id,punts&id=in.({string.Join(',', rutes)})"))!
            .Where(f => f.Punts != null).ToDictionary(f => f.Id, f => f.Punts!);
}
