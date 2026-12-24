# Bedrokia pour les hébergeurs

Ce wiki explique comment proposer **Bedrokia** et **Bedrokia Proxy** sur Pterodactyl.

| Logiciel | Rôle | Egg |
|---|---|---|
| **Bedrokia** | Serveur Minecraft Bedrock écrit en C# / .NET 10 | `egg-bedrokia.json` |
| **Bedrokia Proxy** | Relie plusieurs serveurs Bedrokia : le joueur change de serveur sans quitter le proxy | `egg-bedrokia-proxy.json` |

## L'essentiel

- Version du jeu : Bedrock **1.26.70 / 1.26.71** (protocole 2259).
- Un seul fichier exécutable Linux x64, **.NET est inclus**.
- Un seul port par serveur, en **TCP et UDP**.
- Téléchargement public, sans compte ni jeton GitHub.
- Licence Apache 2.0.

## Par où commencer

1. [Installer l'egg Bedrokia](Installation-de-l-egg.md)
2. [Régler les variables et les ports](Variables-et-ports.md)
3. Pour un réseau : [installer le proxy](Installation-du-proxy.md), puis lire [Proxy et réseau](Proxy-et-reseau.md)

> [!WARNING]
> Un serveur placé derrière le proxy tourne en `xbox-auth=off`. Il ne doit **jamais** être joignable par les joueurs. Voir [Proxy et réseau](Proxy-et-reseau.md).

> [!NOTE]
> Bedrokia est un projet jeune. Lisez les [limites connues](Limites-connues.md) avant de le vendre, et les [performances](Performances.md) pour les mesures.
