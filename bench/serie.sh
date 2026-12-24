#!/bin/bash
# Toute la série : joueurs, mobs, explorateurs. Deux passages, l'un après l'autre.
cd "$(dirname "$0")"
for passage in 1 2; do
  for s in "20 0 0" "50 0 0" "100 0 0" "200 0 0" "20 100 0" "20 300 0" "20 50 2" "0 0 10" "0 0 20" "50 100 5" "100 200 10"; do
    ./un.sh $s 60 >> "passage-$passage.jsonl" 2>> erreurs.txt
  done
done
touch fini
