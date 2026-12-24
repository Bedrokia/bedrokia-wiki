namespace MultiWorld;

/// <summary>
/// /multiworld. Les mondes ouverts ici le sont encore au démarrage suivant (plugin_data/MultiWorld/worlds.txt).
/// </summary>
public sealed class MultiWorldPlugin : Plugin
{
    private static readonly (string Name, string Usage, string Text)[] Subs =
    [
        ("create", "<nom> [seed] [générateur]", "crée un monde (" + string.Join(", ", WorldFolders.Generators) + ")"),
        ("load", "<monde>", "charge un monde"),
        ("unload", "<monde>", "décharge un monde"),
        ("delete", "<monde> confirm", "supprime un monde, définitivement"),
        ("list", "", "liste les mondes"),
        ("info", "[monde]", "détails d'un monde"),
        ("tp", "<monde> [joueur]", "téléporte dans un monde"),
        ("rename", "<monde> <nouveau nom>", "renomme un monde"),
        ("duplicate", "<monde> <copie>", "copie un monde"),
        ("setspawn", "", "place l'apparition du monde ici"),
        ("setdefault", "<monde>", "monde par défaut au prochain démarrage"),
    ];

    private WorldFolders _worlds = null!;

    // Une seule opération disque à la fois : deux commandes ne se disputent jamais un dossier.
    private bool _busy;
    private Task<string>? _work;
    private CommandSender? _workSender;
    private Action<bool>? _workDone;

    private string Main => Path.GetFileName(Server.World.Folder);
    private string OpenFile => Path.Combine(DataFolder, "worlds.txt");

    public override void OnEnable()
    {
        _worlds = new WorldFolders(Server.Config.WorldsDirectory);
        try
        {
            _worlds.CleanTemp();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            LogWarning($"Nettoyage impossible : {e.Message}");
        }
        foreach (var name in File.Exists(OpenFile) ? File.ReadAllLines(OpenFile) : [])
            try
            {
                Server.LoadWorld(_worlds.Find(name));
            }
            catch (Exception e) when (e is WorldError or IOException or InvalidDataException or UnauthorizedAccessException)
            {
                LogWarning($"Monde « {name} » non ouvert : {e.Message}");
            }
        // Le planificateur n'accepte pas d'appel d'un autre fil : la fin du travail est guettée depuis le jeu.
        ScheduleRepeating(5, 5, FinishWork);
    }

    public override void OnDisable()
    {
        if (_work is not null)
            Task.WaitAny([_work], TimeSpan.FromSeconds(30));
        base.OnDisable();
    }

    public override bool OnCommand(CommandSender sender, string command, string[] args)
    {
        var name = args.Length == 0 ? "help" : args[0].ToLowerInvariant();
        name = name switch { "teleport" => "tp", "setlobby" => "setdefault", _ => name };
        var sub = Subs.FirstOrDefault(s => s.Name == name);
        if (sub.Name is null)
        {
            Help(sender);
            return true;
        }
        if (!sender.HasPermission("multiworld." + name))
        {
            sender.Reply($"§cIl vous faut la permission multiworld.{name}.");
            return true;
        }
        try
        {
            if (!Run(sender, name, args[1..]))
                sender.Reply($"§cUtilisation : /mw {sub.Name} {sub.Usage}");
        }
        catch (Exception e) when (e is WorldError or IOException or InvalidDataException or UnauthorizedAccessException)
        {
            sender.Reply("§c" + e.Message);
        }
        return true;
    }

    private static void Help(CommandSender sender)
    {
        sender.Reply("§6Commandes MultiWorld :");
        foreach (var (name, usage, text) in Subs.Where(s => sender.HasPermission("multiworld." + s.Name)))
            sender.Reply($"§e/mw {name}{(usage.Length > 0 ? " " + usage : "")} §7- {text}");
    }

    private bool Run(CommandSender sender, string sub, string[] args)
    {
        switch (sub, args.Length)
        {
            case ("list", 0):
                List(sender);
                return true;
            case ("info", 0 or 1):
                ShowInfo(sender, args.Length == 1 ? _worlds.Find(args[0]) : sender.Player is { } p ? NameOf(p.World) : Main);
                return true;
            case ("create", >= 1 and <= 3):
                return Create(sender, args);
            case ("load", 1):
            {
                var name = _worlds.Find(args[0]);
                if (Server.WorldByName(name) is not null)
                    throw new WorldError("Ce monde est déjà chargé.");
                RequireIdle();
                Load(name);
                sender.Reply($"§aMonde « {name} » chargé.");
                return true;
            }
            case ("unload", 1):
            {
                var name = _worlds.Find(args[0]);
                if (Server.WorldByName(name) is not { } world)
                    throw new WorldError("Ce monde n'est pas chargé.");
                if (world == Server.World)
                    throw new WorldError("Le monde par défaut ne peut pas être déchargé.");
                RequireIdle();
                Unload(name);
                sender.Reply($"§aMonde « {name} » déchargé.");
                return true;
            }
            case ("delete", 1 or 2):
                return Delete(sender, args);
            case ("rename", 2):
            {
                var name = RequireNotMain(args[0]);
                _worlds.RequireFree(args[1]);
                RequireIdle();
                var open = Unload(name);
                Start(sender, () =>
                {
                    _worlds.Rename(name, args[1]);
                    return $"§aMonde « {name} » renommé en « {args[1]} ».";
                }, done =>
                {
                    if (open)
                        Load(done ? args[1] : name);
                });
                return true;
            }
            case ("duplicate", 2):
                Duplicate(sender, _worlds.Find(args[0]), args[1]);
                return true;
            case ("tp", 1 or 2):
                Teleport(sender, args);
                return true;
            case ("setspawn", 0):
                SetSpawn(sender);
                return true;
            case ("setdefault", 1):
                SetDefault(sender, _worlds.Find(args[0]));
                return true;
            default:
                return false;
        }
    }

    private void List(CommandSender sender)
    {
        var worlds = _worlds.List();
        sender.Reply($"§6Mondes ({worlds.Count}) :");
        foreach (var name in worlds)
            sender.Reply($"§e{name}" + (Server.WorldByName(name) is null ? " §7- non chargé" : $" §a- chargé, {Server.Players.Count(p => NameOf(p.World) == name)} joueur(s)")
                         + (name == Main ? " §b- par défaut" : name == Server.Config.LevelName ? " §b- par défaut au prochain démarrage" : ""));
    }

    private void ShowInfo(CommandSender sender, string name)
    {
        // Les valeurs du monde ouvert sont plus fraîches en mémoire que sur le disque.
        (long Time, (int X, int Y, int Z) Spawn)? live = Server.WorldByName(name) is { } world ? (world.Time, world.Spawn) : null;
        Start(sender, () =>
        {
            var i = _worlds.Info(name);
            var (x, y, z) = live?.Spawn ?? (i.X, i.Y, i.Z);
            return $"§6Monde {name} §7({(live is null ? "non chargé" : "chargé")})\n§eGénérateur : §f{i.Generator}\n§eSeed : §f{i.Seed}\n"
                   + $"§eApparition : §f{x} {y} {z}\n§eHeure : §f{(live?.Time ?? i.Time) % 24000}\n§eChunks enregistrés : §f{i.Chunks}";
        });
    }

    private bool Create(CommandSender sender, string[] args)
    {
        long? seed = null;
        string? generator = null;
        foreach (var arg in args[1..]) // la seed peut être omise : /mw create plat flat
        {
            if (seed is null && long.TryParse(arg, out var number))
                seed = number;
            else if (generator is null && WorldFolders.Generators.Contains(arg.ToLowerInvariant()))
                generator = arg.ToLowerInvariant();
            else
                return false;
        }
        var name = args[0];
        _worlds.RequireFree(name);
        Start(sender, () =>
        {
            _worlds.Create(name, seed, generator ?? "normal");
            return $"§aMonde « {name} » créé. Pour y aller : /mw tp {name}";
        }, done =>
        {
            if (done)
                Load(name);
        });
        return true;
    }

    private bool Delete(CommandSender sender, string[] args)
    {
        var name = RequireNotMain(args[0]);
        if (args.Length == 1)
        {
            sender.Reply($"§eSuppression définitive de « {name} ». Pour confirmer : /mw delete {name} confirm");
            return true;
        }
        if (args[1] != "confirm")
            return false;
        RequireIdle();
        Unload(name);
        Start(sender, () =>
        {
            _worlds.Delete(name);
            return $"§aMonde « {name} » supprimé.";
        });
        return true;
    }

    private void Duplicate(CommandSender sender, string name, string copy)
    {
        _worlds.RequireFree(copy);
        string Work()
        {
            _worlds.Duplicate(name, copy);
            return $"§aMonde « {name} » copié dans « {copy} ».";
        }
        if (Server.WorldByName(name) is null)
        {
            Start(sender, Work);
            return;
        }
        RequireIdle();
        // Le gros de la sauvegarde s'écrit en arrière-plan ; 2 s après, il ne reste presque rien à attendre.
        SaveOpen(wait: false);
        _busy = true;
        sender.Reply("§7Sauvegarde du monde...");
        ScheduleDelayed(40, () =>
        {
            _busy = false;
            try
            {
                SaveOpen(wait: true);
                Start(sender, Work);
            }
            catch (IOException e)
            {
                sender.Reply($"§cCopie annulée, la sauvegarde a échoué : {e.Message}");
            }
        });
    }

    private void SaveOpen(bool wait)
    {
        foreach (var world in Server.Worlds)
        {
            Server.Mobs.Save(world);
            Server.Vehicles.Save(world);
            Server.Decorations.Save(world);
            world.Save(wait);
        }
    }

    private void Teleport(CommandSender sender, string[] args)
    {
        var name = _worlds.Find(args[0]);
        var player = args.Length == 2
            ? Server.Players.FirstOrDefault(p => p.IsInGame && p.Name.Equals(args[1], StringComparison.OrdinalIgnoreCase))
              ?? throw new WorldError($"Le joueur « {args[1]} » n'est pas connecté.")
            : sender.Player ?? throw new WorldError("Depuis la console, précisez le joueur : /mw tp <monde> <joueur>");
        if (Server.WorldByName(name) is not { } world)
            throw new WorldError($"« {name} » n'est pas chargé : /mw load {name}");
        if (player.Dead)
            throw new WorldError($"{player.Name} est mort.");
        var (x, y, z) = world.Spawn;
        // Le sol d'abord, sinon le joueur tombe à travers.
        world.GetChunkAsync(x >> 4, z >> 4).ContinueWith(_ => Server.RunOnMainThread(() =>
        {
            if (!player.IsInGame || player.Dead || Server.WorldByName(name) != world)
                return;
            player.ChangeDimension(world, x + 0.5f, y, z + 0.5f);
            sender.Reply($"§a{player.Name} téléporté dans « {name} ».");
        }));
    }

    private string NameOf(World world) => Path.GetFileName((world == Server.Nether ? Server.World : world).Folder);

    private void Load(string name)
    {
        Server.LoadWorld(name);
        Remember();
    }

    /// <summary>Ferme le monde s'il est ouvert ; ses joueurs vont au monde par défaut. Faux s'il ne l'était pas.</summary>
    private bool Unload(string name)
    {
        var closed = Server.WorldByName(name) is { } world && Server.UnloadWorld(world);
        if (closed)
            Remember();
        return closed;
    }

    private void Remember()
    {
        Directory.CreateDirectory(DataFolder);
        File.WriteAllLines(OpenFile, Server.Worlds.Where(w => w != Server.World && w != Server.Nether).Select(NameOf));
    }

    private void SetSpawn(CommandSender sender)
    {
        var player = sender.Player ?? throw new WorldError("À utiliser en jeu.");
        var world = player.World;
        if (world == Server.Nether)
            throw new WorldError("Pas d'apparition à placer dans le Nether.");
        var spawn = ((int)Math.Floor(player.Position.X), (int)Math.Floor(player.Position.Y - 1.62f + 0.01f), (int)Math.Floor(player.Position.Z));
        world.Spawn = spawn;
        sender.Reply(world.Spawn == spawn ? $"§aApparition de « {NameOf(world)} » placée en {spawn.Item1} {spawn.Item2} {spawn.Item3}." : "§cUn autre plugin a refusé ce changement.");
    }

    private void SetDefault(CommandSender sender, string name)
    {
        RequireIdle();
        var previous = Server.Config.LevelName;
        Server.Config.LevelName = name;
        try
        {
            Server.Config.Save();
        }
        catch
        {
            Server.Config.LevelName = previous;
            throw;
        }
        sender.Reply(name == Main ? $"§a« {name} » reste le monde par défaut." : $"§a« {name} » sera le monde par défaut au prochain démarrage.");
    }

    // Ni le monde par défaut, ni celui du prochain démarrage : le serveur en recréerait un vide à la place.
    private string RequireNotMain(string name)
    {
        name = _worlds.Find(name);
        return name.Equals(Main, StringComparison.OrdinalIgnoreCase) || name.Equals(Server.Config.LevelName, StringComparison.OrdinalIgnoreCase)
            ? throw new WorldError($"« {name} » est le monde par défaut : choisissez-en un autre avec /mw setdefault et redémarrez.")
            : name;
    }

    private void RequireIdle()
    {
        if (_busy)
            throw new WorldError("Une opération sur les mondes est déjà en cours, réessayez dans un instant.");
    }

    /// <param name="done">Sur le fil du jeu ensuite, avec vrai si tout s'est bien passé.</param>
    private void Start(CommandSender sender, Func<string> work, Action<bool>? done = null)
    {
        RequireIdle();
        _busy = true;
        _workSender = sender;
        _workDone = done;
        _work = Task.Run(work);
    }

    private void FinishWork()
    {
        if (_work is not { IsCompleted: true } work)
            return;
        var (sender, done) = (_workSender!, _workDone);
        (_work, _workSender, _workDone, _busy) = (null, null, null, false);
        try
        {
            done?.Invoke(work.IsCompletedSuccessfully);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            sender.Reply($"§cMonde non rouvert : {e.Message}");
        }
        if (work.Exception?.InnerException is { } error)
        {
            sender.Reply("§c" + (error is WorldError ? error.Message : $"Échec : {error.Message}"));
            if (error is not WorldError)
                LogError(error.ToString());
        }
        else
            sender.Reply(work.Result);
    }
}
