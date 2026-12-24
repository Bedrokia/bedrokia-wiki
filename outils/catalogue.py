"""Ajoute ou retire un dépôt de docs/_data/catalogue.json, lancé par .github/workflows/catalogue.yml.
Le texte vient d'inconnus : tout est contrôlé ici. Essai : python outils/catalogue.py test"""
import json, os, re, sys
from pathlib import Path

TYPES = ["Plugin", "Pack de ressources", "Carte", "Autre"]
FICHIER = Path(__file__).parent.parent / "docs/_data/catalogue.json"

def lire(ticket):
    """Ticket GitHub -> fiche du catalogue. Lève ValueError avec un message pour l'auteur."""
    parties = re.split(r"^### (Nom|Type|Description|Lien ou fichier|Accord)[ \t]*$", (ticket["body"] or "").replace("\r", ""), flags=re.M)
    champs = {}
    for titre, texte in zip(parties[1::2], parties[2::2]):
        champs.setdefault(titre, texte.strip())
    nom, desc = (" ".join(champs.get(c, "").split()) for c in ("Nom", "Description"))
    if not 1 <= len(nom) <= 40:
        raise ValueError("Le nom doit faire de 1 à 40 caractères.")
    if not 1 <= len(desc) <= 200:
        raise ValueError("La description doit faire de 1 à 200 caractères.")
    if not (nom + desc).isprintable():
        raise ValueError("Le nom ou la description contient un caractère invisible.")
    if champs.get("Type") not in TYPES:
        raise ValueError("Le type n'est pas reconnu.")
    lien = re.search(r"https://github\.com/[\w.-]+/[\w./%+-]+", champs.get("Lien ou fichier", ""), re.A)
    if not lien:
        raise ValueError("Il faut un lien https://github.com/ ou un fichier joint.")
    a, m, j = ticket["created_at"][:10].split("-")
    return {"id": ticket["number"], "nom": nom, "type": champs["Type"], "description": desc,
            "lien": lien[0].rstrip("."), "auteur": ticket["user"]["login"], "date": f"{j}/{m}/{a}"}

def main():
    evenement = json.loads(Path(os.environ["GITHUB_EVENT_PATH"]).read_text(encoding="utf8"))
    ticket = evenement["issue"]
    fiches = [f for f in json.loads(FICHIER.read_text(encoding="utf8")) if f["id"] != ticket["number"]]
    if evenement["action"] == "labeled":
        try:
            fiches.append(lire(ticket))
        except ValueError as e:
            with open(os.environ["GITHUB_OUTPUT"], "a", encoding="utf8") as sortie:
                sortie.write(f"erreur={e}\n")
            sys.exit(str(e))
    fiches.sort(key=lambda f: f["nom"].lower())
    FICHIER.write_text(json.dumps(fiches, ensure_ascii=False, indent=2) + "\n", encoding="utf8", newline="\n")

def test():
    def t(nom="Hello", type_="Plugin", desc="Dit bonjour", lien="[h.zip](https://github.com/user-attachments/files/1/h.zip)"):
        return {"number": 3, "created_at": "2026-12-24T10:00:00Z", "user": {"login": "x"},
                "body": f"### Nom\r\n\r\n{nom}\r\n\r\n### Type\n\n{type_}\n\n### Description\n\n{desc}\n\n### Lien ou fichier\n\n{lien}\n\n### Accord\n\n- [X] ok"}
    f = lire(t())
    assert (f["nom"], f["lien"], f["date"]) == ("Hello", "https://github.com/user-attachments/files/1/h.zip", "24/12/2026")
    for mauvais in (t(nom="a" * 41), t(nom="a\u202eb"), t(type_="Virus"), t(desc=""), t(lien="https://exemple.com/x"),
                    t(lien="javascript:alert(1)"), t(lien="https://github.com.exemple.com/a/b"), {**t(), "body": None}):
        try:
            lire(mauvais)
        except ValueError:
            continue
        raise AssertionError(mauvais["body"])
    print("Tout est bon")

if __name__ == "__main__":
    test() if sys.argv[1:] == ["test"] else main()
