using Bedrokia.Server.Game.Ui.Forms;
using System.Text.RegularExpressions;
using Bedrokia.Server.Entities;

namespace WorldGuard;

/// <summary>/rg : sélection et régions. La protection elle-même est dans <see cref="Protection"/>.</summary>
public sealed class WorldGuardPlugin : Plugin
{
    private static readonly (string Name, string Usage, string Text)[] Subs =
    [
        ("wand", "", "donne la hache de sélection"),
        ("pos1", "", "premier coin, à vos pieds"),
        ("pos2", "", "second coin, à vos pieds"),
        ("expand", "", "étend la sélection à toute la hauteur du monde"),
        ("define", "<région> [propriétaires, ...]", "crée une région depuis la sélection"),
        ("claim", "<région>", "crée une région dont vous êtes propriétaire"),
        ("redefine", "<région>", "déplace la région sur la sélection"),
        ("remove", "<région>", "supprime une région"),
        ("list", "[page]", "liste les régions du monde"),
        ("info", "[région]", "détails d'une région (celle où vous êtes)"),
        ("flag", "<région> <drapeau> [allow|deny|valeur|none]", "règle un drapeau"),
        ("addmember", "<région> <joueur, ...>", "ajoute des membres"),
        ("removemember", "<région> <joueur, ...>", "retire des membres"),
        ("addowner", "<région> <joueur, ...>", "ajoute des propriétaires"),
        ("removeowner", "<région> <joueur, ...>", "retire des propriétaires"),
        ("setpriority", "<région> <nombre>", "la plus haute l'emporte"),
        ("setparent", "<région> [parent]", "hérite d'une autre région"),
        ("tp", "<région>", "téléporte dans une région"),
        ("select", "<région>", "sélectionne une région"),
        ("reload", "", "relit les fichiers des régions"),
    ];

    private static readonly string[] States =
    [
        "passthrough", "build", "block-break", "block-place", "use", "interact", "chest-access", "ride", "vehicle-place", "vehicle-destroy",
        "lighter", "sleep", "damage-animals", "pvp", "mob-damage", "mob-spawning", "invincible", "fall-damage", "hunger",
        "tnt", "creeper-explosion", "other-explosion", "wither-damage", "water-flow", "lava-flow", "pistons", "leaf-decay",
        "item-drop", "item-pickup", "enderpearl", "send-chat", "entry", "exit",
    ];
    private static readonly string[] Texts = ["greeting", "farewell", "deny-message"];
    private static readonly string[] Lists = ["blocked-cmds", "allowed-cmds", "deny-spawn"];

    private const string WandName = "§r§6Hache WorldGuard";

    private sealed class Error(string message) : Exception(message);

    private sealed class Selection(World world)
    {
        public readonly World World = world;
        public readonly (int X, int Y, int Z)?[] Corners = new (int, int, int)?[2];
    }

    private readonly Dictionary<World, Regions> _worlds = [];
    private readonly Dictionary<BedrockConnection, Selection> _selections = [];
    private Protection? _protection;

    public override void OnEnable()
    {
        foreach (var world in Server.Worlds)
            Of(world);
        Events.WorldLoad += e =>
        {
            foreach (var closed in _worlds.Keys.Except(Server.Worlds).ToList())
                _worlds.Remove(closed);
            Of(e.World);
        };
        Events.PlayerQuit += e => _selections.Remove(e.Player);
        _protection = new Protection(this);
        _protection.Register(Events);
    }

    /// <summary>Pour les plugins qui changent des blocs sans événement ; AntaCore l'appelle par son nom (BlockEvents.Region).
    /// Vrai, et le joueur est prévenu, si ce drapeau lui est refusé ici.</summary>
    public bool Refused(BedrockConnection player, int x, int y, int z, string flag) => _protection?.Refused(player, x, y, z, flag) == true;

    // # n'est permis dans aucun nom de monde de MultiWorld : pas de confusion avec un vrai dossier.
    private string NameOf(World world) => world == Server.Nether ? Path.GetFileName(Server.World.Folder) + "#nether" : Path.GetFileName(world.Folder);

    public Regions Of(World world)
    {
        if (_worlds.TryGetValue(world, out var regions))
            return regions;
        var file = Path.Combine(DataFolder, "worlds", NameOf(world) + ".json");
        regions = _worlds[world] = new Regions(file);
        if (regions.Broken is { } why)
            LogError($"Régions de « {NameOf(world)} » illisibles, CE MONDE EST ENTIÈREMENT VERROUILLÉ (sauf worldguard.bypass) : {why}. Le fichier n'est pas modifié ; réparez {file} puis /rg reload.");
        return regions;
    }

    /// <summary>Vrai si c'était un clic avec la hache de sélection.</summary>
    public bool WandClick(BedrockConnection p, int x, int y, int z, bool first)
    {
        if (p.HeldItem is not { } held || held.Type.Name != "minecraft:wooden_axe" || held.CustomName != WandName || !p.HasPermission("worldguard.wand"))
            return false;
        SetCorner(p, first ? 0 : 1, (x, y, z));
        return true;
    }

    private void SetCorner(BedrockConnection p, int corner, (int X, int Y, int Z) at)
    {
        if (_selections.GetValueOrDefault(p) is not { } s || s.World != p.World)
            _selections[p] = s = new Selection(p.World);
        if (s.Corners[corner] == at)
            return; // le client répète le clic
        s.Corners[corner] = at;
        p.SendMessage($"§aPosition {corner + 1} : {at.X} {at.Y} {at.Z}");
    }

    public override bool OnCommand(CommandSender sender, string command, string[] args)
    {
        if (args.Length == 0 && sender.Player is { } menu && new[] { "define", "flag", "remove" }.All(s => sender.HasPermission("worldguard." + s)))
        {
            Menu(menu);
            return true;
        }
        var name = args.Length == 0 ? "help" : args[0].ToLowerInvariant();
        name = name switch { "delete" or "rem" => "remove", "teleport" => "tp", "create" => "define", "load" => "reload", _ => name };
        var sub = Subs.FirstOrDefault(s => s.Name == name);
        if (sub.Name is null)
        {
            sender.Reply("§6Commandes WorldGuard §7(-w <monde> pour un autre monde) :");
            foreach (var s in Subs.Where(s => Allowed(sender, s.Name)))
                sender.Reply($"§e/rg {s.Name}{(s.Usage.Length > 0 ? " " + s.Usage : "")} §7- {s.Text}");
            return true;
        }
        if (!Allowed(sender, name))
        {
            sender.Reply($"§cIl vous faut la permission worldguard.{name}.");
            return true;
        }
        try
        {
            var rest = args[1..].ToList();
            var world = sender.Player?.World ?? Server.World;
            if (rest.IndexOf("-w") is >= 0 and var w)
            {
                if (w + 1 >= rest.Count)
                    throw new Error("Précisez le monde après -w.");
                world = Server.Worlds.FirstOrDefault(o => NameOf(o).Equals(rest[w + 1], StringComparison.OrdinalIgnoreCase)) ?? throw new Error($"Monde « {rest[w + 1]} » non chargé.");
                rest.RemoveRange(w, 2);
            }
            if (!Run(sender, name, [.. rest], world))
                sender.Reply($"§cUtilisation : /rg {sub.Name} {sub.Usage}");
        }
        catch (Exception e) when (e is Error or IOException or UnauthorizedAccessException)
        {
            sender.Reply("§c" + e.Message);
        }
        return true;
    }

    // .own ne vaut que pour les sous-commandes qui partent d'une région existante, vérifiée dans Find.
    private static bool Allowed(CommandSender sender, string sub) => sender.HasPermission("worldguard." + sub)
        || sub is "remove" or "info" or "flag" or "addmember" or "removemember" or "addowner" or "removeowner" or "tp" or "select" && sender.HasPermission($"worldguard.{sub}.own");

    private bool Run(CommandSender sender, string sub, string[] args, World world)
    {
        var regions = Of(world);
        if (regions.Broken is { } why && sub != "reload")
            throw new Error($"Fichier des régions de ce monde illisible ({why}) : réparez-le puis /rg reload.");
        Region Find(string id)
        {
            var region = regions.All.GetValueOrDefault(id.ToLowerInvariant()) ?? throw new Error($"Aucune région « {id} » dans ce monde.");
            return sender.HasPermission("worldguard." + sub) || region.IsOwner(Regions.Key(sender.Name)) ? region : throw new Error("Cette région n'est pas à vous.");
        }
        Region Real(string id) => Find(id) is { IsGlobal: false } r ? r : throw new Error("Impossible sur __global__.");
        void Done(string message)
        {
            regions.Save();
            sender.Reply("§a" + message);
        }

        switch (sub, args.Length)
        {
            case ("wand", 0):
                InGame(sender).GiveItem(ItemStack.Of("wooden_axe")!.WithName(WandName, "§7Casser : position 1", "§7Clic droit : position 2"));
                return true;
            case ("pos1" or "pos2", 0):
            {
                var p = InGame(sender);
                SetCorner(p, sub == "pos1" ? 0 : 1, ((int)Math.Floor(p.Position.X), (int)Math.Floor(p.Position.Y - BedrockConnection.EyeHeight + 0.01f), (int)Math.Floor(p.Position.Z)));
                return true;
            }
            case ("expand", 0 or 1):
            {
                var p = InGame(sender);
                var r = Selected(p, p.World);
                SetCorner(p, 0, (r.Min[0], Chunk.MinY, r.Min[2]));
                SetCorner(p, 1, (r.Max[0], Chunk.MaxY, r.Max[2]));
                return true;
            }
            case ("define", >= 1) or ("claim", 1):
            {
                var id = args[0].ToLowerInvariant();
                if (!Regex.IsMatch(id, "^[a-z0-9_-]{1,40}$") || id == Regions.GlobalId)
                    throw new Error("Nom de région : lettres sans accent, chiffres, _ et -, 40 au plus.");
                if (regions.All.ContainsKey(id))
                    throw new Error($"« {id} » existe déjà : /rg redefine {id} pour la déplacer.");
                var player = InGame(sender);
                var region = Selected(player, world);
                if (sub == "claim")
                {
                    if (regions.All.Values.FirstOrDefault(r => !r.IsGlobal && r.Overlaps(region) && !r.IsOwner(Regions.Key(player.Name))) is { } other)
                        throw new Error($"La sélection touche la région « {other.Id} », qui n'est pas à vous.");
                    region.Owners.Add(Regions.Key(player.Name));
                }
                else
                    region.Owners.UnionWith(Names(args[1..]));
                // Une région protège tout de suite : rien à casser ni poser (sauf membres), pas de PvP, pas de mobs.
                region.Flags["pvp"] = region.Flags["mob-spawning"] = "deny";
                regions.All[id] = region;
                Done($"Région « {id} » créée.");
                return true;
            }
            case ("redefine", 1):
            {
                var region = Real(args[0]);
                var selected = Selected(InGame(sender), world);
                (region.Min, region.Max) = (selected.Min, selected.Max);
                Done($"Région « {region.Id} » déplacée.");
                return true;
            }
            case ("remove", 1):
            {
                var region = Real(args[0]);
                foreach (var child in regions.All.Values.Where(r => r.ParentId == region.Id))
                    child.ParentId = null;
                regions.All.Remove(region.Id);
                Done($"Région « {region.Id} » supprimée.");
                return true;
            }
            case ("list", 0 or 1):
            {
                const int size = 15;
                var ids = regions.All.Values.Where(r => !r.IsGlobal).OrderBy(r => r.Id, StringComparer.Ordinal).ToList();
                var pages = Math.Max(1, (ids.Count + size - 1) / size);
                var page = args.Length == 1 && int.TryParse(args[0], out var n) ? Math.Clamp(n, 1, pages) : 1;
                sender.Reply($"§6Régions de {NameOf(world)} ({ids.Count}) - page {page}/{pages}");
                foreach (var r in ids.Skip((page - 1) * size).Take(size))
                    sender.Reply($"§e{r.Id} §7priorité {r.Priority}{(r.Owners.Count > 0 ? ", " + string.Join(", ", r.Owners) : "")}");
                return true;
            }
            case ("info", 0):
            {
                var p = InGame(sender);
                var here = Of(p.World).At((int)Math.Floor(p.Position.X), (int)Math.Floor(p.Position.Y - BedrockConnection.EyeHeight + 0.01f), (int)Math.Floor(p.Position.Z));
                if (here.All(r => r.IsGlobal))
                    sender.Reply("§7Aucune région ici.");
                foreach (var r in here.Where(r => !r.IsGlobal && (sender.HasPermission("worldguard.info") || r.IsOwner(Regions.Key(p.Name)))))
                    ShowInfo(sender, r);
                return true;
            }
            case ("info", 1):
                ShowInfo(sender, Find(args[0]));
                return true;
            case ("flag", >= 2):
                SetFlag(Find(args[0]), args[1].ToLowerInvariant(), string.Join(' ', args[2..]).Trim(), Done);
                return true;
            case ("addmember" or "removemember" or "addowner" or "removeowner", >= 2):
            {
                var region = Real(args[0]);
                var list = sub.EndsWith("owner") ? region.Owners : region.Members;
                var names = Names(args[1..]);
                if (sub.StartsWith("add"))
                    list.UnionWith(names);
                else
                    list.ExceptWith(names);
                Done($"{(sub.EndsWith("owner") ? "Propriétaires" : "Membres")} de « {region.Id} » : {(list.Count > 0 ? string.Join(", ", list) : "aucun")}");
                return true;
            }
            case ("setpriority", 2) when int.TryParse(args[1], out var priority) && priority > int.MinValue:
            {
                var region = Real(args[0]);
                region.Priority = priority;
                Done($"Priorité de « {region.Id} » : {priority}");
                return true;
            }
            case ("setparent", 1 or 2):
            {
                var region = Real(args[0]);
                var parent = args.Length == 1 || args[1] == "none" ? null : Real(args[1]);
                if (parent is not null && (parent == region || parent.HasAncestor(region)))
                    throw new Error("Une région ne peut pas être son propre parent.");
                region.ParentId = parent?.Id;
                Done($"Parent de « {region.Id} » : {parent?.Id ?? "aucun"}");
                return true;
            }
            case ("tp", 1):
                Teleport(InGame(sender), world, Real(args[0]));
                return true;
            case ("select", 1):
            {
                var (p, region) = (InGame(sender), Real(args[0]));
                if (p.World != world)
                    throw new Error("Allez d'abord dans ce monde.");
                SetCorner(p, 0, (region.Min[0], region.Min[1], region.Min[2]));
                SetCorner(p, 1, (region.Max[0], region.Max[1], region.Max[2]));
                return true;
            }
            case ("reload", 0):
                _worlds.Clear();
                foreach (var w in Server.Worlds)
                    sender.Reply(Of(w).Broken is { } bad ? $"§c{NameOf(w)} : {bad}" : $"§a{NameOf(w)} : {Of(w).All.Count - 1} région(s)");
                return true;
            default:
                return false;
        }
    }

    // --- Menu de /rg ---

    private static readonly (string Flag, string Text)[] Switches =
        [("build", "Casser et poser des blocs"), ("pvp", "PvP"), ("mob-spawning", "Apparition des mobs"), ("mob-damage", "Dégâts des mobs"), ("fall-damage", "Dégâts de chute"), ("hunger", "Faim")];

    private static string Title(string text) => $"§l§5» §r§f{text} §l§5«§r§f";

    // Un bouton passe par la commande : mêmes droits, mêmes messages, même enregistrement.
    private void Do(BedrockConnection p, params string[] args) => OnCommand(new CommandSender(p.Name, p.IsOp, p.SendMessage, p, p.HasPermission), "rg", args);

    private void Menu(BedrockConnection p)
    {
        var regions = Of(p.World);
        var ready = _selections.GetValueOrDefault(p) is { } s && s.World == p.World && s.Corners[0] is not null && s.Corners[1] is not null;
        var form = new SimpleForm(Title("Régions")).Content(regions.Broken is { } why ? $"§cFichier illisible : {why}"
            : ready ? "§aZone choisie : tu peux créer la région." : "§f1. Prends la hache. 2. Casse un bloc à un coin, clic droit sur le coin opposé. 3. Crée la région.");
        form.Button("Prendre la hache", q => Do(q, "wand"));
        if (ready) form.Button("Créer une région", Create);
        foreach (var r in regions.All.Values.Where(r => !r.IsGlobal).OrderBy(r => r.Id, StringComparer.Ordinal))
            form.Button(r.Id, q => Open(q, r.Id));
        p.SendForm(form);
    }

    private void Create(BedrockConnection p) => p.SendForm(new CustomForm(Title("Nouvelle région"))
        .Input("Nom", "spawn", maxLength: 40)
        .Toggle("Toute la hauteur du monde", true)
        .OnSubmit((q, data) =>
        {
            var id = data.GetString(0).Trim().Replace(' ', '_').ToLowerInvariant();
            if (data.GetBool(1)) Do(q, "expand");
            Do(q, "define", id);
            if (Of(q.World).All.ContainsKey(id)) Open(q, id);
        }));

    private void Open(BedrockConnection p, string id)
    {
        if (Of(p.World).All.GetValueOrDefault(id) is not { } r) return;
        var form = new SimpleForm(Title(id)).Content(string.Join('\n', Switches.Select(s => $"§f{s.Text} : {(Allows(r, s.Flag) ? "§aoui" : "§cnon")}")));
        p.SendForm(form
            .Button("Régler", q => Edit(q, id))
            .Button("Y aller", q => Do(q, "tp", id))
            .Button("§cSupprimer", q => q.SendForm(new SimpleForm(Title(id)).Content("§fSupprimer cette région ?")
                .Button("§cOui, supprimer", o => Do(o, "remove", id)).Button("Non", o => Open(o, id))))
            .Button("Retour", Menu));
    }

    // Sans valeur, seuls les membres construisent ; le reste est permis.
    private static bool Allows(Region r, string flag) => r.Get(flag) is { } value ? value == "allow" : flag != "build";

    private void Edit(BedrockConnection p, string id)
    {
        if (Of(p.World).All.GetValueOrDefault(id) is not { } region) return;
        var before = Switches.Select(s => Allows(region, s.Flag)).ToList();
        var form = new CustomForm(Title(id));
        for (var i = 0; i < Switches.Length; i++) form.Toggle(Switches[i].Text, before[i]);
        p.SendForm(form.OnSubmit((q, data) =>
        {
            for (var i = 0; i < Switches.Length; i++)
                if (data.GetBool(i) is var on && on != before[i])
                    Do(q, "flag", id, Switches[i].Flag, on ? "allow" : Switches[i].Flag == "build" ? "none" : "deny");
            Open(q, id);
        }));
    }

    private static BedrockConnection InGame(CommandSender sender) => sender.Player ?? throw new Error("À utiliser en jeu.");

    // Les pseudos Bedrock peuvent contenir des espaces : la virgule sépare.
    private static IEnumerable<string> Names(string[] args) =>
        string.Join(' ', args).Replace("\"", "").Split(',').Select(Regions.Key).Where(n => n.Length > 0);

    private Region Selected(BedrockConnection p, World world)
    {
        if (_selections.GetValueOrDefault(p) is not { } s || s.World != world || s.Corners[0] is not { } a || s.Corners[1] is not { } b)
            throw new Error("Choisissez deux coins dans ce monde : /rg wand, ou /rg pos1 et /rg pos2.");
        return new Region
        {
            Min = [Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Min(a.Z, b.Z)],
            Max = [Math.Max(a.X, b.X), Math.Max(a.Y, b.Y), Math.Max(a.Z, b.Z)],
        };
    }

    private static void SetFlag(Region region, string flag, string value, Action<string> done)
    {
        var state = States.Contains(flag);
        if (!state && !Texts.Contains(flag) && !Lists.Contains(flag))
            throw new Error($"Drapeau inconnu. Drapeaux : {string.Join(", ", [.. States, .. Texts, .. Lists])}");
        if (value is "" or "none")
        {
            region.Flags.Remove(flag);
            done($"Drapeau {flag} retiré de « {region.Id} ».");
            return;
        }
        if (state)
        {
            value = value.ToLowerInvariant();
            if (value is not ("allow" or "deny"))
                throw new Error($"{flag} : allow, deny ou none.");
        }
        else if (Lists.Contains(flag))
            value = string.Join(',', value.ToLowerInvariant().Split(',').Select(v => v.Trim().TrimStart('/').Replace("minecraft:", "")).Where(v => v.Length > 0));
        else
            value = value.Replace('&', '§');
        region.Flags[flag] = value;
        done($"« {region.Id} » : {flag} = {value}");
    }

    private static void ShowInfo(CommandSender sender, Region r)
    {
        static string Join(IEnumerable<string> names) => string.Join(", ", names) is { Length: > 0 } text ? text : "aucun";
        sender.Reply($"§6Région {r.Id}" + (r.IsGlobal ? " §7(tout le monde)" : $" §7- priorité {r.Priority}{(r.ParentId is null ? "" : $", parent {r.ParentId}")}"));
        if (!r.IsGlobal)
            sender.Reply($"§eBornes : §f{string.Join(' ', r.Min)} -> {string.Join(' ', r.Max)}\n§ePropriétaires : §f{Join(r.Owners)}\n§eMembres : §f{Join(r.Members)}");
        sender.Reply($"§eDrapeaux : §f{Join(r.Flags.Select(f => $"{f.Key}={f.Value}§f"))}");
    }

    private void Teleport(BedrockConnection player, World world, Region r)
    {
        int x = (int)(((long)r.Min[0] + r.Max[0]) / 2), z = (int)(((long)r.Min[2] + r.Max[2]) / 2);
        world.GetChunkAsync(x >> 4, z >> 4).ContinueWith(_ => Server.RunOnMainThread(() =>
        {
            if (!player.IsInGame || player.Dead || !Server.Worlds.Contains(world))
                return;
            bool Solid(int y) => BlockPhysics.IsSolid(world.GetBlock(x, y, z));
            var y = Math.Min(r.Max[1], Chunk.MaxY - 2);
            while (y > Math.Max(r.Min[1], Chunk.MinY + 1) && !(Solid(y - 1) && !Solid(y) && !Solid(y + 1)))
                y--;
            if (!Solid(y - 1) || Solid(y) || Solid(y + 1))
            {
                player.SendMessage("§cPas d'endroit sûr au centre de cette région.");
                return;
            }
            if (world == player.World)
                player.Teleport(x + 0.5f, y, z + 0.5f);
            else
                player.ChangeDimension(world, x + 0.5f, y, z + 0.5f);
            player.SendMessage($"§aTéléporté dans « {r.Id} ».");
        }));
    }
}
