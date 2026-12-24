# Installer Bedrokia Proxy

Le proxy sert à relier **plusieurs** serveurs Bedrokia. Pour un seul serveur, il est inutile.

> [!WARNING]
>
> Lisez aussi [Proxy et réseau](Proxy-et-reseau.md) : sans pare-feu, les serveurs derrière le proxy sont ouverts à l'usurpation de pseudo.

## Étapes

1. **Admin → Nests → Import Egg**, puis choisissez [`egg-bedrokia-proxy.json`](eggs/egg-bedrokia-proxy.json) (clic droit, « Enregistrer le lien »).
2. Créez un serveur avec cet egg. Donnez-lui le **port public** des joueurs (TCP et UDP).
3. Laissez la variable **GitHub token** vide : le dépôt est public.
4. Démarrez une première fois. Le proxy crée `proxy.properties` et `servers.properties`.
5. Remplissez `servers.properties` :

   ```properties
   # Serveur rejoint à la connexion
   default=lobby

   lobby=172.18.0.1:19135
   survie=172.18.0.1:19136
   ```

6. Sur **chaque** serveur Bedrokia de la liste, mettez la variable **Xbox Live authentication** sur `off`.
7. Bloquez les ports de ces serveurs aux joueurs.

`servers.properties` est relu tout seul : pas besoin de redémarrer. En cas d'erreur dans le fichier, le proxy garde l'ancienne liste et l'écrit dans la console.

> [!NOTE]
>
> Dans Pterodactyl, `127.0.0.1` désigne le conteneur du proxy lui-même. Utilisez l'adresse Docker de la machine (souvent `172.18.0.1`) ou une IP privée.

## Réglages (`proxy.properties`)

| Clé | Défaut | Rôle | Remplie par le panel |
|---|---|---|---|
| `server-port` | `19132` | Port des joueurs | Oui |
| `webrtc-ports` | `auto` | Un seul port UDP, ou une plage | Oui |
| `public-ip` | vide | Adresse annoncée aux joueurs | Oui |
| `force-resources` | `off` | Oblige à accepter les packs du proxy | Non |

## Console

| Commande | Effet |
|---|---|
| `list` | Joueurs connectés et leur serveur |
| `send <joueur> <serveur>` | Déplace un joueur (ne marche pas si le pseudo contient un espace) |
| `stop` | Arrête le proxy |

## Packs de ressources

Placez-les dans `resource_packs/` **du proxy**, puis redémarrez-le. Les packs des serveurs derrière le proxy ne sont pas envoyés aux joueurs.
