using System.Text.Json;
using System.Text.Json.Serialization;

namespace WorldGuard;

/// <summary>Un cuboïde protégé, bornes comprises. Les noms de joueurs sont en minuscules (<see cref="Regions.Key"/>).</summary>
public sealed class Region
{
    [JsonIgnore] public string Id = "";
    [JsonIgnore] public Region? Parent;
    [JsonPropertyName("Parent")] public string? ParentId { get; set; }
    public int[] Min { get; set; } = [0, 0, 0];
    public int[] Max { get; set; } = [0, 0, 0];
    public int Priority { get; set; }
    public HashSet<string> Owners { get; set; } = [];
    public HashSet<string> Members { get; set; } = [];
    public Dictionary<string, string> Flags { get; set; } = [];

    [JsonIgnore] public bool IsGlobal => Id == Regions.GlobalId;

    public bool Contains(int x, int y, int z) =>
        x >= Min[0] && x <= Max[0] && y >= Min[1] && y <= Max[1] && z >= Min[2] && z <= Max[2];

    public bool Overlaps(Region o) => Enumerable.Range(0, 3).All(i => Min[i] <= o.Max[i] && Max[i] >= o.Min[i]);

    /// <summary>Valeur du drapeau, héritée du parent.</summary>
    public string? Get(string flag)
    {
        for (var r = this; r is not null; r = r.Parent)
            if (r.Flags.TryGetValue(flag, out var value))
                return value;
        return null;
    }

    public bool IsOwner(string? player) => player is not null && (Owners.Contains(player) || Parent?.IsOwner(player) == true);

    public bool IsMember(string? player) => player is not null && (Owners.Contains(player) || Members.Contains(player) || Parent?.IsMember(player) == true);

    public bool HasAncestor(Region other)
    {
        for (var r = Parent; r is not null; r = r.Parent)
            if (r == other)
                return true;
        return false;
    }
}

/// <summary>Les régions d'un monde, leur fichier JSON et leur index par chunk.</summary>
public sealed class Regions
{
    public const string GlobalId = "__global__";
    private const int BigRegion = 4096; // chunks ; au-delà, la région est vérifiée partout au lieu d'être indexée
    private static readonly IReadOnlyList<Region> None = [];
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    private readonly string _file;
    private readonly Dictionary<long, List<Region>> _chunks = [];
    private readonly List<Region> _big = [];

    public Dictionary<string, Region> All { get; private set; } = [];

    /// <summary>Pourquoi le fichier est illisible ; tant qu'il l'est, rien n'est écrit et le monde entier est protégé.</summary>
    public string? Broken { get; private set; }

    public Region Global => All[GlobalId];

    public static string Key(string player) => player.Trim().ToLowerInvariant();

    public Regions(string file)
    {
        _file = file;
        try
        {
            if (File.Exists(file))
                All = JsonSerializer.Deserialize<Dictionary<string, Region>>(File.ReadAllText(file)) ?? throw new InvalidDataException("fichier vide");
            foreach (var r in All.Values)
                if (r is not { Min.Length: 3, Max.Length: 3, Owners: not null, Members: not null, Flags: not null }
                    || r.Min.Zip(r.Max).Any(b => b.First > b.Second))
                    throw new InvalidDataException("région incomplète ou bornes inversées");
            Index();
        }
        catch (Exception e) when (e is JsonException or InvalidDataException or IOException or UnauthorizedAccessException)
        {
            Broken = e.Message;
            All = [];
            Index();
            Global.Flags["build"] = "deny";
            Global.Flags["deny-message"] = "§cCe monde est verrouillé : son fichier de régions est illisible. Prévenez un administrateur.";
        }
    }

    private void Index()
    {
        _chunks.Clear();
        _big.Clear();
        All.TryAdd(GlobalId, new Region { Priority = int.MinValue });
        foreach (var (id, r) in All)
        {
            r.Id = id;
            r.Parent = r.ParentId is null ? null : All.GetValueOrDefault(r.ParentId) ?? throw new InvalidDataException($"parent inconnu de {id}");
        }
        foreach (var r in All.Values)
        {
            var seen = 0;
            for (var p = r.Parent; p is not null; p = p.Parent)
                if (p == r || ++seen > All.Count)
                    throw new InvalidDataException($"{r.Id} est son propre parent");
        }
        foreach (var r in All.Values.Where(r => !r.IsGlobal))
        {
            int x1 = r.Min[0] >> 4, x2 = r.Max[0] >> 4, z1 = r.Min[2] >> 4, z2 = r.Max[2] >> 4;
            if ((x2 - x1 + 1L) * (z2 - z1 + 1L) > BigRegion)
            {
                _big.Add(r);
                continue;
            }
            for (var x = x1; x <= x2; x++)
            for (var z = z1; z <= z2; z++)
            {
                if (!_chunks.TryGetValue(ChunkKey(x, z), out var list))
                    _chunks[ChunkKey(x, z)] = list = [];
                list.Add(r);
            }
        }
    }

    private static long ChunkKey(int x, int z) => (long)x << 32 | (uint)z;

    /// <summary>Après toute modification : met l'index à jour puis remplace le fichier d'un seul coup.</summary>
    public void Save()
    {
        if (Broken is not null)
            throw new IOException($"fichier de régions illisible ({Broken}) : réparez {_file} puis /rg reload");
        Index();
        Directory.CreateDirectory(Path.GetDirectoryName(_file)!);
        var temp = _file + ".tmp";
        using (var stream = File.Create(temp))
        {
            JsonSerializer.Serialize(stream, All, Json);
            stream.Flush(flushToDisk: true);
        }
        File.Move(temp, _file, overwrite: true);
    }

    /// <summary>Les régions à cet endroit, de la plus prioritaire à __global__ (absente si elle n'a aucun drapeau).</summary>
    public IReadOnlyList<Region> At(int x, int y, int z)
    {
        List<Region>? found = null;
        if (_chunks.TryGetValue(ChunkKey(x >> 4, z >> 4), out var here))
            foreach (var r in here)
                if (r.Contains(x, y, z))
                    (found ??= []).Add(r);
        foreach (var r in _big)
            if (r.Contains(x, y, z))
                (found ??= []).Add(r);
        if (Global.Flags.Count > 0)
            (found ??= []).Add(Global);
        if (found is { Count: > 1 })
            found.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        return found ?? None;
    }

    // Un parent s'efface devant son enfant, qui hérite déjà de ses drapeaux et de ses membres.
    private static bool Hidden(IReadOnlyList<Region> set, Region r)
    {
        foreach (var other in set)
            if (other.Priority >= r.Priority && other.HasAncestor(r))
                return true;
        return false;
    }

    /// <summary>allow / deny / null. À priorité égale, deny l'emporte.</summary>
    /// <param name="exempt">Joueur que les régions dont il est membre n'arrêtent pas (entry, exit).</param>
    public static bool? State(IReadOnlyList<Region> set, string flag, string? exempt = null, bool global = true)
    {
        bool? result = null;
        var priority = 0;
        foreach (var r in set)
        {
            if (result is not null && r.Priority < priority)
                break;
            if (r.IsGlobal && !global || r.Get(flag) is not { } value || Hidden(set, r) || r.IsMember(exempt))
                continue;
            priority = r.Priority;
            result = result != false && value == "allow";
        }
        return result;
    }

    public static string? Text(IReadOnlyList<Region> set, string flag)
    {
        foreach (var r in set)
            if (r.Get(flag) is { } value && !Hidden(set, r))
                return value;
        return null;
    }

    /// <summary>Drapeau de protection : sans valeur, seuls les membres (player null : personne) ont le droit.</summary>
    public static bool May(IReadOnlyList<Region> set, string? player, string flag)
    {
        if (set.Count == 0)
            return true;
        if (State(set, flag, global: false) is { } state)
            return state;
        bool? build = null;
        int? priority = null;
        var member = true;
        foreach (var r in set)
        {
            if (priority is not null && r.Priority < priority)
                break;
            if (r.IsGlobal)
                return (r.Get(flag) ?? r.Get("build")) != "deny";
            if (Hidden(set, r))
                continue;
            var value = r.Get("build");
            if (value is null && r.Get("passthrough") == "allow")
                continue;
            priority = r.Priority;
            if (value is not null)
                build = build != false && value == "allow";
            else
                member &= r.IsMember(player);
        }
        return build ?? member;
    }
}
