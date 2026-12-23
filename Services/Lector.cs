using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Xml;
using VisorRutes.Models;

namespace VisorRutes.Services;

/// <summary>Llegeix GPX, TCX i FIT, comprimits amb gzip o no.</summary>
public static class Lector
{
    private static readonly string[] Extensions = [".gpx", ".tcx", ".fit"];

    public static string? Format(string cami)
    {
        if (cami.EndsWith(".gz", StringComparison.OrdinalIgnoreCase)) cami = cami[..^3];
        var ext = Path.GetExtension(cami).ToLowerInvariant();
        return Extensions.Contains(ext) ? ext : null;
    }

    public static Tracat Llegir(string cami, byte[] dades)
    {
        dades = Descomprimir(dades);
        var t = Format(cami) == ".fit" ? Fit(dades) : Xml(dades);
        t.Trams.RemoveAll(x => x.Count < 2);
        return t;
    }

    public static byte[] Descomprimir(byte[] dades)
    {
        if (dades is not [0x1f, 0x8b, ..]) return dades;
        using var gzip = new GZipStream(new MemoryStream(dades), CompressionMode.Decompress);
        using var sortida = new MemoryStream();
        gzip.CopyTo(sortida);
        return sortida.ToArray();
    }

    private static bool Valid(double lat, double lon) =>
        Math.Abs(lat) <= 90 && Math.Abs(lon) <= 180 && (lat != 0 || lon != 0);

    private static double? Num(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) && double.IsFinite(v) ? v : null;

    private static Tracat Xml(byte[] dades)
    {
        // Els TCX de Strava comencen amb espais, i l'XML no ho permet
        var inici = 0;
        while (inici < dades.Length && dades[inici] is (byte)' ' or (byte)'\n' or (byte)'\r' or (byte)'\t') inici++;

        var t = new Tracat();
        List<Punt> tram = [];
        double? lat = null, lon = null, ele = null;
        DateTime? hora = null;
        var dinsPunt = false;
        var pares = new Stack<string>();

        // Sense espais de noms: hi ha GPX que fan servir prefixos sense declarar-los
        using var xml = new XmlTextReader(new MemoryStream(dades, inici, dades.Length - inici))
            { Namespaces = false, DtdProcessing = DtdProcessing.Ignore, XmlResolver = null };
        while (xml.Read())
        {
            if (xml.NodeType == XmlNodeType.Element)
            {
                var nom = xml.Name[(xml.Name.IndexOf(':') + 1)..];
                switch (nom)
                {
                    case "trkseg" or "rte" or "Track":
                        t.Trams.Add(tram = []);
                        break;
                    case "trkpt" or "rtept" or "Trackpoint":
                        dinsPunt = true;
                        lat = Num(xml.GetAttribute("lat"));
                        lon = Num(xml.GetAttribute("lon"));
                        ele = null;
                        hora = null;
                        break;
                    case "Activity":
                        t.Tipus ??= xml.GetAttribute("Sport");
                        break;
                }
                if (!xml.IsEmptyElement) pares.Push(nom);
                else if (nom is "trkpt" or "rtept") AcabarPunt();
            }
            else if (xml.NodeType is XmlNodeType.Text or XmlNodeType.CDATA && pares.TryPeek(out var on))
            {
                if (dinsPunt)
                    switch (on)
                    {
                        case "ele" or "AltitudeMeters": ele = Num(xml.Value); break;
                        case "LatitudeDegrees": lat = Num(xml.Value); break;
                        case "LongitudeDegrees": lon = Num(xml.Value); break;
                        case "time" or "Time":
                            if (DateTime.TryParse(xml.Value, CultureInfo.InvariantCulture,
                                DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var h)) hora = h;
                            break;
                    }
                else if (pares.Count > 1 && pares.ElementAt(1) is "trk" or "rte")
                {
                    if (on == "name") t.Nom ??= xml.Value.Trim();
                    else if (on == "type") t.Tipus ??= xml.Value.Trim();
                }
            }
            else if (xml.NodeType == XmlNodeType.EndElement)
            {
                if (pares.Pop() is "trkpt" or "rtept" or "Trackpoint") AcabarPunt();
            }
        }
        return t;

        void AcabarPunt()
        {
            dinsPunt = false;
            if (lat is { } a && lon is { } b && Valid(a, b)) tram.Add(new Punt(a, b, ele, hora));
        }
    }

    // ---- FIT: https://developer.garmin.com/fit/protocol/ ----

    private sealed record Definicio(int Missatge, bool BigEndian, (byte Num, byte Mida)[] Camps, int MidaExtra);

    private static readonly DateTime EpocaFit = new(1989, 12, 31, 0, 0, 0, DateTimeKind.Utc);

    private static Tracat Fit(byte[] d)
    {
        if (d.Length < 12 || d[8] != '.' || d[9] != 'F' || d[10] != 'I' || d[11] != 'T')
            throw new InvalidDataException("No és un fitxer FIT");

        var t = new Tracat();
        List<Punt> tram = [];
        t.Trams.Add(tram);
        var defs = new Definicio?[16];
        int i = d[0];
        var final = (int)Math.Min(d.Length, i + (long)BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(4)));
        uint ultimaHora = 0;

        while (i < final)
        {
            var cap = d[i++];
            var comprimida = (cap & 0x80) != 0;
            if (!comprimida && (cap & 0x40) != 0)
            {
                // Definició: diu quins camps tindran els missatges d'aquest tipus local
                if (i + 5 > final) break;
                var big = d[i + 1] == 1;
                var missatge = big ? BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(i + 2)) : BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(i + 2));
                int n = d[i + 4];
                i += 5;
                if (i + n * 3 > final) break;
                var camps = new (byte, byte)[n];
                for (var c = 0; c < n; c++, i += 3) camps[c] = (d[i], d[i + 1]);
                var extra = 0;
                if ((cap & 0x20) != 0)
                {
                    if (i >= final) break;
                    int nd = d[i++];
                    if (i + nd * 3 > final) break;
                    for (var c = 0; c < nd; c++, i += 3) extra += d[i + 1];
                }
                defs[cap & 0x0f] = new Definicio(missatge, big, camps, extra);
                continue;
            }

            var def = defs[comprimida ? (cap >> 5) & 3 : cap & 0x0f];
            if (def is null || i + def.Camps.Sum(c => c.Mida) + def.MidaExtra > final) break;

            int? lat = null, lon = null;
            double? ele = null;
            uint? hora = null;
            if (comprimida)
            {
                var desfas = (uint)cap & 0x1f;
                ultimaHora += (desfas - ultimaHora) & 0x1f;
                hora = ultimaHora;
            }
            foreach (var (num, mida) in def.Camps)
            {
                var camp = d.AsSpan(i, mida);
                i += mida;
                if (num == 253 && mida == 4 && U32(camp) is var h && h != uint.MaxValue) hora = ultimaHora = h;
                if (def.Missatge == 20)
                {
                    if (num == 0 && mida == 4 && (int)U32(camp) is var a && a != int.MaxValue) lat = a;
                    else if (num == 1 && mida == 4 && (int)U32(camp) is var b && b != int.MaxValue) lon = b;
                    else if (num == 2 && mida == 2 && U16(camp) is var e && e != ushort.MaxValue) ele ??= e / 5.0 - 500;
                    else if (num == 78 && mida == 4 && U32(camp) is var f && f != uint.MaxValue) ele = f / 5.0 - 500;
                }
                else if (def.Missatge == 18 && num == 5 && mida == 1)
                    t.Tipus ??= camp[0] switch { 1 => "Run", 2 => "Ride", 5 => "Swim", 11 => "Walk", 13 => "Alpine Ski", 17 => "Hike", _ => null };
            }
            i += def.MidaExtra;

            if (def.Missatge == 20 && lat is { } la && lon is { } lo)
            {
                const double graus = 180.0 / 2147483648.0;
                if (Valid(la * graus, lo * graus))
                    tram.Add(new Punt(la * graus, lo * graus, ele, hora is { } s ? EpocaFit.AddSeconds(s) : null));
            }

            uint U32(ReadOnlySpan<byte> s) => def.BigEndian ? BinaryPrimitives.ReadUInt32BigEndian(s) : BinaryPrimitives.ReadUInt32LittleEndian(s);
            ushort U16(ReadOnlySpan<byte> s) => def.BigEndian ? BinaryPrimitives.ReadUInt16BigEndian(s) : BinaryPrimitives.ReadUInt16LittleEndian(s);
        }
        return t;
    }
}
