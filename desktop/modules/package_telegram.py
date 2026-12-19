"""Package the embeddable Python distribution and Flowseal proxy without a launcher."""
import shutil
import sys
from pathlib import Path

runtime, source, target = map(Path, sys.argv[1:])
if not (runtime/"python313._pth").is_file() or not (source/"proxy/tg_ws_proxy.py").is_file():
    raise SystemExit("Expected Python 3.13 embedded runtime and TG WS Proxy source")
target.mkdir(parents=True,exist_ok=True)
for f in runtime.iterdir():
    if f.name in {"bin","Scripts","python.cat"} or f.suffix.lower()==".exe":
        continue
    if f.is_dir():
        shutil.copytree(f,target/f.name,dirs_exist_ok=True,ignore=shutil.ignore_patterns("*.exe","__pycache__"))
    else:
        shutil.copyfile(f,target/f.name)
shutil.copytree(source/"proxy",target/"proxy",dirs_exist_ok=True,ignore=shutil.ignore_patterns("__pycache__"))
shutil.copyfile(source/"LICENSE",target/"Flowseal-LICENSE")
