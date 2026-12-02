namespace LittleSips.Services;

public sealed record LanguageOption(string Code, string Name);

public sealed class Localizer
{
    private static readonly IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Messages =
        new Dictionary<string, IReadOnlyDictionary<string, string>>
        {
            ["en"] = new Dictionary<string, string>
            {
                ["Title"] = "Little Sips",
                ["Subtitle"] = "Bottle feeds and growth, kept gently in one place.",
                ["Feed"] = "Record a bottle",
                ["Weight"] = "Record a weight",
                ["Amount"] = "Amount (ml)",
                ["Comment"] = "Comment (optional)",
                ["SaveFeed"] = "Save bottle",
                ["Kilograms"] = "Weight (kg)",
                ["SaveWeight"] = "Save weight",
                ["Summary"] = "Last 24 hours",
                ["Bottles"] = "bottles",
                ["Bottle"] = "bottle",
                ["Total"] = "total",
                ["LatestWeight"] = "Latest weight",
                ["DailyGuide"] = "Indicative daily guide",
                ["History"] = "History",
                ["Trends"] = "Trends",
                ["Data"] = "Data and reports",
                ["Cloud"] = "Optional cloud sync",
                ["Export"] = "Export JSON",
                ["Import"] = "Import JSON",
                ["Report"] = "Share PDF report",
                ["Email"] = "Email",
                ["MagicLink"] = "Send sign-in link",
                ["Sync"] = "Sync now",
                ["SignOut"] = "Sign out",
                ["DeleteCloud"] = "Delete cloud copy",
                ["Edit"] = "Edit",
                ["Delete"] = "Delete",
                ["NoFeeds"] = "No bottle feeds yet.",
                ["NoWeights"] = "No weights yet.",
            },
            ["fr"] = new Dictionary<string, string>
            {
                ["Title"] = "Petites Gorgées", ["Subtitle"] = "Biberons et croissance, réunis en douceur.",
                ["Feed"] = "Ajouter un biberon", ["Weight"] = "Ajouter un poids", ["Amount"] = "Quantité (ml)",
                ["Comment"] = "Commentaire (facultatif)", ["SaveFeed"] = "Enregistrer", ["Kilograms"] = "Poids (kg)",
                ["SaveWeight"] = "Enregistrer le poids", ["Summary"] = "Dernières 24 heures", ["Bottles"] = "biberons",
                ["Bottle"] = "biberon",
                ["Total"] = "au total", ["LatestWeight"] = "Dernier poids", ["DailyGuide"] = "Repère quotidien indicatif",
                ["History"] = "Historique", ["Trends"] = "Tendances", ["Data"] = "Données et rapports",
                ["Cloud"] = "Synchronisation facultative", ["Export"] = "Exporter JSON", ["Import"] = "Importer JSON",
                ["Report"] = "Partager le rapport PDF", ["Email"] = "E-mail", ["MagicLink"] = "Envoyer le lien",
                ["Sync"] = "Synchroniser", ["SignOut"] = "Se déconnecter", ["Delete"] = "Supprimer",
                ["DeleteCloud"] = "Supprimer la copie cloud",
                ["Edit"] = "Modifier",
                ["NoFeeds"] = "Aucun biberon.", ["NoWeights"] = "Aucun poids.",
            },
            ["es"] = new Dictionary<string, string>
            {
                ["Title"] = "Pequeños Sorbos", ["Subtitle"] = "Biberones y crecimiento en un solo lugar.",
                ["Feed"] = "Registrar biberón", ["Weight"] = "Registrar peso", ["Amount"] = "Cantidad (ml)",
                ["Comment"] = "Comentario (opcional)", ["SaveFeed"] = "Guardar biberón", ["Kilograms"] = "Peso (kg)",
                ["SaveWeight"] = "Guardar peso", ["Summary"] = "Últimas 24 horas", ["Bottles"] = "biberones",
                ["Bottle"] = "biberón",
                ["Total"] = "total", ["LatestWeight"] = "Último peso", ["DailyGuide"] = "Guía diaria orientativa",
                ["History"] = "Historial", ["Trends"] = "Tendencias", ["Data"] = "Datos e informes",
                ["Cloud"] = "Sincronización opcional", ["Export"] = "Exportar JSON", ["Import"] = "Importar JSON",
                ["Report"] = "Compartir informe PDF", ["Email"] = "Correo", ["MagicLink"] = "Enviar enlace",
                ["Sync"] = "Sincronizar", ["SignOut"] = "Cerrar sesión", ["Delete"] = "Eliminar",
                ["DeleteCloud"] = "Eliminar copia en la nube",
                ["Edit"] = "Editar",
                ["NoFeeds"] = "Todavía no hay biberones.", ["NoWeights"] = "Todavía no hay pesos.",
            },
            ["de"] = new Dictionary<string, string>
            {
                ["Title"] = "Kleine Schlucke", ["Subtitle"] = "Fläschchen und Wachstum ruhig an einem Ort.",
                ["Feed"] = "Fläschchen eintragen", ["Weight"] = "Gewicht eintragen", ["Amount"] = "Menge (ml)",
                ["Comment"] = "Kommentar (optional)", ["SaveFeed"] = "Fläschchen speichern", ["Kilograms"] = "Gewicht (kg)",
                ["SaveWeight"] = "Gewicht speichern", ["Summary"] = "Letzte 24 Stunden", ["Bottles"] = "Fläschchen",
                ["Bottle"] = "Fläschchen",
                ["Total"] = "gesamt", ["LatestWeight"] = "Letztes Gewicht", ["DailyGuide"] = "Unverbindlicher Tageswert",
                ["History"] = "Verlauf", ["Trends"] = "Trends", ["Data"] = "Daten und Berichte",
                ["Cloud"] = "Optionale Synchronisierung", ["Export"] = "JSON exportieren", ["Import"] = "JSON importieren",
                ["Report"] = "PDF-Bericht teilen", ["Email"] = "E-Mail", ["MagicLink"] = "Anmeldelink senden",
                ["Sync"] = "Jetzt synchronisieren", ["SignOut"] = "Abmelden", ["Delete"] = "Löschen",
                ["DeleteCloud"] = "Cloud-Kopie löschen",
                ["Edit"] = "Bearbeiten",
                ["NoFeeds"] = "Noch keine Fläschchen.", ["NoWeights"] = "Noch keine Gewichte.",
            },
        };

    public IReadOnlyList<LanguageOption> Languages { get; } =
    [
        new("en", "English"),
        new("fr", "Français"),
        new("es", "Español"),
        new("de", "Deutsch"),
    ];

    public string CurrentCode { get; private set; } = ResolveInitialCode();

    public string this[string key] => Messages[CurrentCode].GetValueOrDefault(key, key);

    public void SetLanguage(string code)
    {
        if (!Messages.ContainsKey(code))
        {
            return;
        }

        CurrentCode = code;
        Preferences.Default.Set("language", code);
    }

    private static string ResolveInitialCode()
    {
        var saved = Preferences.Default.Get("language", "");
        if (Messages.ContainsKey(saved))
        {
            return saved;
        }

        var device = Thread.CurrentThread.CurrentUICulture.TwoLetterISOLanguageName;
        return Messages.ContainsKey(device) ? device : "en";
    }
}
