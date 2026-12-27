"""Finish a Linux build_linux.py stage. Supply an unused output .tar.gz path."""
import hashlib,sys,os,re,subprocess,tarfile,json,xml.etree.ElementTree as ET
from pathlib import Path
src=Path(sys.argv[1]).resolve()/"OpenTPI"
archive=Path(sys.argv[2]).resolve()
if archive.exists() or not (src/"game/project.godot").is_file(): raise SystemExit("Check input stage and output")
env=dict(os.environ,DOTNET_ROOT=str(src/"runtime"))
subprocess.run([src/"engine/godot","--headless","--path",".","--script",Path(__file__).with_name("notices.gd").resolve(),"--",src/"Godot-LICENSE.txt"],cwd=src/"game",env=env,check=True,timeout=45)
if (src/"Godot-LICENSE.txt").stat().st_size<20000: raise ValueError("Godot notices")
packages=Path(os.environ.get("NUGET_PACKAGES",str(Path.home()/".nuget/packages")))
out=src/"game/.godot/mono/temp/bin/Debug"
deps=json.loads((out/"OpenTP.deps.json").read_text())
components=[]
for name,entry in deps["libraries"].items():
    if entry["type"]!="package": continue
    root=packages/entry['path']
    nuspec=next(root.glob("*.nuspec"),None)
    if not nuspec: continue
    meta=ET.parse(nuspec).getroot().find("{*}metadata")
    fields=[name]
    for key in ["authors","copyright","license","licenseUrl","projectUrl"]:
        value=meta.findtext("{*}"+key)
        if value: fields.append(value)
    components.append("\n".join(fields))
    for f in root.glob("*"):
        if f.is_file() and f.name.lower() in ["license","license.txt","license.md","licence.txt","thirdpartynotices.txt"]:
            components.append(f.read_text(errors="replace"))
(src/"NuGet-notices.txt").write_text("\n\n".join(components)+"\n")
checks=[]
for f in sorted(src.rglob("*")):
    if f.is_symlink(): raise ValueError(f)
    if not f.is_file(): continue
    rel=f.relative_to(src)
    if f.suffix.lower() in (".wad",".sam",".mp2",".mp3",".flac",".sdt",".md2",".rse",".exe",".ttf",".otpsave",".pdb",".log",".jks",".key",".pem") or set(rel.parts)&{"OGData","extracted","music","saves","mods",".git","tools"}:
        raise ValueError(rel)
    if f.suffix==".cs" and f.stat().st_size: raise ValueError(rel)
    if f.suffix==".ogg" and rel.parent!=Path("game/content/footsteps"): raise ValueError(rel)
    data=f.read_bytes()
    for prefix in [str(src),str(Path(__file__).resolve().parents[2]),os.environ["HOME"]]:
        if len(prefix)>4 and any(prefix.encode(fmt) in data for fmt in ("utf-8","utf-16le")): raise ValueError(rel)
    # The upstream engine embeds Rust's public CI dependency locations.
    # Exempt only the hosted runner registry, never a developer's home.
    inspected=data
    if rel==Path("engine/godot"):
        inspected=data.replace(b"/home/runner/.cargo/registry/src/",b"<cargo-registry>/")
    if re.search(rb'(?:/home/|/Users/|C:\\Users\\)[a-zA-Z0-9._-]+[\\/]',inspected): raise ValueError(rel)
    if rel!=Path("SHA256SUMS"): checks.append(hashlib.sha256(data).hexdigest()+"  "+rel.as_posix())
(src/"SHA256SUMS").write_text("\n".join(checks)+"\n")
def public(info):
    info.uname=info.gname=""
    info.uid=info.gid=0
    return info
with tarfile.open(archive,mode="x:gz",compresslevel=5) as tf:
    tf.add(src,arcname="OpenTPI",filter=public)
print("LINUX_ARCHIVE",len(checks),archive.stat().st_size,hashlib.sha256(archive.read_bytes()).hexdigest())
