using System.Globalization;
using System.Text;

namespace VisorRutes.Services;

public sealed record FitxaStrava(string Nom, string Tipus, DateTime? Data, double? Metres, double? Pujada, TimeSpan? Temps);

/// <summary>L'activities.csv de l'exportació de Strava: el nom, el tipus i les xifres de cada fitxer.</summary>
public static class IndexStrava
{
    public static Dictionary<string, FitxaStrava> Llegir(string carpeta)
    {
        var index = new Dictionary<string, FitxaStrava>(StringComparer.OrdinalIgnoreCase);
        var cami = Path.Combine(carpeta, "activities.csv");
        if (!File.Exists(cami)) return index;

        var files = Csv(File.ReadAllText(cami));
        if (files.Count == 0) return index;
        // Hi ha columnes repetides: «Distance» surt primer en km i després en metres
        var cap = files[0];
        int fitxer = cap.IndexOf("Filename"), nom = cap.IndexOf("Activity Name"), tipus = cap.IndexOf("Activity Type"),
            data = cap.IndexOf("Activity Date"), metres = cap.LastIndexOf("Distance"), pujada = cap.IndexOf("Elevation Gain"),
            temps = cap.IndexOf("Moving Time");
        if (fitxer < 0) return index;

        foreach (var f in files.Skip(1))
        {
            if (Camp(f, fitxer) is not { Length: > 0 } clau) continue;
            // Les dates van en UTC, i entre l'hora i AM/PM hi pot haver un espai especial
            DateTime? quan = DateTime.TryParse(Camp(f, data)?.Replace('\u202f', ' '), CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal, out var d) ? d : null;
            index[clau.Replace('\\', '/')] = new FitxaStrava(Camp(f, nom) ?? "", Camp(f, tipus) ?? "", quan,
                Num(Camp(f, metres)), Num(Camp(f, pujada)), Num(Camp(f, temps)) is { } s ? TimeSpan.FromSeconds(s) : null);
        }
        return index;
    }

    private static string? Camp(List<string> f, int i) => i >= 0 && i < f.Count ? f[i] : null;

    private static double? Num(string? s) =>
        double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : null;

    // Els camps entre cometes poden tenir comes i salts de línia
    private static List<List<string>> Csv(string text)
    {
        List<List<string>> files = [];
        List<string> fila = [];
        var camp = new StringBuilder();
        var cometes = false;
        for (var i = 0; i < text.Length; i++)
        {
            var c = text[i];
            if (cometes)
            {
                if (c != '"') camp.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { camp.Append('"'); i++; }
                else cometes = false;
            }
            else if (c == '"') cometes = true;
            else if (c == ',') { fila.Add(camp.ToString()); camp.Clear(); }
            else if (c == '\n') { fila.Add(camp.ToString()); camp.Clear(); files.Add(fila); fila = []; }
            else if (c != '\r') camp.Append(c);
        }
        if (camp.Length > 0 || fila.Count > 0) { fila.Add(camp.ToString()); files.Add(fila); }
        return files;
    }
}
