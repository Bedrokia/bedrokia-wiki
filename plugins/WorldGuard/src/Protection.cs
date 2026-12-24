using System.Numerics;
using System.Text.RegularExpressions;
using Bedrokia.Server.Entities;

namespace WorldGuard;

/// <summary>Applique les drapeaux aux événements. N'annule que ce qui ne l'est pas déjà, et ne rétablit jamais rien.</summary>
public sealed class Protection(WorldGuardPlugin plugin)
{
    // Ouvrent, basculent ou déclenchent : drapeau use. Les conteneurs passent par ContainerOpen (chest-access).
    private static readonly Regex Use = new("_door$|trapdoor|fence_gate|_button$|:lever$|_repeater$|_comparator$|daylight_detector|:noteblock$|anvil$|:grindstone$|:beacon$|:bell$", RegexOptions.Compiled);
    // Changent le bloc ou son contenu : drapeau interact.
    private static readonly Regex Interact = new("frame$|campfire$|composter$|cake$|respawn_anchor|jukebox|lectern|decorated_pot|chiseled_bookshelf|_shelf$|straw_bed|candle|_sign$|flower_pot|cave_vines|sweet_berry|beehive|bee_nest|cauldron|:vault$|statue|dragon_egg|_fence$", RegexOptions.Compiled);
    // Sans effet sur un bloc : les laisser aux autres plugins (menus à la boussole...).
    private static readonly Regex Harmless = new("compass$|:clock$|book$|_sword$|ender_pearl$|:bow$|crossbow$|:shield$|fishing_rod$|snowball$|splash_potion$|lingering_potion$", RegexOptions.Compiled);

    // Sans effet au clic pour le moteur, mais un autre plugin peut les labourer dès cet événement, avant ItemUse.
    private static readonly Regex Ground = new(":(grass_block|dirt|grass_path|farmland)$", RegexOptions.Compiled);
    // Ce qu'un projectile casse ou allume.
    private static readonly Regex Fragile = new("decorated_pot|:tnt$|campfire$|candle", RegexOptions.Compiled);

    private sealed class Tracked(World world, Vector3 at, (int X, int Y, int Z) block)
    {
        public World World = world;
        public Vector3 At = at; // les pieds
        public (int X, int Y, int Z) Block = block;
    }

    private readonly Dictionary<BedrockConnection, Tracked> _tracked = [];
    private readonly Dictionary<BedrockConnection, long> _warned = [];
    private string _blast = "other-explosion"; // l'explosion en cours : ses dégâts suivent dans le même appel

    private BedrokiaServer Server => plugin.Server;

    private static int F(double v) => (int)Math.Floor(v);
    private static Vector3 Feet(BedrockConnection p) => new(p.Position.X, p.Position.Y - BedrockConnection.EyeHeight, p.Position.Z);
    private static (int X, int Y, int Z) Block(Vector3 v) => (F(v.X), F(v.Y + 0.01), F(v.Z));

    private IReadOnlyList<Region> At(World world, int x, int y, int z) => plugin.Of(world).At(x, y, z);
    private IReadOnlyList<Region> At(World world, double x, double y, double z) => At(world, F(x), F(y + 0.01), F(z));
    private IReadOnlyList<Region> At(BedrockConnection p) => At(p.World, Feet(p).X, Feet(p).Y, Feet(p).Z);

    /// <summary>Vrai, et le joueur est prévenu, s'il n'a pas ce droit ici.</summary>
    private bool Refused(BedrockConnection p, IReadOnlyList<Region> set, string flag)
    {
        if (Regions.May(set, Regions.Key(p.Name), flag) || p.HasPermission("worldguard.bypass"))
            return false;
        Warn(p, set, "§cVous n'avez pas le droit de faire cela ici.");
        return true;
    }

    public bool Refused(BedrockConnection p, int x, int y, int z, string flag) => Refused(p, At(p.World, x, y, z), flag);

    private void Warn(BedrockConnection p, IReadOnlyList<Region> set, string message)
    {
        if (Environment.TickCount64 - _warned.GetValueOrDefault(p, -1000) < 1000)
            return;
        _warned[p] = Environment.TickCount64;
        p.SendMessage(Regions.Text(set, "deny-message") ?? message);
    }

    // ponytail: liquides, pistons et explosions ne disent pas leur monde. Tout monde dont les blocs correspondent est
    // pris : au pire on protège trop, à coordonnées et blocs identiques. À simplifier si le moteur donne le monde.
    private bool AnyWorld(Func<World, bool> denied, Func<World, bool> matches) => Server.Worlds.Any(w => denied(w) && matches(w));

    public void Register(ServerEvents events)
    {
        Blocks(events);
        Clicks(events);
        Fights(events);
        Nature(events);
        Players(events);
        plugin.ScheduleRepeating(10, 10, Poll);
    }

    private void Blocks(ServerEvents events)
    {
        events.BlockBreak += e =>
        {
            if (plugin.WandClick(e.Player, e.X, e.Y, e.Z, first: true)) e.Cancel();
            else if (!e.Cancelled && Refused(e.Player, e.X, e.Y, e.Z, "block-break")) e.Cancel();
        };
        events.BlockPlace += e => { if (!e.Cancelled && Refused(e.Player, e.X, e.Y, e.Z, "block-place")) e.Cancel(); };
        events.PlayerBucketFill += e => { if (!e.Cancelled && Refused(e.Player, e.X, e.Y, e.Z, "block-break")) e.Cancel(); };
        events.PlayerBucketEmpty += e => { if (!e.Cancelled && Refused(e.Player, e.X, e.Y, e.Z, "block-place")) e.Cancel(); };
        events.SignChange += e => { if (!e.Cancelled && Refused(e.Player, e.Pos.X, e.Pos.Y, e.Pos.Z, "block-place")) e.Cancel(); };
    }

    private void Clicks(ServerEvents events)
    {
        events.PlayerInteractBlock += e =>
        {
            var (x, y, z) = (e.Position.X, e.Position.Y, e.Position.Z);
            if (plugin.WandClick(e.Player, x, y, z, first: false)) { e.Cancel(); return; }
            if (e.Cancelled) return;
            var name = e.Block.Name;
            var flag = Use.IsMatch(name) ? "use" : !name.StartsWith("minecraft:") || Interact.IsMatch(name) ? "interact" : null;
            if (flag is not null ? Refused(e.Player, x, y, z, flag)
                : Ground.IsMatch(name) && e.Player.HeldItem is { } held && ItemRefused(e.Player, held, x, y, z, e.Face)) e.Cancel();
        };
        // Accroupi, le clic ne passe pas par l'événement précédent.
        events.ItemUse += e =>
        {
            if (plugin.WandClick(e.Player, e.X, e.Y, e.Z, first: false)) { e.Cancel(); return; }
            if (!e.Cancelled && ItemRefused(e.Player, e.Item, e.X, e.Y, e.Z, e.Face)) e.Cancel();
        };
        // Un bateau se pose aussi sur l'eau visée, sans bloc cliqué.
        events.PlayerItemUse += e =>
        {
            if (!e.Cancelled && VehicleManager.ForItem(e.Item.Type.Name) is not null && Refused(e.Player, At(e.Player), "vehicle-place")) e.Cancel();
        };
        events.ContainerOpen += e =>
        {
            if (!e.Cancelled && e.ContainerKind != "EnderChest" && Refused(e.Player, e.Position.X, e.Position.Y, e.Position.Z, "chest-access")) e.Cancel();
        };
        events.PlayerInteractEntity += e =>
        {
            if (e.Cancelled) return;
            if (Server.Decorations.Find(e.EntityId) is { } stand ? Refused(e.Player, At(stand.World, stand.X, stand.Y, stand.Z), "block-break")
                : e.Mob is { } mob && Refused(e.Player, At(e.Player.World, mob.X, mob.Y, mob.Z), "interact")) e.Cancel();
        };
        events.VehicleEnter += e => { if (!e.Cancelled && Refused(e.Player, At(e.Player), "ride")) e.Cancel(); };
        events.VehicleDamage += e =>
        {
            if (!e.Cancelled && Refused(e.Player, At(e.Vehicle.World, e.Vehicle.X, e.Vehicle.Y, e.Vehicle.Z), "vehicle-destroy")) e.Cancel();
        };
        events.PlayerBedEnter += e => { if (!e.Cancelled && Refused(e.Player, e.X, e.Y, e.Z, "sleep")) e.Cancel(); };
    }

    private bool ItemRefused(BedrockConnection p, ItemStack held, int x, int y, int z, int face)
    {
        var item = held.Type.Name;
        if (Harmless.IsMatch(item) || item is "minecraft:bucket" or "minecraft:water_bucket" or "minecraft:lava_bucket") return false;
        var flag = item is "minecraft:flint_and_steel" or "minecraft:fire_charge" ? "lighter"
            : VehicleManager.ForItem(item) is not null ? "vehicle-place" : "block-place";
        var (dx, dy, dz) = face switch { 0 => (0, -1, 0), 1 => (0, 1, 0), 2 => (0, 0, -1), 3 => (0, 0, 1), 4 => (-1, 0, 0), 5 => (1, 0, 0), _ => (0, 0, 0) };
        // Un bloc se pose à côté du bloc cliqué ; les autres objets agissent sur l'un ou l'autre.
        return Refused(p, x + dx, y + dy, z + dz, flag)
            || (held.Block is null || item == "minecraft:snow_layer") && Refused(p, x, y, z, flag);
    }

    private void Fights(ServerEvents events)
    {
        events.PlayerDamage += e =>
        {
            if (e.Cancelled) return;
            var set = At(e.Player);
            if (Regions.State(set, "invincible") == true
                || e.Source.Cause == DamageCause.Fall && Regions.State(set, "fall-damage") == false
                || e.Source.Cause == DamageCause.Explosion && Regions.State(set, _blast) == false
                || e.Source.AttackingMob is not null && Regions.State(set, "mob-damage") == false
                || e.Source.AttackingPlayer is { } attacker && attacker != e.Player && NoPvp(attacker, set)) e.Cancel();
        };
        // Avant l'impact : les flèches enflammées et le recul ne passent pas par PlayerDamage.
        events.ProjectileHit += e =>
        {
            if (e.Cancelled || e.OwnerId == 0 || Server.Players.FirstOrDefault(p => (ulong)p.EntityId == e.OwnerId) is not { } owner) return;
            if (e.TargetEntityId != 0 && e.TargetEntityId != e.OwnerId
                && Server.Players.FirstOrDefault(p => (ulong)p.EntityId == e.TargetEntityId) is { } target && NoPvp(owner, At(target))) { e.Cancel(); return; }
            // ponytail: l'événement ne dit pas quelle potion ; les bonnes sont donc refusées aussi près d'un autre joueur sans PvP.
            if (e.Identifier is ProjectileManager.SplashPotion or ProjectileManager.LingeringPotion
                && Server.Players.Any(p => p != owner && p.IsInGame && p.World == owner.World
                    && Vector3.Distance(e.HitPosition, new(p.Position.X, p.Position.Y, p.Position.Z)) <= 4 && NoPvp(owner, At(p)))) { e.Cancel(); return; }
            var (x, y, z) = (F(e.HitPosition.X), F(e.HitPosition.Y), F(e.HitPosition.Z));
            if (e.TargetEntityId == 0 && owner.World.GetBlock(x, y, z) is { } struck && Fragile.IsMatch(struck.Name) && Refused(owner, x, y, z, "block-break")) { e.Cancel(); return; }
            if (e.Identifier != ProjectileManager.EnderPearl) return;
            var landing = At(owner.World, e.HitPosition.X, e.HitPosition.Y, e.HitPosition.Z);
            if (Regions.State(landing, "enderpearl") == false && !owner.HasPermission("worldguard.bypass")) e.Cancel();
        };
        events.ProjectileLaunch += e =>
        {
            if (e.Cancelled || e.Identifier != ProjectileManager.EnderPearl) return;
            Deny(e, e.Player, "enderpearl", "§cPas de perle de l'Ender ici.");
        };
        events.EntityDamage += e =>
        {
            if (e.Cancelled || e.Entity.World is not { } world) return;
            var set = At(world, e.Entity.X, e.Entity.Y, e.Entity.Z);
            if (e.Source.Cause == DamageCause.Explosion && Regions.State(set, _blast) == false
                || (e.Killer ?? e.Source.AttackingPlayer) is { } killer && !e.Entity.Kind.Hostile && Refused(killer, set, "damage-animals")) e.Cancel();
        };
        events.EntitySpawn += e =>
        {
            if (e.Cancelled || e.Entity.World is not { } world) return;
            var set = At(world, e.X, e.Y, e.Z);
            if (Regions.State(set, "mob-spawning") == false
                || Regions.Text(set, "deny-spawn") is { } denied && denied.Split(',').Contains(e.Entity.Kind.Id.Replace("minecraft:", ""))) e.Cancel();
        };
    }

    private bool NoPvp(BedrockConnection attacker, IReadOnlyList<Region> victim)
    {
        if (Regions.State(victim, "pvp") != false && Regions.State(At(attacker), "pvp") != false)
            return false;
        Warn(attacker, victim, "§cLe PvP est désactivé ici.");
        return true;
    }

    private void Nature(ServerEvents events)
    {
        events.Explosion += e =>
        {
            // La TNT est reconnue à sa force (4), le wagon de TNT et le creeper à leur place.
            bool Here(double x, double y, double z) => Math.Abs(x - e.Position.X) + Math.Abs(y - e.Position.Y) + Math.Abs(z - e.Position.Z) < 0.05;
            _blast = e.Radius == 4 || Server.Vehicles.All.Any(v => Here(v.X, v.Y + 0.35, v.Z)) ? "tnt"
                : e.Radius == 3 && _creeper == e.Position ? "creeper-explosion" : "other-explosion";
        };
        events.EntityDespawn += e => { if (e.Entity.Kind == MobKind.Creeper) _creeper = new((float)e.Entity.X, (float)(e.Entity.Y + 0.5), (float)e.Entity.Z); };
        events.ExplosionBlocks += e =>
        {
            if (e.Cancelled || e.Blocks.Count == 0) return;
            var wither = Server.Mobs.All.Any(m => m.Kind == MobKind.Wither && new Vector3((float)m.X, (float)m.Y, (float)m.Z) == e.Position);
            var flag = wither ? "wither-damage" : _blast;
            var blocks = e.Blocks.ToList();
            foreach (var world in Server.Worlds.Where(w => blocks.All(b => w.GetBlock(b.X, b.Y, b.Z) is { IsAir: false })).ToList())
                e.Blocks.RemoveAll(b => !Regions.May(At(world, b.X, b.Y, b.Z), null, flag));
        };
        events.FluidFlow += e =>
        {
            if (e.Cancelled) return;
            var kind = e.FluidBlock.Name.Contains("lava") ? "lava" : "water";
            if (AnyWorld(w => Regions.State(At(w, e.To.X, e.To.Y, e.To.Z), kind + "-flow") == false,
                    w => w.GetBlock(e.From.X, e.From.Y, e.From.Z)?.Name.Contains(kind) == true || kind == "water" && w.IsWaterlogged(e.From.X, e.From.Y, e.From.Z))) e.Cancel();
        };
        events.PistonPush += e =>
        {
            if (e.Cancelled || e.AttachedBlocks.Count == 0) return;
            // Le premier bloc touche la tête : à 1 case il est poussé, à 2 il est tiré.
            var (first, at) = (e.AttachedBlocks[0], e.Pos);
            var (dx, dy, dz) = (first.X - at.X, first.Y - at.Y, first.Z - at.Z);
            if (Math.Abs(dx + dy + dz) == 2) (dx, dy, dz) = (-dx / 2, -dy / 2, -dz / 2);
            bool Denied(World w)
            {
                var piston = At(w, at.X, at.Y, at.Z);
                bool Bad(int x, int y, int z)
                {
                    var set = At(w, x, y, z);
                    // Un piston posé hors d'une région ne touche pas aux blocs de celle-ci.
                    return Regions.State(set, "pistons") is { } state ? !state : !Regions.May(set, null, "build") && set.Any(r => !r.IsGlobal && !piston.Contains(r));
                }
                return Regions.State(piston, "pistons") == false || e.AttachedBlocks.Any(b => Bad(b.X, b.Y, b.Z) || Bad(b.X + dx, b.Y + dy, b.Z + dz));
            }
            if (AnyWorld(Denied, w => w.GetBlock(at.X, at.Y, at.Z)?.Name.EndsWith("piston") == true)) e.Cancel();
        };
        events.LeavesDecay += e => { if (!e.Cancelled && Regions.State(At(e.World, e.X, e.Y, e.Z), "leaf-decay") == false) e.Cancel(); };
    }

    private Vector3 _creeper; // il est retiré juste avant d'exploser

    // Drapeau permis sauf deny, même pour les membres.
    private void Deny(CancellableEvent e, BedrockConnection p, string flag, string message)
    {
        if (e.Cancelled) return;
        var set = At(p);
        if (Regions.State(set, flag) != false || p.HasPermission("worldguard.bypass")) return;
        e.Cancel();
        Warn(p, set, message);
    }

    private void Players(ServerEvents events)
    {
        events.PlayerDropItem += e => Deny(e, e.Player, "item-drop", "§cVous ne pouvez pas jeter d'objet ici.");
        events.PlayerPickupItem += e =>
        {
            if (!e.Cancelled && Regions.State(At(e.Player), "item-pickup") == false && !e.Player.HasPermission("worldguard.bypass")) e.Cancel();
        };
        events.PlayerExhaust += e => { if (!e.Cancelled && Regions.State(At(e.Player), "hunger") == false) e.Cancel(); };
        events.PlayerChat += e => Deny(e, e.Player, "send-chat", "§cVous ne pouvez pas parler ici.");
        events.PlayerCommand += e =>
        {
            if (e.Cancelled) return;
            var set = At(e.Player);
            if (set.Count == 0) return;
            var line = string.Join(' ', e.CommandLine.ToLowerInvariant().Trim().TrimStart('/').Split(' ', StringSplitOptions.RemoveEmptyEntries));
            bool Listed(string list) => list.Split(',').Any(c => line == c || line.StartsWith(c + " "));
            if (!(Regions.Text(set, "blocked-cmds") is { } blocked && Listed(blocked) || Regions.Text(set, "allowed-cmds") is { } allowed && !Listed(allowed))
                || e.Player.HasPermission("worldguard.bypass")) return;
            e.Cancel();
            Warn(e.Player, set, "§cCette commande est interdite ici.");
        };
        events.PlayerMove += e =>
        {
            if (e.Cancelled) return;
            var to = new Vector3(e.To.X, e.To.Y - BedrockConnection.EyeHeight, e.To.Z);
            if (!Step(e.Player, to, exit: true)) e.Cancel();
        };
        events.PlayerRespawn += e => _tracked.Remove(e.Player);
        events.PlayerQuit += e => { _tracked.Remove(e.Player); _warned.Remove(e.Player); };
    }

    // Les téléportations et les véhicules n'ont pas d'événement de déplacement : rattrapés deux fois par seconde.
    private void Poll()
    {
        foreach (var p in Server.Players.Where(p => p.IsInGame && !p.Dead).ToList())
        {
            if (Step(p, Feet(p), exit: p.Riding is not null))
                continue;
            var back = _tracked[p];
            if (!Server.Worlds.Contains(back.World)) { _tracked.Remove(p); continue; }
            if (p.Riding is not null) Server.Vehicles.Dismount(p, teleport: false);
            if (back.World == p.World) p.Teleport(back.At.X, back.At.Y, back.At.Z);
            else p.ChangeDimension(back.World, back.At.X, back.At.Y, back.At.Z);
        }
    }

    /// <summary>Le joueur passe à cet endroit ; faux si entry ou exit l'interdit.</summary>
    private bool Step(BedrockConnection p, Vector3 to, bool exit)
    {
        var block = Block(to);
        var last = _tracked.GetValueOrDefault(p);
        if (last is not null && last.Block == block && last.World == p.World)
            return true;
        var set = At(p.World, block.X, block.Y, block.Z);
        if (last is null)
        {
            _tracked[p] = new Tracked(p.World, to, block);
            Greet(p, set, [], "greeting");
            return true;
        }
        // Relu à chaque fois : une région créée ou relue autour d'un joueur ne doit pas le figer sur place.
        var before = At(last.World, last.Block.X, last.Block.Y, last.Block.Z);
        if (set.Count > 0 || before.Count > 0)
        {
            var name = Regions.Key(p.Name);
            if (set.Any(r => !before.Contains(r)) && Regions.State(set, "entry", name) == false && !p.HasPermission("worldguard.bypass"))
            {
                Warn(p, set, "§cVous ne pouvez pas entrer ici.");
                return false;
            }
            if (exit && before.Any(r => !set.Contains(r)) && Regions.State(before, "exit", name) == false && !p.HasPermission("worldguard.bypass"))
            {
                Warn(p, before, "§cVous ne pouvez pas sortir d'ici.");
                return false;
            }
            Greet(p, before, set, "farewell");
            Greet(p, set, before, "greeting");
        }
        (last.World, last.At, last.Block) = (p.World, to, block);
        return true;
    }

    private static void Greet(BedrockConnection p, IReadOnlyList<Region> set, IReadOnlyList<Region> other, string flag)
    {
        foreach (var r in set)
            if (!other.Contains(r) && r.Flags.TryGetValue(flag, out var text))
                p.SendMessage(text.Replace("%player%", p.Name));
    }
}
