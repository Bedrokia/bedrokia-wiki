# Refaire les mesures

`Program.cs` lance le vrai moteur Bedrokia en mémoire, avec des joueurs, mobs et explorateurs simulés. Sans réseau.

1. Clonez le moteur à côté de ce dossier : `git clone https://github.com/Bedrokia/bedrokia`
2. Compilez (SDK .NET 10) :

```bash
dotnet publish bench/charge.csproj -c Release -r linux-x64 --self-contained -p:PublishSingleFile=true -p:MoteurSrc=$PWD/bedrokia/src -o pub
cp pub/Bedrokia.Tests bench/charge
```

3. Lancez la série dans Docker (environ 30 minutes) : `bash bench/serie.sh`
4. Mettez `passage-1.jsonl` et `passage-2.jsonl` dans `bench/resultats/`, puis lancez `python bench/rapport.py` : tableau et graphiques sont refaits.

Un seul scénario : `bash bench/un.sh <joueurs> <mobs> <explorateurs> [secondes]`.

Ne lancez pas ce test sur une machine qui a des joueurs en ligne sans limiter le CPU.
