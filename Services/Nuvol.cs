using System.IO.Compression;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.JSInterop;
using VisorRutes.Models;

namespace VisorRutes.Services;

/// <summary>Un error que es pot ensenyar tal com és.</summary>
public class NuvolException(string missatge, bool passatger = false) : Exception(missatge)
{
    /// <summary>Tornant-ho a provar d'aquí a una mica pot anar bé.</summary>
    public bool Passatger => passatger;
}

public sealed class JaDesadaException() : NuvolException("Aquesta ruta ja la tens desada.");

/// <summary>N'hi ha una de desada que sembla la mateixa sortida, d'un altre fitxer.</summary>
public sealed class SemblantException(Ruta altra) : NuvolException(
    $"Sembla que aquesta sortida ja la tens: «{altra.Nom}», del {altra.Data:d/M/yyyy} a les {altra.Data:H:mm} ({altra.Metres / 1000:N2} km). Si la deses igualment, les seves passades comptaran dues vegades.");

/// <summary>El que es pot editar d'una ruta desada.</summary>
public sealed record DadesRuta(string Nom, string Tipus, DateTime? Data, string Notes);

/// <summary>
/// Les rutes desades a Supabase. La URL i la clau són públiques per disseny: qui pot veure què
/// ho decideixen les regles de la base de dades (supabase/*.sql).
/// </summary>
public sealed partial class Nuvol(HttpClient http, IConfiguration config, IJSRuntime js)
{
    private const string ClauSessio = "sessio-visor-rutes";
    private const int PerPagina = 500;
    private const string Camps = "id,nom,tipus,data,metres,pujada,temps_s,notes,fitxer,empremta,tracat,buscada";   // tot menys els punts, que ocupen molt
    private readonly string url = (config["Supabase:Url"] ?? "").TrimEnd('/'), clau = config["Supabase:Clau"] ?? "";
    private readonly SemaphoreSlim torn = new(1, 1);
    private Sessio? sessio;

    public bool Configurat => url != "" && clau != "";
    public string? Correu => sessio?.Correu;

    private sealed record Sessio(string Acces, string Renovacio, DateTime Caduca, string UsuariId, string Correu);

    private sealed record RespostaAuth(
        [property: JsonPropertyName("access_token")] string Acces,
        [property: JsonPropertyName("refresh_token")] string Renovacio,
        [property: JsonPropertyName("expires_in")] int Segons,
        [property: JsonPropertyName("user")] UsuariAuth Usuari);

    private sealed record UsuariAuth([property: JsonPropertyName("id")] string Id, [property: JsonPropertyName("email")] string? Correu);

    private sealed record Fila(
        [property: JsonPropertyName("id")] Guid Id,
        [property: JsonPropertyName("nom")] string Nom,
        [property: JsonPropertyName("tipus")] string Tipus,
        [property: JsonPropertyName("data")] DateTimeOffset? Data,
        [property: JsonPropertyName("metres")] double Metres,
        [property: JsonPropertyName("pujada")] double? Pujada,
        [property: JsonPropertyName("temps_s")] double? Temps,
        [property: JsonPropertyName("notes")] string Notes,
        [property: JsonPropertyName("fitxer")] string Fitxer,
        [property: JsonPropertyName("empremta")] string Empremta,
        [property: JsonPropertyName("tracat")] int[][] Tracat,
        [property: JsonPropertyName("buscada")] bool Buscada);

    private sealed record FilaFitxer([property: JsonPropertyName("id")] Guid Id, [property: JsonPropertyName("fitxer")] string Fitxer);

    // ---- Sessió ----

    public async Task Recuperar()
    {
        if (!Configurat) return;
        try
        {
            if (await js.InvokeAsync<string?>("localStorage.getItem", ClauSessio) is { } desada)
                sessio = JsonSerializer.Deserialize<Sessio>(desada);
        }
        catch (JsonException) { }
    }

    public async Task Entrar(string correu, string contrasenya)
    {
        using var r = await Enviar(new HttpRequestMessage(HttpMethod.Post, $"{url}/auth/v1/token?grant_type=password")
            { Content = JsonContent.Create(new { email = correu.Trim(), password = contrasenya }) }, null);
        if (r.StatusCode == HttpStatusCode.BadRequest) throw new NuvolException("El correu o la contrasenya no són correctes.");
        await Comprovar(r);
        await Desar((await r.Content.ReadFromJsonAsync<RespostaAuth>())!);
    }

    public async Task Sortir()
    {
        var acces = sessio?.Acces;
        await Oblidar();
        // Encara que no hi hagi connexió, en aquest navegador la sessió ja està tancada
        try { using var _ = await Enviar(new HttpRequestMessage(HttpMethod.Post, $"{url}/auth/v1/logout?scope=local"), acces); }
        catch (NuvolException) { }
    }

    private async Task Desar(RespostaAuth r)
    {
        sessio = new Sessio(r.Acces, r.Renovacio, DateTime.UtcNow.AddSeconds(r.Segons), r.Usuari.Id, r.Usuari.Correu ?? "");
        await js.InvokeVoidAsync("localStorage.setItem", ClauSessio, JsonSerializer.Serialize(sessio));
    }

    private async Task Oblidar()
    {
        sessio = null;
        await js.InvokeVoidAsync("localStorage.removeItem", ClauSessio);
    }

    /// <summary>El permís d'accés dura una hora; si està a punt de caducar, el renova.</summary>
    private async Task<Sessio> Vigent()
    {
        await torn.WaitAsync();
        try
        {
            if (sessio is not { } s) throw new NuvolException("Has d'entrar per fer això.");
            if (s.Caduca > DateTime.UtcNow.AddMinutes(1)) return s;
            using var r = await Enviar(new HttpRequestMessage(HttpMethod.Post, $"{url}/auth/v1/token?grant_type=refresh_token")
                { Content = JsonContent.Create(new { refresh_token = s.Renovacio }) }, null);
            if (r.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                await Oblidar();
                throw new NuvolException("La sessió ha caducat. Torna a entrar.");
            }
            await Comprovar(r);
            await Desar((await r.Content.ReadFromJsonAsync<RespostaAuth>())!);
            return sessio!;
        }
        finally { torn.Release(); }
    }

    // ---- Rutes ----

    public async Task<List<Ruta>> Llistar()
    {
        List<Ruta> rutes = [];
        for (;;)
        {
            var files = await Demanar<Fila[]>(HttpMethod.Get, $"/rest/v1/rutes?select={Camps}&order=creat,id&limit={PerPagina}&offset={rutes.Count}");
            rutes.AddRange(files!.Select(Passar));
            if (files!.Length < PerPagina) return rutes;
        }
    }

    /// <summary>Puja el fitxer i en crea la fitxa. <paramref name="jaHiEs"/> diu si una empremta ja és entre les desades; <paramref name="semblant"/>, si n'hi ha una que sembla la mateixa sortida.</summary>
    public async Task<Ruta> Afegir(Ruta r, DadesRuta d, byte[] contingut, Func<string, bool> jaHiEs, Func<Ruta?> semblant)
    {
        var original = Lector.Descomprimir(contingut);
        var empremta = Convert.ToHexStringLower(SHA256.HashData(original));
        if (jaHiEs(empremta)) throw new JaDesadaException();
        if (semblant() is { } altra) throw new SemblantException(altra);
        var punts = Compacte.Codificar(Lector.Llegir(r.Fitxer, original));
        var s = await Vigent();

        var id = Guid.NewGuid();
        var cos = new ByteArrayContent(Comprimir(original));
        cos.Headers.ContentType = new MediaTypeHeaderValue("application/gzip");
        await Demanar<JsonElement>(HttpMethod.Post, Objecte(s, id), cos);
        try
        {
            var nom = Path.GetFileName(r.Fitxer);
            var files = await Demanar<Fila[]>(HttpMethod.Post, $"/rest/v1/rutes?select={Camps}", JsonContent.Create(new
            {
                id, nom = d.Nom.Trim(), tipus = d.Tipus, data = Utc(d.Data), metres = r.Metres, pujada = r.Pujada,
                temps_s = r.Temps?.TotalSeconds, notes = d.Notes.Trim(), fitxer = nom, empremta, tracat = r.Trams, punts,
            }), true);
            return Passar(files![0]);
        }
        catch
        {
            // Sense fitxa, el fitxer es quedaria perdut al magatzem
            try { await Demanar<JsonElement>(HttpMethod.Delete, Objecte(s, id)); } catch (NuvolException) { }
            throw;
        }
    }

    public async Task<Ruta> Canviar(Ruta r, DadesRuta d)
    {
        var files = await Demanar<Fila[]>(HttpMethod.Patch, $"/rest/v1/rutes?id=eq.{r.NuvolId}&select={Camps}",
            JsonContent.Create(new { nom = d.Nom.Trim(), tipus = d.Tipus, data = Utc(d.Data), notes = d.Notes.Trim() }), true);
        return files is [var f] ? Passar(f) : throw new NuvolException("Aquesta ruta ja no existeix.");
    }

    public async Task Esborrar(Ruta r)
    {
        var s = await Vigent();
        await Demanar<JsonElement>(HttpMethod.Delete, $"/rest/v1/rutes?id=eq.{r.NuvolId}");
        await Demanar<JsonElement>(HttpMethod.Delete, Objecte(s, r.NuvolId!.Value));
    }

    /// <summary>Calcula els punts de les rutes que es van desar abans que hi hagués aquesta columna.</summary>
    public async Task CompletarPunts()
    {
        foreach (var f in (await Demanar<FilaFitxer[]>(HttpMethod.Get, "/rest/v1/rutes?select=id,fitxer&punts=is.null&limit=100"))!)
        {
            var punts = Compacte.Codificar(Lector.Llegir(f.Fitxer, await Baixar(f.Id)));
            await Demanar<JsonElement>(HttpMethod.Patch, $"/rest/v1/rutes?id=eq.{f.Id}", JsonContent.Create(new { punts }));
        }
    }

    public async Task<byte[]> Baixar(Guid id)
    {
        var s = await Vigent();
        using var resposta = await Enviar(new HttpRequestMessage(HttpMethod.Get, url + Objecte(s, id)), s.Acces);
        await Comprovar(resposta);
        return await resposta.Content.ReadAsByteArrayAsync();
    }

    private static string Objecte(Sessio s, Guid id) => $"/storage/v1/object/rutes/{s.UsuariId}/{id}.gz";

    // Les dates de l'app són hora local; a la base de dades hi van en UTC
    private static DateTime? Utc(DateTime? d) => d is { } x ? DateTime.SpecifyKind(x, DateTimeKind.Local).ToUniversalTime() : null;

    private static Ruta Passar(Fila f) => new()
    {
        Id = 0,
        NuvolId = f.Id,
        Fitxer = f.Fitxer,
        Nom = f.Nom,
        Tipus = f.Tipus,
        Data = f.Data?.LocalDateTime,
        Metres = f.Metres,
        Pujada = f.Pujada,
        Temps = f.Temps is { } t ? TimeSpan.FromSeconds(t) : null,
        Notes = f.Notes,
        Empremta = f.Empremta,
        Buscada = f.Buscada,
        Trams = f.Tracat,
        Limits = Zona.De(f.Tracat),
    };

    private static byte[] Comprimir(byte[] dades)
    {
        using var sortida = new MemoryStream();
        using (var gzip = new GZipStream(sortida, CompressionLevel.Optimal)) gzip.Write(dades);
        return sortida.ToArray();
    }

    // ---- Peticions ----

    private async Task<T?> Demanar<T>(HttpMethod metode, string cami, HttpContent? cos = null, bool tornar = false, string? prefer = null)
    {
        var s = await Vigent();
        var p = new HttpRequestMessage(metode, url + cami) { Content = cos };
        if (tornar) prefer = "return=representation";
        if (prefer != null) p.Headers.Add("Prefer", prefer);
        using var r = await Enviar(p, s.Acces);
        await Comprovar(r);
        var text = await r.Content.ReadAsStringAsync();
        return text == "" ? default : JsonSerializer.Deserialize<T>(text);
    }

    private async Task<HttpResponseMessage> Enviar(HttpRequestMessage p, string? acces)
    {
        p.Headers.Add("apikey", clau);
        if (acces != null) p.Headers.Authorization = new AuthenticationHeaderValue("Bearer", acces);
        try { return await http.SendAsync(p); }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            throw new NuvolException("No s'ha pogut connectar amb Supabase. Mira la connexió, o si el projecte està en pausa.", true);
        }
    }

    private static async Task Comprovar(HttpResponseMessage r)
    {
        if (r.IsSuccessStatusCode) return;
        var text = await r.Content.ReadAsStringAsync();
        if (r.StatusCode == HttpStatusCode.Conflict) throw new JaDesadaException();
        throw new NuvolException(r.StatusCode switch
        {
            HttpStatusCode.TooManyRequests => "Massa intents seguits. Espera una mica i torna-ho a provar.",
            HttpStatusCode.RequestEntityTooLarge => "El fitxer és massa gros.",
            _ => $"Supabase ha respost un error ({(int)r.StatusCode}): {(text.Length > 200 ? text[..200] : text)}",
        }, r.StatusCode == HttpStatusCode.TooManyRequests || (int)r.StatusCode >= 500);
    }
}
