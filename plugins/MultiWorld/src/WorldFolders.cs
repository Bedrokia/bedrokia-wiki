using System.Text.Json;
using System.Text.RegularExpressions;

namespace MultiWorld;

/// <summary>Erreur à montrer telle quelle au joueur.</summary>
public sealed class WorldError(string message) : Exception(message);

/// <summary>Les dossiers de mondes sur le disque. Aucune méthode ne touche au jeu : utilisable hors du fil du jeu.</summary>
public sealed class WorldFolders(string root)
{
    public static readonly string[] Generators = ["normal", "flat", "void", "nether"];

    // Le point est interdit dans un nom : ces dossiers ne peuvent pas être visés par une commande.
    private const string Temp = ".mw-";

    // \z et pas $ (qui accepte un retour à la ligne final) ; noms réservés par Windows exclus.
    public static bool IsValid(string name) =>
        Regex.IsMatch(name, @"\A(?!(?:con|prn|aux|nul|com[0-9]|lpt[0-9])\z)[A-Za-z0-9_-]{1,32}\z", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    private static string Check(string name) =>
        IsValid(name) ? name : throw new WorldError("Nom de monde invalide : lettres, chiffres, _ et -, 32 caractères au plus.");

    public string PathOf(string name) => Path.Combine(root, Check(name));

    public List<string> List() => !Directory.Exists(root) ? [] :
        [.. Directory.GetDirectories(root).Where(d => File.Exists(Path.Combine(d, "level.json"))).Select(d => Path.GetFileName(d)!)
            .Where(IsValid).Order(StringComparer.OrdinalIgnoreCase)];

    /// <summary>Le nom exact d'un monde existant (majuscules ignorées).</summary>
    public string Find(string name)
    {
        Check(name);
        var all = List();
        return all.Find(w => w == name) ?? all.Find(w => w.Equals(name, StringComparison.OrdinalIgnoreCase))
            ?? throw new WorldError($"Le monde « {name} » n'existe pas.");
    }

    /// <summary>Refuse un nom déjà pris par n'importe quel dossier ou fichier, monde ou non.</summary>
    public void RequireFree(string name)
    {
        Check(name);
        if (Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any(e => name.Equals(Path.GetFileName(e), StringComparison.OrdinalIgnoreCase)))
            throw new WorldError($"« {name} » existe déjà.");
    }

    public void Create(string name, long? seed, string generator) => Build(name, temp =>
    {
        new WorldSettings { Generator = generator }.Save(temp);
        World.OpenOrCreate(temp, seed);
    });

    public void Duplicate(string source, string name)
    {
        var from = PathOf(source);
        Build(name, temp => Copy(from, temp));
    }

    public void Rename(string name, string newName)
    {
        RequireFree(newName);
        Directory.Move(PathOf(name), PathOf(newName));
    }

    public void Delete(string name)
    {
        // Déplacé d'abord : un arrêt au milieu ne laisse pas un monde à moitié effacé dans la liste.
        var trash = TempPath();
        Directory.Move(PathOf(name), trash);
        Directory.Delete(trash, recursive: true);
    }

    /// <summary>Restes d'une création, copie ou suppression interrompue par un arrêt.</summary>
    public void CleanTemp()
    {
        if (Directory.Exists(root))
            foreach (var folder in Directory.GetDirectories(root, Temp + "*"))
                Directory.Delete(folder, recursive: true);
    }

    public (long Seed, long Time, int X, int Y, int Z, string Generator, int Chunks) Info(string name)
    {
        var folder = PathOf(name);
        using var level = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "level.json")));
        var data = level.RootElement;
        var chunks = Path.Combine(folder, "chunks");
        return (data.GetProperty("Seed").GetInt64(), data.GetProperty("Time").GetInt64(),
            data.GetProperty("SpawnX").GetInt32(), data.GetProperty("SpawnY").GetInt32(), data.GetProperty("SpawnZ").GetInt32(),
            WorldSettings.LoadOrCreate(folder).Generator,
            Directory.Exists(chunks) ? Directory.EnumerateFiles(chunks, "*.nxc").Count() : 0);
    }

    // Le monde n'apparaît sous son nom qu'une fois complet.
    private void Build(string name, Action<string> fill)
    {
        RequireFree(name);
        var temp = TempPath();
        try
        {
            fill(temp);
            RequireFree(name);
            Directory.Move(temp, PathOf(name));
        }
        catch
        {
            if (Directory.Exists(temp))
                Directory.Delete(temp, recursive: true);
            throw;
        }
    }

    private string TempPath() => Path.Combine(root, Temp + Guid.NewGuid().ToString("N"));

    private static void Copy(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            if (!file.EndsWith(".tmp", StringComparison.Ordinal)) // écriture en cours du serveur
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
            Copy(folder, Path.Combine(to, Path.GetFileName(folder)));
    }
}
