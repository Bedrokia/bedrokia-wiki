// Test de charge de Bedrokia : le vrai moteur (tick, IA, chunks, compression) avec des joueurs simulés en mémoire.
// Pas de réseau : ni WebRTC, ni chiffrement DTLS. Usage : charge <joueurs> <mobs> <explorateurs> [secondes]
using System.Diagnostics;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using Bedrokia.Protocol;
using Bedrokia.Server;
using Bedrokia.Server.Core;
using Bedrokia.Server.Entities;
using Bedrokia.Server.Network;

const BindingFlags Prive = BindingFlags.NonPublic | BindingFlags.Instance;
const int Cote = 28, Vue = 8, Chauffe = 200; // zone de 28 x 28 chunks déjà générée, distance de vue 8, 10 s de chauffe
int joueurs = int.Parse(args[0]), mobs = int.Parse(args[1]), explorateurs = int.Parse(args[2]);
var mesure = (args.Length > 3 ? int.Parse(args[3]) : 60) * 20;

var dossier = Directory.CreateTempSubdirectory("bedrokia-charge").FullName;
var server = new BedrokiaServer(new ServerConfig
{
    WorldsDirectory = dossier, Port = 0, Seed = 1, OnlineMode = false, ViewDistance = Vue, MaxPlayers = 1000,
    SpawnAnimals = false, SpawnMonsters = false, // nombre de mobs fixe, géré ici
    AutosaveInterval = 60, // valeur par défaut : une sauvegarde par minute de mesure
}, new Logger(LogLevel.Error, null));
server.InitWorldForTesting();
var world = server.World;
var generateur = new Compteur(world.Generator); // compte les chunks vraiment générés
typeof(Bedrokia.Server.Game.World).GetField("<Generator>k__BackingField", Prive)!.SetValue(world, generateur);
world.Time = 18000; // nuit : les monstres attaquent
var hasard = new Random(1);

var montre = Stopwatch.StartNew();
await Task.WhenAll(from x in Enumerable.Range(0, Cote) from z in Enumerable.Range(0, Cote) select world.GetChunkAsync(x, z));
var pregen = Cote * Cote / montre.Elapsed.TotalSeconds;

typeof(BedrokiaServer).GetMethod("SaveWorld", Prive)!.Invoke(server, [true]); // monde déjà sur le disque

server.Events.PlayerDamage += e => e.Cancelled = true; // la foule ne doit pas tuer ses cibles

float Sol(int x, int z) => world.LoadedChunk(x >> 4, z >> 4) is { } c ? c.Height(x & 15, z & 15) + 1 : 100;
var connexions = (List<BedrockConnection>)typeof(BedrokiaServer).GetField("_connections", Prive)!.GetValue(server)!;
var peau = PlayerPackets.Skin(JsonDocument.Parse("{}").RootElement);
var tous = new List<(BedrockConnection Joueur, Memoire Transport, bool Explore)>();
for (var i = 0; i < joueurs + explorateurs; i++)
{
    var explore = i >= joueurs;
    int x = explore ? Cote * 16 - 8 : hasard.Next(Cote * 16), z = explore ? (i - joueurs) * 20 * 16 : hasard.Next(Cote * 16);
    var transport = new Memoire();
    var joueur = new BedrockConnection(server, transport, 1000 + i) { Info = new PlayerInfo(Guid.NewGuid(), 1000 + i, $"Bot{i}", "", -1, peau), Position = (x + 0.5f, Sol(x, z) + BedrockConnection.EyeHeight, z + 0.5f), IsInGame = true };
    joueur.Codec.EnableCompression(256);
    server.AddPlayer(joueur);
    connexions.Add(joueur);
    typeof(BedrockConnection).GetMethod("OnRequestChunkRadius", Prive)!.Invoke(joueur, [Vue]);
    tous.Add((joueur, transport, explore));
}

MobKind[] especes = [MobKind.Zombie, MobKind.Skeleton, MobKind.Spider, MobKind.Cow, MobKind.Sheep, MobKind.Wolf, MobKind.Pig, MobKind.Chicken];
void Remplir()
{
    for (var essais = 0; server.Mobs.All.Count < mobs && essais < mobs * 2; essais++)
    {
        var (px, _, pz) = tous[hasard.Next(Math.Max(1, joueurs))].Joueur.Position;
        int x = Math.Clamp((int)px + hasard.Next(-24, 25), 0, Cote * 16 - 1), z = Math.Clamp((int)pz + hasard.Next(-24, 25), 0, Cote * 16 - 1);
        server.Mobs.Spawn(especes[hasard.Next(especes.Length)], x + 0.5, Sol(x, z), z + 0.5);
    }
}

// Part de la zone visible (197 chunks) déjà reçue par les explorateurs, relevée chaque seconde
var zone = new List<double>();
static bool Vu(long cle, BedrockConnection j)
{
    var (cx, cz) = Bedrokia.Server.Game.World.UnpackChunkKey(cle);
    var (px, pz) = j.ChunkPosition;
    return (cx - px) * (cx - px) + (cz - pz) * (cz - pz) <= Vue * Vue;
}
var temps = new List<double>(mesure);
var moi = Process.GetCurrentProcess();
long octets = 0, chunksAvant = 0, mobsSomme = 0;
var cpu = TimeSpan.Zero;
double pic = 0, sauvegarde = 0, maxHors = 0;
using var horloge = new PeriodicTimer(TimeSpan.FromMilliseconds(50));
for (var t = 0; t < Chauffe + mesure; t++)
{
    if (t == Chauffe)
    {
        moi.Refresh();
        cpu = moi.TotalProcessorTime;
        octets = tous.Sum(j => Interlocked.Read(ref j.Transport.Octets));
        chunksAvant = Interlocked.Read(ref generateur.Nombre);
        montre.Restart();
    }
    if (t % 20 == 0)
    {
        if (t >= Chauffe && explorateurs > 0)
            zone.Add(tous.Where(j => j.Explore).Average(j => j.Joueur.SentChunks.Count(c => Vu(c, j.Joueur)) / 197.0 * 100));
        Remplir();
        moi.Refresh();
        if (t >= Chauffe)
            pic = Math.Max(pic, moi.WorkingSet64 / 1048576.0);
    }
    foreach (var (joueur, _, explore) in tous)
    {
        var (x, y, z) = joueur.Position;
        if (explore)
            x += 0.5f; // 10 blocs par seconde, tout droit vers du terrain neuf
        else
        {
            x = Math.Clamp(x + hasard.NextSingle() * 0.4f - 0.2f, 1, Cote * 16 - 2);
            z = Math.Clamp(z + hasard.NextSingle() * 0.4f - 0.2f, 1, Cote * 16 - 2);
        }
        var octetsPaquet = new BedrockWriter().Float32(0).Float32(hasard.NextSingle() * 360).Float32(x).Float32(y).Float32(z).ToArray();
        server.RunOnMainThread(() =>
        {
            var lecteur = new BedrockReader(octetsPaquet);
            joueur.OnPlayerAuthInput(ref lecteur);
        });
    }
    var debut = Stopwatch.GetTimestamp();
    server.Tick();
    var finTick = Stopwatch.GetElapsedTime(debut).TotalMilliseconds;
    if (t >= Chauffe)
    {
        temps.Add(finTick);
        if (server.CurrentTick % (20 * 60) == 0)
            sauvegarde = Math.Max(sauvegarde, finTick);
        else
            maxHors = Math.Max(maxHors, finTick);
        mobsSomme += server.Mobs.All.Count;
    }
    await horloge.WaitForNextTickAsync();
}
var duree = montre.Elapsed.TotalSeconds;
moi.Refresh();
temps.Sort();
double P(double p) => Math.Round(temps[Math.Min(temps.Count - 1, (int)(temps.Count * p))], 2);
Console.WriteLine(JsonSerializer.Serialize(new
{
    joueurs, mobs, explorateurs, mobs_moyens = mobsSomme / mesure, ticks = mesure,
    tps = Math.Round(Math.Min(20, mesure / duree), 2),
    mspt_moyen = Math.Round(temps.Average(), 2), mspt_p95 = P(0.95), mspt_p99 = P(0.99), mspt_max_hors_sauvegarde = Math.Round(maxHors, 2), tick_sauvegarde_ms = Math.Round(sauvegarde, 1),
    cpu_pourcent_1_coeur = Math.Round((moi.TotalProcessorTime - cpu).TotalSeconds / duree * 100, 1),
    ram_max_mo = Math.Round(pic),
    chunks_par_s = Math.Round((Interlocked.Read(ref generateur.Nombre) - chunksAvant) / duree, 1),
    zone_recue_pourcent = zone.Count > 0 ? Math.Round(zone.Average(), 1) : 100,
    debit_total_ko_s = Math.Round((tous.Sum(j => Interlocked.Read(ref j.Transport.Octets)) - octets) / duree / 1024, 1),
    pregeneration_chunks_par_s = Math.Round(pregen, 1),
    coeurs_vus = Environment.ProcessorCount,
}));
Directory.Delete(dossier, recursive: true);
Environment.Exit(0);

sealed class Memoire : IGameTransport
{
    public long Octets;
    public IPEndPoint RemoteEndPoint { get; } = new(IPAddress.Loopback, 19132);
    public ECDsa? PeerPublicKey => null;
    public void Send(byte[] batch) => Interlocked.Add(ref Octets, batch.Length);
    public void Disconnect(string reason) { }
}

sealed class Compteur(Bedrokia.Server.Game.IWorldGenerator vrai) : Bedrokia.Server.Game.IWorldGenerator
{
    public long Nombre;
    public long Seed => vrai.Seed;
    public (int X, int Y, int Z) FindSpawn() => vrai.FindSpawn();
    public Bedrokia.Server.Game.Chunk Generate(int x, int z)
    {
        var chunk = vrai.Generate(x, z);
        Interlocked.Increment(ref Nombre);
        return chunk;
    }
}
