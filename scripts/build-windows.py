"""Validate the exact Cycle materials before starting a Unity build."""
import os
from pathlib import Path
import subprocess
import sys
import tempfile

project = Path(__file__).resolve().parents[1]
scripts = project.parent / "ked-presentation-runtime/scripts"
sys.dont_write_bytecode = True
sys.path.insert(0, str(scripts))
import template_bundle as bundle

args = sys.argv[1:]
if "--help" not in args and "-h" not in args:
    library = os.environ.get("KED_AUTHORING", project.parent / "ked-launcher/lib/R03/St.Authoring.dll")
    with tempfile.TemporaryDirectory(prefix="Cycle R03 ") as temp:
        for name in ("sample-project", "Starter"):
            source = project / name
            if name == "Starter" and not source.exists():
                continue  # The packager copies the checked sample to Starter.
            material = Path(temp) / name
            bundle.copy_sample(source, material, bundle.project_files(project, name))
            subprocess.run(["pwsh", "-NoProfile", "-File", project / "scripts/Test-R03Cycle.ps1",
                            "-Library", library, "-CheckMaterial", material], check=True)
    if not any(arg == "--output" or arg.startswith("--output=") for arg in args):
        args += ["--output", str(project / "Builds/R03")]

subprocess.run([sys.executable, scripts / "template_bundle.py", "--template", project.name, *args], check=True)
