# Installer l'egg Bedrokia

## Avant de commencer

| Besoin | Détail |
|---|---|
| Machine | Linux **x64** (aucun binaire ARM n'est publié) |
| Port | Une allocation IPv4, ouverte en **TCP et UDP** |
| Sortie internet | HTTPS vers GitHub et Xbox Live ; UDP vers `stun.l.google.com:19302` si l'allocation est en `0.0.0.0` |

## Étapes

1. Dans le panel : **Admin → Nests → Import Egg**, puis choisissez [`egg-bedrokia.json`](eggs/egg-bedrokia.json) (clic droit, « Enregistrer le lien »).
2. Créez un serveur avec cet egg et une allocation.
3. Laissez les variables par défaut pour un premier essai.
4. Attendez la fin de l'installation, puis démarrez.
5. Le serveur est prêt quand la console affiche `Listening on port`.
6. Dans Minecraft : **Jouer → Serveurs → Ajouter un serveur**, avec l'adresse et le port de l'allocation.

> [!TIP]
>
> Pour devenir opérateur, tapez `op <pseudo>` dans la console.

## Ce que fait l'egg

- **Installation** : il télécharge le fichier `bedrokia` depuis les [releases GitHub](https://github.com/Bedrokia/bedrokia/releases).
- **Démarrage** : il copie `bedrokia` vers `.bedrokia-run` et lance la copie. Le fichier `bedrokia` reste ainsi remplaçable. Comptez donc deux fois sa taille sur le disque.
- **Arrêt** : il envoie `stop`. Le serveur déconnecte les joueurs, arrête les plugins et sauvegarde.

## Fichiers créés

| Fichier ou dossier | Contenu |
|---|---|
| `server.properties` | Réglages du serveur |
| `worlds/` | Mondes |
| `players/` | Données des joueurs |
| `plugins/`, `plugin_data/` | Plugins, et leurs données |
| `resource_packs/` | Packs de ressources (`.mcpack`, `.zip` ou dossiers) |
| `permissions.json` | Groupes et permissions |
| `ops.txt`, `white-list.txt`, `banned-players.txt` | Listes de joueurs, créées au premier ajout |
| `data/` | Clé d'identité du serveur (à garder secrète) |
| `server.log` | Journal |

Suite : [Variables et ports](Variables-et-ports.md)
