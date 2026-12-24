# Écrire un plugin

Les plugins sont écrits en C#. Le serveur compile les sources au démarrage : aucun outil à installer. Pour un plugin déjà prêt, voyez la [page des plugins](Catalogue.html).

> [!CAUTION]
>
> Un plugin s'exécute **dans** le serveur, sans bac à sable. Il a accès aux fichiers et au réseau du conteneur. N'installez que des plugins de confiance.

## Installer un plugin

1. Placez-le dans `plugins/`.
2. Redémarrez le serveur.
3. Lisez le bilan dans la console, ou tapez `plugins`.

| Format | Exemple |
|---|---|
| Dossier (conseillé) | `plugins/Hello/` avec `plugin.yml`, et le code dans `src/` ou une DLL |
| Fichier source | `plugins/Hello.cs` |
| DLL | `plugins/Hello.dll` |

- Les bibliothèques d'un plugin vont dans son dossier `libs/`.
- La configuration se trouve dans `plugin_data/<nom>/config.yml`. Une mise à jour du plugin ne l'écrase pas.

## Exemple

`plugins/Hello/plugin.yml`

```yaml
name: Hello
version: 1.0.0
main: Hello.Main
author: Moi
commands:
  hello:
    description: Dit bonjour.
    permission: everyone
```

`plugins/Hello/src/Main.cs`

```csharp
namespace Hello;

public sealed class Main : Plugin
{
    public override bool OnCommand(CommandSender sender, string command, string[] args)
    {
        sender.Reply("§aBonjour !");
        return true;
    }
}
```

Sans `permission`, une commande est réservée aux opérateurs. `depend` et `softdepend` règlent l'ordre de chargement.

D'autres exemples : [`example-plugins.zip`](https://github.com/Bedrokia/bedrokia/releases/latest/download/example-plugins.zip).

## En cas d'erreur

Un plugin cassé n'empêche pas les autres de se charger. La console affiche `[FAILED]`, avec le fichier et la ligne pour une erreur de compilation.

> [!NOTE]
>
> Les plugins PocketMine-MP, Bukkit ou Bedrock Dedicated Server ne fonctionnent pas. Le proxy n'a pas de plugins.
