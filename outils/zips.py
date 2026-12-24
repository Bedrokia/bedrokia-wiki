"""Refait les archives de docs/telecharger à partir de plugins/. Usage : python outils/zips.py"""
import zipfile
from pathlib import Path
racine = Path(__file__).parent.parent
for dossier in sorted((racine / "plugins").iterdir()):
    with zipfile.ZipFile(racine / f"docs/telecharger/{dossier.name}.zip", "w", zipfile.ZIP_DEFLATED) as z:
        for f in sorted(dossier.rglob("*")):
            if f.is_file():
                # Date fixe : l'archive ne change que si le plugin change
                z.writestr(zipfile.ZipInfo(f"{dossier.name}/{f.relative_to(dossier).as_posix()}"), f.read_bytes(), zipfile.ZIP_DEFLATED)
    print(dossier.name, "OK")
