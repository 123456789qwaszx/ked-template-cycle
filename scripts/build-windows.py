from pathlib import Path
import subprocess,sys
project=Path(__file__).resolve().parents[1]
script=project.parent/"ked-presentation-runtime/scripts/template_bundle.py"
subprocess.run([sys.executable,str(script),"--template",project.name,*sys.argv[1:]],check=True)
