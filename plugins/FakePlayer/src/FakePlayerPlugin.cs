using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Bedrokia.Protocol;

namespace FakePlayer;

/// <summary>/fp. Les faux joueurs de config.yml arrivent au démarrage ; le serveur retient leur place et leur inventaire.</summary>
public sealed class FakePlayerPlugin : Plugin
{
    private static readonly string[] AllBehaviours = ["auto_equip_armor", "pvp"];
    private readonly Dictionary<string, Body> _bodies = new(StringComparer.OrdinalIgnoreCase);

    public override void OnEnable()
    {
        Directory.CreateDirectory(Path.Combine(DataFolder, "skins"));
        Events.PlayerJoin += e => { if (_bodies.GetValueOrDefault(e.Player.Name) is { } b && b.Player == e.Player) b.Start(); };
        Events.PlayerDamage += OnDamage;
        ScheduleRepeating(1, 1, Tick);
        if (Config.GetInt("join-delay", 20) is >= 0 and var delay)
            ScheduleDelayed(Math.Max(1, delay), () => { foreach (var name in Configured()) Spawn(name, Log); });
    }

    private void Tick()
    {
        foreach (var (name, body) in _bodies.ToList())
            if (body.Player.IsInGame) body.Tick(this);
            else if (!Server.Players.Contains(body.Player)) _bodies.Remove(name); // expulsé, ou remplacé par un vrai joueur du même nom
    }

    // ---- Arrivée ----

    private List<string> Configured() => [.. Config.Get("players", new Dictionary<object, object>()).Keys.Select(k => k.ToString()!)];

    private bool Spawn(string name, Action<string> reply)
    {
        if (!Regex.IsMatch(name, "^[A-Za-z0-9_]{3,16}$"))
        {
            reply($"§c« {name} » : un nom a 3 à 16 lettres, chiffres ou _.");
            return false;
        }
        var id = Config.GetString($"players.{name}.uuid");
        if (!Guid.TryParse(id, out var uuid))
        {
            if (id.Length > 0) reply($"§c{name} : uuid illisible, calculé à partir du nom.");
            uuid = new Guid(System.Security.Cryptography.MD5.HashData(Encoding.UTF8.GetBytes("FakePlayer:" + name.ToLowerInvariant())));
        }
        var body = new Body(name, [.. Config.GetList($"players.{name}.behaviours").Where(AllBehaviours.Contains)]);
        try
        {
            if (Server.AddFakePlayer(uuid, name, Config.GetString($"players.{name}.xuid"), Skin(name), body.Received) is not { } player)
            {
                reply($"§c{name} n'a pas pu entrer (serveur plein, ou refusé par un plugin).");
                return false;
            }
            body.Player = player;
        }
        catch (InvalidOperationException)
        {
            reply($"§c{name} est déjà connecté.");
            return false;
        }
        _bodies[name] = body;
        return true;
    }

    private byte[] Skin(string name)
    {
        var file = Path.Combine(DataFolder, "skins", name + ".png");
        if (File.Exists(file))
            try
            {
                var (width, height, rgba) = Png.Decode(File.ReadAllBytes(file));
                if ((width, height) is (64, 64) or (128, 128)) return PlayerPackets.CustomSkin("fakeplayer." + name, width, height, rgba);
                LogWarning($"{file} : 64x64 ou 128x128 attendu.");
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException or NotSupportedException)
            {
                LogWarning($"{file} : {e.Message}");
            }
        return PlayerPackets.CustomSkin("fakeplayer." + name, 64, 64, DrawSkin(name));
    }

    // Peau, cheveux, yeux, haut d'une couleur tirée du nom, pantalon et chaussures.
    private static byte[] DrawSkin(string name)
    {
        var pixels = new byte[64 * 64 * 4];
        void Fill(int x, int y, int w, int h, int rgb)
        {
            for (var py = y; py < y + h; py++)
            for (var px = x; px < x + w; px++)
                (pixels[(py * 64 + px) * 4], pixels[(py * 64 + px) * 4 + 1], pixels[(py * 64 + px) * 4 + 2], pixels[(py * 64 + px) * 4 + 3]) = ((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 255);
        }
        int[] shirts = [0x8E44AD, 0x2E86C1, 0x28A060, 0xC0392B, 0xD68910, 0x148F77];
        var shirt = shirts[name.Sum(c => c) % shirts.Length];
        const int skin = 0xD9A07A, hair = 0x4A2F1D, trousers = 0x2C3E50, shoes = 0x202020;
        Fill(0, 0, 32, 16, skin);
        Fill(8, 0, 8, 8, hair); // dessus de la tête
        Fill(0, 8, 32, 2, hair);
        Fill(24, 8, 8, 6, hair); // arrière
        Fill(9, 12, 2, 1, 0xFFFFFF);
        Fill(13, 12, 2, 1, 0xFFFFFF);
        Fill(10, 12, 1, 1, 0x3B5BA5);
        Fill(13, 12, 1, 1, 0x3B5BA5);
        Fill(11, 14, 2, 1, 0xA5654A);
        Fill(16, 16, 24, 16, shirt);
        foreach (var (x, y) in new[] { (40, 16), (32, 48) }) // bras
        {
            Fill(x, y, 16, 16, skin);
            Fill(x, y + 4, 16, 4, shirt);
            Fill(x + 4, y, 4, 4, shirt);
        }
        foreach (var (x, y) in new[] { (0, 16), (16, 48) }) // jambes
        {
            Fill(x, y, 16, 16, trousers);
            Fill(x, y + 13, 16, 3, shoes);
            Fill(x + 8, y, 4, 4, shoes);
        }
        return pixels;
    }

    // ---- Récompenses ----

    private bool _redirecting, _push;

    // Le coup d'un joueur est refait à l'identique, sans son auteur : la mort n'a plus de tueur à récompenser. Les
    // plugins chargés avant (softdepend) ont déjà jugé le vrai coup, leurs refus comptent.
    private void OnDamage(PlayerDamageEvent e)
    {
        if (_redirecting)
        {
            e.ApplyKnockback = _push;
            return;
        }
        if (e.Cancelled || !e.Player.IsFake || e.Source.AttackingPlayer is null || Config.GetBool("kill-rewards")) return;
        e.Cancel();
        (_redirecting, _push) = (true, e.ApplyKnockback);
        try
        {
            e.Player.Damage(e.Damage, e.KnockbackOrigin.X, e.KnockbackOrigin.Z, armour: e.Source.Cause is not DamageCause.Magic,
                source: e.Source with { Attacker = null }, knockback: e.Knockback);
        }
        finally
        {
            _redirecting = false;
        }
    }

    // ---- Commandes ----

    public override bool OnCommand(CommandSender sender, string command, string[] args)
    {
        switch (args)
        {
            case ["list"]:
                sender.Reply($"§b{_bodies.Count} faux joueur(s)");
                foreach (var b in _bodies.Values)
                    sender.Reply($"§f{b.Name} §7- " + (b.Player.IsInGame ? $"{Path.GetFileName(b.Player.World.Folder)} {b.Player.Position.X:0.0} {b.Player.Position.Y - BedrockConnection.EyeHeight:0.0} {b.Player.Position.Z:0.0}, vie {b.Player.Health:0}" : "en train d'arriver")
                        + $", comportements : {(b.Behaviours.Count == 0 ? "aucun" : string.Join(", ", b.Behaviours))}");
                return true;
            case ["spawn", var name]:
                name = Configured().FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? name;
                if (!Spawn(name, sender.Reply)) return true;
                if (!Config.Contains("players." + name)) SaveBehaviours(name, []);
                sender.Reply($"§a{name} arrive, et reviendra à chaque démarrage.");
                return true;
            case ["remove", var name]:
                name = Configured().FirstOrDefault(n => n.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? name;
                var known = Config.Contains("players." + name);
                if (known)
                {
                    Config.Set("players." + name, null);
                    Config.Save();
                }
                if (_bodies.Remove(name, out var gone)) gone.Player.Disconnect("Retiré.", DisconnectReason.Unknown);
                sender.Reply(known || gone is not null ? $"§a{name} est retiré du serveur et de la configuration." : $"§c{name} n'est pas un faux joueur.");
                return true;
            case ["tpall"]:
                if (sender.Player is not { } here) sender.Reply("§cCommande réservée aux joueurs.");
                else
                    foreach (var b in _bodies.Values.Where(b => b.Player.IsInGame))
                        Teleport(b, here, Random.Shared.Next(-8, 9), Random.Shared.Next(-8, 9));
                return true;
            case [var name, var action, .. var rest]:
                if ((_bodies.GetValueOrDefault(name) ?? _bodies.Values.FirstOrDefault(b => b.Name.StartsWith(name, StringComparison.OrdinalIgnoreCase))) is not { } body)
                    sender.Reply($"§c{name} n'est pas un faux joueur connecté.");
                else if (!body.Player.IsInGame) sender.Reply($"§c{body.Name} n'est pas encore en jeu.");
                else if (!Control(sender, body, action, rest)) Help(sender);
                return true;
            default:
                Help(sender);
                return true;
        }
    }

    private bool Control(CommandSender sender, Body body, string action, string[] args)
    {
        switch (action, args)
        {
            case ("chat", { Length: > 0 }):
                var text = string.Join(' ', args);
                // Un message du chat est déjà vu de tous ; les réponses d'une commande ne vont qu'au faux joueur.
                if (text.StartsWith('/')) body.Listener = line => sender.Reply($"§7[{body.Name}] §r{line}");
                try { body.Chat(text); }
                finally { body.Listener = null; }
                return true;
            case ("tp", []):
                if (sender.Player is { } here) Teleport(body, here);
                else sender.Reply("§cDepuis la console : /fp <joueur> tp <joueur | x y z>");
                return true;
            case ("tp", [var target]):
                if (Server.Players.FirstOrDefault(p => p.IsInGame && p.Name.Equals(target, StringComparison.OrdinalIgnoreCase)) is { } to) Teleport(body, to);
                else sender.Reply($"§c{target} n'est pas connecté.");
                return true;
            case ("tp", [var sx, var sy, var sz]) when Number(sx) is { } x && Number(sy) is { } y && Number(sz) is { } z:
                body.Player.Teleport(x, y, z);
                return true;
            case ("behaviour" or "behavior", [var which, "on" or "off"]) when AllBehaviours.Contains(which):
                if (args[1] == "on") body.Behaviours.Add(which);
                else body.Behaviours.Remove(which);
                SaveBehaviours(body.Name, body.Behaviours);
                sender.Reply($"§a{body.Name} : {which} {(args[1] == "on" ? "activé" : "désactivé")}.");
                return true;
            case ("form", ["button", _] or ["raw", _, ..]):
                if (body.Form is not { } form || body.Player.ActiveFormCount == 0)
                {
                    sender.Reply("§cAucun formulaire ouvert.");
                    return true;
                }
                var json = string.Join(' ', args[1..]);
                try
                {
                    if (args[0] == "button" && !int.TryParse(json, out _)) return false;
                    JsonDocument.Parse(json).Dispose();
                }
                catch (JsonException e)
                {
                    sender.Reply($"§cJSON illisible : {e.Message}");
                    return true;
                }
                body.Answer(form, json);
                return true;
            case ("interact", []):
                sender.Reply($"§7{body.Name} utilise {body.Player.HeldItem?.Type.Name ?? "sa main"} sur {body.Interact() ?? "le vide"}.");
                return true;
            default:
                return false;
        }
    }

    private static float? Number(string text) =>
        float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && Math.Abs(value) < 30_000_000 ? value : null;

    private static void Teleport(Body body, BedrockConnection to, int dx = 0, int dz = 0) =>
        body.Player.ChangeDimension(to.World, to.Position.X + dx, to.Position.Y - BedrockConnection.EyeHeight, to.Position.Z + dz);

    private void SaveBehaviours(string name, IEnumerable<string> behaviours)
    {
        Config.Set($"players.{name}.behaviours", behaviours.Cast<object>().ToList());
        Config.Save();
    }

    private static void Help(CommandSender sender)
    {
        sender.Reply("§b§lFakePlayer");
        foreach (var (usage, text) in new[]
        {
            ("list", "liste les faux joueurs"), ("spawn <nom>", "en ajoute un"), ("remove <nom>", "en retire un"), ("tpall", "les amène tous à vous"),
            ("<joueur> chat <message ou /commande>", "parle ou lance une commande à sa place"), ("<joueur> tp [joueur | x y z]", "le téléporte"),
            ("<joueur> behaviour <auto_equip_armor|pvp> <on|off>", "change un comportement"),
            ("<joueur> form <button n° | raw json>", "répond au formulaire ouvert"), ("<joueur> interact", "clic droit"),
        })
            sender.Reply($"§b/fp {usage} §7- {text}");
    }
}
