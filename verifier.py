"""Vérifie les eggs (JSON) et les liens internes du dépôt. Usage : python verifier.py"""
import json, re
from pathlib import Path

racine = Path(__file__).parent
erreurs = []
for egg in (racine / "docs/eggs").glob("*.json"):
    d = json.loads(egg.read_text(encoding="utf8"))
    fichiers = json.loads(d["config"]["files"])
    json.loads(d["config"]["startup"])
    declarees = {v["env_variable"] for v in d["variables"]}
    for nom in re.findall(r"server\.build\.env\.(\w+)", json.dumps(fichiers)):
        if nom not in declarees:
            erreurs.append(f"{egg.name} : variable {nom} non déclarée")
wiki = racine / "docs"
for page in [racine / "README.md", *wiki.glob("*.md")]:
    for lien in re.findall(r"\]\(([^)\s]+)\)", page.read_text(encoding="utf8")):
        if lien.startswith(("http", "#")):
            continue
        cible = page.parent / lien.split("#")[0]
        if not cible.exists() and not cible.with_name(cible.name + ".md").exists():
            erreurs.append(f"{page.name} : lien cassé {lien}")
print("\n".join(erreurs) or "Tout est bon")
raise SystemExit(bool(erreurs))
