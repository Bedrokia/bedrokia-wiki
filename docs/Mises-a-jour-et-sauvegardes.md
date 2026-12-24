# Mises à jour et sauvegardes

## Mettre à jour

1. Faites une sauvegarde.
2. Vérifiez la variable **Version** : `latest`, ou un tag précis.
3. Arrêtez le serveur.
4. Lancez **Settings → Reinstall Server**.
5. Démarrez.

La réinstallation remplace seulement l'exécutable. Le script ne supprime ni monde, ni joueur, ni plugin, ni réglage. C'est pareil pour le proxy.

> [!IMPORTANT]
>
> Redémarrer ne met **pas** à jour. Changer `VERSION` sans réinstaller ne fait rien.

**À la main** : remplacez le fichier `bedrokia` (ou `bedrokia-proxy`), puis redémarrez.

> [!TIP]
>
> Pour un parc de serveurs, choisissez un tag précis plutôt que `latest`. Chaque modification du projet publie une nouvelle version : testez-la d'abord.

**Revenir en arrière** : remettez l'ancien tag et réinstallez. La lecture d'un monde récent par une version plus ancienne est **non testée** : restaurez aussi la sauvegarde.

## Sauvegarder

| À garder | Pourquoi |
|---|---|
| `worlds/` | Mondes, Nether compris |
| `players/` | Inventaires et positions |
| `plugins/`, `plugin_data/` | Plugins et leurs données |
| `resource_packs/` | Packs |
| `server.properties`, `permissions.json`, fichiers `.txt` | Réglages et listes |
| `data/` | Identité du serveur : les jeux la mémorisent à la première connexion |
| `proxy.properties`, `servers.properties` | Pour le proxy |

> [!WARNING]
>
> `data/nethernet-identity.pem` est une clé privée. Ne la partagez pas et ne la publiez pas.

Le serveur enregistre le monde toutes les 60 secondes par défaut (`autosave-interval`), et à l'arrêt.

- **Le plus sûr** : arrêter, sauvegarder, redémarrer.
- **Serveur allumé** : tapez `save-all` juste avant. Des fichiers peuvent encore changer pendant la copie.
