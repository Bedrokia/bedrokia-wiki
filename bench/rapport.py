"""Résultats bruts -> tableaux de docs/Performances.md et graphiques SVG. Usage : python bench/rapport.py"""
import json, re
from html import escape
from pathlib import Path

racine = Path(__file__).parent.parent
passages = [[json.loads(l) for l in f.read_text(encoding="utf8").splitlines() if l.strip()]
            for f in sorted((racine / "bench/resultats").glob("passage-*.jsonl"))]
essais = {}
for ligne in (l for p in passages for l in p):
    essais.setdefault((ligne["joueurs"], ligne["mobs"], ligne["explorateurs"]), []).append(ligne)

def moyenne(cle, champ): return sum(l[champ] for l in essais[cle]) / len(essais[cle])
def pire(cle, champ): return max(l[champ] for l in essais[cle])
def fr(x, n=1): return f"{x:.{n}f}".replace(".", ",")
def nom(cle):
    j, m, e = cle
    return " + ".join([f"{j} joueurs"] * (j > 0) + [f"{m} mobs"] * (m > 0) + [f"{e} explorateurs"] * (e > 0))

def chunks(c):
    if not c[2]:
        return "– | –"
    return f"{fr(moyenne(c,'chunks_par_s'))} | {fr(moyenne(c,'zone_recue_pourcent'),0)} %"

lignes = ["| Scénario | TPS | MSPT moyen | p95 | p99 | Pire tick hors sauvegarde | Tick de sauvegarde (avant correction) | CPU (100 % = 1 cœur) | RAM max | Chunks générés/s | Zone reçue par les explorateurs | Données de jeu |",
          "|" + "---|" * 12]
for c in essais:
    lignes.append(f"| {nom(c)} | {fr(moyenne(c,'tps'),2)} | {fr(moyenne(c,'mspt_moyen'))} ms | {fr(moyenne(c,'mspt_p95'))} ms | {fr(moyenne(c,'mspt_p99'))} ms "
                  f"| {fr(pire(c,'mspt_max_hors_sauvegarde'))} ms | {fr(pire(c,'tick_sauvegarde_ms'),0)} ms | {fr(moyenne(c,'cpu_pourcent_1_coeur'),0)} % "
                  f"| {fr(pire(c,'ram_max_mo'),0)} Mo | {chunks(c)} | {fr(moyenne(c,'debit_total_ko_s'),0)} Ko/s |")

def barres(fichier, titre, cles, champ, unite, n=1):
    vals = [(nom(c), moyenne(c, champ)) for c in cles]
    haut, maxi = 62 + 34 * len(vals), max(v for _, v in vals) or 1
    o = [f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 760 {haut}" width="760" height="{haut}" role="img" aria-label="{escape(titre)}" font-family="system-ui,sans-serif">',
         f'<rect width="760" height="{haut}" rx="8" fill="#15121f"/><text x="20" y="30" font-size="16" font-weight="600" fill="#f1eef8">{escape(titre)}</text>']
    for i, (n_, v) in enumerate(vals):
        y, l = 50 + 34 * i, max(4, 390 * v / maxi)
        o.append(f'<text x="250" y="{y+15}" text-anchor="end" font-size="13" fill="#aaa3bd">{escape(n_)}</text>'
                 f'<path d="M260 {y}h{l-4:.1f}a4 4 0 0 1 4 4v12a4 4 0 0 1 -4 4h-{l-4:.1f}z" fill="#8b5cf6"/>'
                 f'<text x="{268+l:.1f}" y="{y+15}" font-size="13" fill="#f1eef8">{fr(v, n)} {unite}</text>')
    (racine / "docs/images" / fichier).write_text("".join(o) + "</svg>\n", encoding="utf8", newline="\n")

assert all(len(l) == 2 for l in essais.values()), "chaque scénario doit avoir deux passages"
joueurs = [c for c in essais if not c[1] and not c[2]]
barres("mspt-joueurs.svg", "Temps moyen d'un tick selon les joueurs (limite : 50 ms)", joueurs, "mspt_moyen", "ms")
barres("cpu.svg", "CPU utilisé (100 % = un cœur entier)", list(essais), "cpu_pourcent_1_coeur", "%", 0)
barres("chunks.svg", "Part de la zone visible reçue par les explorateurs", [c for c in essais if c[2]], "zone_recue_pourcent", "%", 0)
barres("sauvegarde.svg", "Durée du tick de sauvegarde automatique, une fois par minute", list(essais), "tick_sauvegarde_ms", "ms", 0)

page = racine / "docs/Performances.md"
texte = page.read_text(encoding="utf8")
texte = re.sub(r"(<!-- tableau -->\n).*?(\n<!-- fin -->)", lambda m: m[1] + "\n" + "\n".join(lignes) + "\n" + m[2], texte, flags=re.S)
page.write_text(texte, encoding="utf8", newline="\n")
print("\n".join(lignes))
