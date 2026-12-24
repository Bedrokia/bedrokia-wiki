using System.Collections.Concurrent;
using Bedrokia.Protocol;
using Bedrokia.Server.Core;
using Bedrokia.Server.Entities;

namespace FakePlayer;

/// <summary>Le client d'un faux joueur : la physique et les réponses qu'un vrai jeu enverrait au serveur.</summary>
public sealed class Body(string name, HashSet<string> behaviours)
{
    private const uint Motion = 40, ChangeDimension = 61, Latency = 115;
    private const double Half = 0.3, Height = 1.8;
    private const int RespawnTicks = 40;

    private readonly ConcurrentQueue<byte[]> _answers = new();
    private double _x, _y, _z, _vx, _vy, _vz; // pieds
    private float _yaw, _pitch;
    private bool _onGround, _blocked;
    private int _dead;
    private long _age, _lastFight, _lastSearch = -50, _lastHit;
    private Func<(World? World, double X, double Y, double Z)?>? _target;
    private long _targetId;

    public string Name => name;
    public HashSet<string> Behaviours => behaviours;
    public BedrockConnection Player { get; set; } = null!;
    public uint? Form { get; private set; }

    /// <summary>Reçoit les messages du serveur au faux joueur, le temps d'une commande.</summary>
    public Action<string>? Listener { get; set; }

    // ---- Du serveur au client ----

    /// <summary>Appelé pendant l'envoi, parfois hors du fil du jeu (les mouvements des autres) : retient, n'agit pas.</summary>
    public void Received(byte[] packet)
    {
        var r = new BedrockReader(packet);
        switch (r.VarUInt32())
        {
            case PacketId.MovePlayer when Player is not null && (long)r.VarUInt64() == Player.EntityId:
                Place(r.Float32(), r.Float32(), r.Float32());
                break;
            case ChangeDimension:
                r.VarInt32();
                Place(r.Float32(), r.Float32(), r.Float32());
                break;
            case Motion when Player is not null && (long)r.VarUInt64() == Player.EntityId:
                (_vx, _vy, _vz) = (r.Float32(), r.Float32(), r.Float32());
                break;
            case Latency:
                _answers.Enqueue(packet);
                break;
            case PacketId.ContainerClose:
                r.Bytes(2);
                if (r.Bool()) _answers.Enqueue(packet); // fermé par le serveur : il attend la confirmation
                break;
            case PacketId.ModalFormRequest:
                Form = r.VarUInt32();
                break;
            case PacketId.Text when Listener is { } listener:
                r.Bool();
                var category = r.Byte();
                if ((TextType)r.Byte() is TextType.Popup or TextType.Tip) break;
                if (category == 1) r.String();
                listener(r.String());
                break;
        }
    }

    private void Place(float x, float eyes, float z)
    {
        (_x, _y, _z) = (x, eyes - BedrockConnection.EyeHeight, z);
        (_vx, _vy, _vz) = (0, 0, 0);
    }

    // ---- Du client au serveur ----

    private static BedrockWriter Packet(uint id) => new BedrockWriter().VarUInt32(id);

    public void Tick(FakePlayerPlugin plugin)
    {
        while (_answers.TryDequeue(out var answer)) Player.ReceiveFake(answer);
        _age++;
        if (Player.Dead)
        {
            if (++_dead < RespawnTicks) return;
            _dead = 0;
            _target = null;
            Player.ReceiveFake(Packet(PacketId.Respawn).Vec3(0, 0, 0).Byte(2).VarUInt64((ulong)Player.EntityId).ToArray());
            return;
        }
        if (behaviours.Contains("auto_equip_armor") && _age % 20 == 0) EquipArmour();
        if (behaviours.Contains("pvp")) Fight(plugin);
        Move();
        SendInput();
    }

    /// <summary>À l'arrivée : là où le serveur l'a mis, ou à côté si un autre joueur est exactement là (le spawn).</summary>
    public void Start()
    {
        Place(Player.Position.X, Player.Position.Y, Player.Position.Z);
        if (!Player.Server.Players.Any(p => p != Player && p.IsInGame && p.World == Player.World && p.Position == Player.Position)) return;
        for (var i = 0; i < 20; i++)
        {
            double x = _x + Random.Shared.Next(-3, 4), z = _z + Random.Shared.Next(-3, 4);
            if ((x, z) == (_x, _z) || BlockPhysics.Blocked(Player.World, x, _y, z, Half, Height) || !BlockPhysics.Blocked(Player.World, x, _y - 2, z, Half, Height)) continue;
            Player.Teleport((float)x, (float)_y, (float)z);
            return;
        }
    }

    private void SendInput()
    {
        var w = Packet(PacketId.PlayerAuthInput).Float32(_pitch).Float32(_yaw)
            .Float32((float)_x).Float32((float)_y + BedrockConnection.EyeHeight).Float32((float)_z)
            .Float32(0).Float32(0).Float32(_yaw); // touches, tête
        if (_onGround) w.VarUInt32(1).VarInt32(50); // drapeau « collision verticale »
        else w.VarUInt32(0);
        Player.ReceiveFake(w.VarUInt32(1).VarUInt32(0).VarInt32(0).Bytes(new byte[8]).VarUInt64((ulong)_age).Bytes(new byte[12])
            .Bool(false).Bool(false).Bool(false).ToArray());
    }

    // ponytail: marche, chute, recul et flottaison seulement ; pas d'échelles, de glace ni de courants.
    private void Move()
    {
        var world = Player.World;
        BlockType? At(double y) => world.GetBlock((int)Math.Floor(_x), (int)Math.Floor(y), (int)Math.Floor(_z));
        if (At(Math.Clamp(_y, Chunk.MinY, Chunk.MaxY)) is null) return; // terrain pas encore chargé

        _blocked = false;
        Side(_vx, 0, ref _vx);
        Side(0, _vz, ref _vz);

        // Moins que la hauteur du corps : aucun sol n'est traversé.
        var y = _y + Math.Clamp(_vy, -1.7, 1.7);
        _onGround = false;
        if (BlockPhysics.Blocked(world, _x, y, _z, Half, Height))
        {
            _onGround = _vy <= 0;
            y = _onGround ? BlockPhysics.Land(world, _x, y, _z, _y, Half, Height) : _y;
            _vy = 0;
        }
        _y = y;
        _vy = At(_y + 1)?.Name.EndsWith("water") == true ? 0.1 : (_vy - 0.08) * 0.98; // remonte pour ne pas se noyer
        var friction = _onGround ? 0.546 : 0.91;
        _vx *= friction;
        _vz *= friction;

        void Side(double dx, double dz, ref double speed)
        {
            if (Math.Abs(speed) < 0.003) { speed = 0; return; }
            if (BlockPhysics.Blocked(world, _x + dx, _y, _z + dz, Half, Height))
            {
                if (!_onGround || BlockPhysics.StepUp(world, _x, _y, _z, dx, dz, Half, Height) is not { } step)
                {
                    (speed, _blocked) = (0, true);
                    return;
                }
                _y = step;
            }
            _x += dx;
            _z += dz;
        }
    }

    // ---- Comportements ----

    private static readonly string[] Pieces = ["_helmet", "_chestplate", "_leggings", "_boots"];

    private void EquipArmour()
    {
        var (main, armour) = (Player.Inventory.Main, Player.Inventory.Armour);
        var changed = false;
        for (var i = 0; i < main.Size; i++)
            if (main[i] is { } stack && Array.FindIndex(Pieces, p => stack.Type.Name.EndsWith(p)) is >= 0 and var slot && armour[slot] is null)
            {
                (armour[slot], main[i]) = (stack, null);
                changed = true;
            }
        if (changed) Player.SyncInventory();
    }

    private void Fight(FakePlayerPlugin plugin)
    {
        if (!_onGround) return;
        var idle = plugin.Config.GetInt("pvp.idle-ticks", 500);
        if (idle > 0 && _age - _lastFight > idle)
        {
            _lastFight = _age;
            var (sx, sy, sz) = Player.World.Spawn;
            Player.Teleport(sx + 0.5f + Random.Shared.Next(-3, 4), sy, sz + 0.5f + Random.Shared.Next(-3, 4));
            return;
        }
        if (_age - _lastSearch >= 50)
        {
            _lastSearch = _age;
            FindTarget();
        }
        if (_target?.Invoke() is not { } at || at.World != Player.World)
        {
            _target = null;
            return;
        }
        double dx = at.X - _x, dy = at.Y - _y, dz = at.Z - _z, flat = Math.Sqrt(dx * dx + dz * dz), distance = Math.Sqrt(flat * flat + dy * dy);
        if (distance > 16)
        {
            _target = null;
            return;
        }
        _yaw = (float)(Math.Atan2(-dx, dz) * 180 / Math.PI);
        _pitch = (float)(-Math.Atan2(dy, flat) * 180 / Math.PI);
        if (flat > 2.5)
        {
            (_vx, _vz) = (dx / flat * 0.25, dz / flat * 0.25);
            if (_blocked) _vy = 0.42; // saute
            _lastFight = _age;
        }
        if (distance > plugin.Config.GetDouble("pvp.reach", 4) || _age - _lastHit < 10) return; // un coup plus tôt ne blesse pas
        _lastHit = _lastFight = _age;
        // Pas de vieille requête, « objet sur une entité », aucune action d'inventaire, cible, attaque.
        Player.ReceiveFake(Packet(PacketId.InventoryTransaction).VarInt32(0).Bool(false).VarUInt32(3).VarUInt32(0)
            .VarUInt64((ulong)_targetId).VarInt32(1).ToArray());
    }

    private void FindTarget()
    {
        var best = double.MaxValue;
        void Consider(long id, double x, double y, double z, Func<(World?, double, double, double)?> where)
        {
            double dx = x - _x, dy = y - _y, dz = z - _z, d = dx * dx + dy * dy + dz * dz;
            if (Math.Abs(dx) > 8 || Math.Abs(dy) > 16 || Math.Abs(dz) > 8 || d >= best) return;
            (best, _targetId, _target) = (d, id, where);
        }
        foreach (var p in Player.Server.Players)
            if (p != Player && Alive(p) && p.World == Player.World)
                Consider(p.EntityId, p.Position.X, p.Position.Y - BedrockConnection.EyeHeight, p.Position.Z,
                    () => Alive(p) ? (p.World, p.Position.X, p.Position.Y - BedrockConnection.EyeHeight, p.Position.Z) : null);
        foreach (var m in Player.Server.Mobs.All)
            if (m.World == Player.World)
                Consider(m.EntityId, m.X, m.Y, m.Z, () => m.Health > 0 && Player.Server.Mobs.All.Contains(m) ? (m.World, m.X, m.Y, m.Z) : null);
    }

    private static bool Alive(BedrockConnection p) => p is { IsInGame: true, Dead: false, Vanished: false, GameMode: GameMode.Survival };

    // ---- Commandes ----

    public void Chat(string text) => Player.ReceiveFake(text.StartsWith('/')
        ? Packet(PacketId.CommandRequest).String(text).ToArray()
        : Packets.Text(TextType.Chat, text, name));

    public void Answer(uint form, string json)
    {
        Form = null;
        Player.ReceiveFake(Packet(PacketId.ModalFormResponse).VarUInt32(form).Bool(true).String(json).Bool(false).ToArray());
    }

    /// <summary>Clic droit : sur le bloc visé à moins de 5 blocs, sinon dans le vide. Renvoie ce bloc.</summary>
    public string? Interact()
    {
        double yaw = _yaw * Math.PI / 180, pitch = _pitch * Math.PI / 180;
        double lx = -Math.Sin(yaw) * Math.Cos(pitch), ly = -Math.Sin(pitch), lz = Math.Cos(yaw) * Math.Cos(pitch);
        var last = Cell(0);
        for (var d = 0.0; d <= 5; d += 0.05)
        {
            var cell = Cell(d);
            if (cell == last) continue;
            if (Player.World.GetBlock(cell.X, cell.Y, cell.Z) is { IsAir: false } block)
            {
                var face = last.Y < cell.Y ? 0 : last.Y > cell.Y ? 1 : last.Z < cell.Z ? 2 : last.Z > cell.Z ? 3 : last.X < cell.X ? 4 : 5;
                Use(0, cell, (byte)face);
                return block.Name;
            }
            last = cell;
        }
        Use(1, (0, 0, 0), 0);
        return null;

        (int X, int Y, int Z) Cell(double d) => ((int)Math.Floor(_x + lx * d), (int)Math.Floor(_y + BedrockConnection.EyeHeight + ly * d), (int)Math.Floor(_z + lz * d));
    }

    private void Use(int action, (int X, int Y, int Z) at, byte face)
    {
        var held = Player.HeldItem;
        Player.ReceiveFake(Packet(PacketId.InventoryTransaction).VarInt32(0).Bool(false).VarUInt32(2).VarUInt32(0)
            .VarInt32(action).Byte(0).VarInt32(at.X).VarInt32(at.Y).VarInt32(at.Z).Byte(face).VarInt32(Player.Inventory.SelectedSlot).Byte(0)
            .Int16(held is null ? (short)0 : (short)1).UInt16((ushort)(held?.Count ?? 0)).VarUInt32(0).Bool(false) // le serveur ne lit que « main vide ou non »
            .VarUInt32(held?.BlockRuntimeId ?? 0).ByteArray([]).ToArray());
    }
}
