#!/bin/bash
# Un scénario dans un conteneur jetable : 4 cœurs, 3 Go, priorité CPU basse, sans réseau.
D="$(cd "$(dirname "$0")" && pwd)"
exec docker run --rm --network none --cpus 4 --cpu-shares 64 --memory 3g --memory-swap 3g \
  --user 1000:1000 --entrypoint /b/charge -v "$D:/b:ro" --tmpfs /tmp:size=1g,mode=1777 -w /tmp \
  ghcr.io/parkervcp/yolks:debian "$@"
