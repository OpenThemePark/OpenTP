"""Build the portable Linux folder from a prepared Godot .NET project.
Requires the matching dotnet SDK, imported project interface assets, a Godot
.NET executable with its GodotSharp folder, and the .NET 8 runtime folder.
Use a new empty staging directory. Never copy a checkout or sample profile.
"""
import argparse, hashlib, os, re, shutil, subprocess
from pathlib import Path

parser=argparse.ArgumentParser(description=__doc__)
parser.add_argument("stage", type=Path)
parser.add_argument("godot", type=Path)
parser.add_argument("runtime", type=Path)
parser.add_argument("angle", type=Path)
args=parser.parse_args()
root=Path(__file__).resolve().parents[2]
work=args.stage.resolve()
work.mkdir(parents=True, exist_ok=False)
src=work/"build"
dest=work/"OpenTPI"
game=dest/"game"
engine=dest/"engine"
here=Path(__file__).parent

def cp(a,b):
    if a.is_symlink() or not a.is_file():
        raise ValueError(a)
    b.parent.mkdir(parents=True,exist_ok=True)
    shutil.copy2(a,b)

def sha(p):
    return hashlib.sha256(p.read_bytes()).hexdigest()

# Separate source tree. No local acceptance programs, prior obj, generated
# source, editor server or credentials from the build environment.
for d in ("scripts","source/OpenTP.Files","source/OpenTP.Simulation","addons/tpi_loader"):
    for f in (root/d).rglob("*"):
        rel=f.relative_to(root)
        if f.suffix not in (".cs",".csproj") or set(rel.parts)&{"obj","bin"} or f.name.endswith("ModelAcceptance.cs"):
            continue
        cp(f,src/rel)
for name in ("OpenTP.csproj","project.godot"):
    cp(root/name,src/name)
if (root/"NuGet.Config").exists():
    cp(root/"NuGet.Config",src/"NuGet.Config")
subprocess.run(["dotnet","build","OpenTP.csproj","--nologo","-v:q","-p:NuGetAudit=false",
                "-p:DebugType=None","-p:DebugSymbols=false",f"-p:PathMap={src}=/src",
                "-p:Optimize=true","-p:UseSharedCompilation=false"],cwd=src,check=True)
out=Path(".godot/mono/temp/bin/Debug")
for f in (src/out).iterdir():
    if f.suffix in (".dll",".json"):
        cp(f,game/out/f.name)
for f in (src/"scripts").rglob("*.cs"):
    rel=f.relative_to(src)
    # Godot resolves the script in the compiled assembly by its resource path.
    (game/rel).parent.mkdir(exist_ok=True,parents=True)
    (game/rel).touch()
    uid=root/(str(rel)+".uid")
    if uid.is_file():
        cp(uid,game/uid.relative_to(root))
project=(root/"project.godot").read_text().replace("[application]", "[application]\nrun/debug_menu=false").replace('config/icon="uid://gnxvftcmtfp3"','config/icon="res://icon.svg"').splitlines()
(game/"project.godot").write_text("\n".join(line for line in project if not line.startswith(("McpInteractionServer=","enabled=PackedStringArray(\"res://addons/")))+"\n")

(game/"scenes").mkdir()
(game/"scenes/main.tscn").write_text(re.sub(r' uid="uid://[^"]+"', '', (root/"scenes/main.tscn").read_text()))
for f in (root/"shaders").iterdir():
    if f.suffix in (".gdshader",".gdshaderinc",".uid"):
        cp(f, game/f.relative_to(root))
for d in ("content/theme","content/catalog","content/input","content/footsteps"):
    for f in (root/d).iterdir():
        if f.is_file() and f.suffix in (".cfg",".png",".ogg",".md",".txt"):
            cp(f,game/f.relative_to(root))
for f in [root/"icon.svg",*root.glob("content/input/*.png"),*root.glob("content/catalog/*.png"),*root.glob("content/footsteps/*.ogg")]:
    rel=f.relative_to(root)
    cp(f,game/rel)
    imp=Path(str(f)+".import")
    cp(imp,game/imp.relative_to(root))
    for generated in re.findall(r'res://(\.godot/imported/[A-Za-z0-9._-]+)',imp.read_text()):
        cp(root/generated,game/generated)
cp(args.angle,game/"native/libopentpi_flyingride_angle.so")
cp(args.godot,engine/"godot")
for folder in ("Api/Debug",):
    for f in (args.godot.parent/"GodotSharp"/folder).glob("*"):
        if f.suffix in (".dll",".json"):
            cp(f,engine/"GodotSharp"/folder/f.name)
for folder in ("shared/Microsoft.NETCore.App","host/fxr"):
    for f in (args.runtime/folder).glob("8.0.*/*"):
        if f.is_file():
            cp(f,dest/"runtime"/f.relative_to(args.runtime))
for f in ("dotnet","LICENSE.txt","ThirdPartyNotices.txt"):
    cp(args.runtime/f,dest/"runtime"/f)
for name in ("OpenTPI.sh","Diagnostic.sh","Lisez-moi.txt"):
    cp(here/name,dest/name)
    if name.endswith(".sh"):
        (dest/name).chmod(0o755)
# Some unsigned NuGet binaries contain a developer's absolute debugger path.
# Only replace the path of a CodeView entry in the distributable copy. Never
# rewrite an assembly with a signature or change any executable instructions.
def portable_debug_names(f):
    import pefile
    binary=bytearray(f.read_bytes())
    with pefile.PE(data=bytes(binary),fast_load=True) as pe:
        pe.parse_data_directories(directories=[6])
        for item in getattr(pe,"DIRECTORY_ENTRY_DEBUG",[]):
            if item.struct.Type!=2: continue
            start=item.struct.PointerToRawData
            end=start+item.struct.SizeOfData
            if end>len(binary) or binary[start:start+4]!=b"RSDS": continue
            path=bytes(binary[start+24:end]).split(bytes(1))[0]
            filename=re.split(rb"[\\/]",path)[-1]
            if filename==path or not filename.lower().endswith(b".pdb"): continue
            dirs=pe.OPTIONAL_HEADER.DATA_DIRECTORY
            clr=dirs[14].VirtualAddress
            if not clr or dirs[4].Size or pe.get_dword_at_rva(clr+16)&8 or pe.get_dword_at_rva(clr+36):
                raise ValueError(f"Cannot shorten signed PDB reference in {f.name}")
            binary[start+24:end]=filename.ljust(end-start-24,bytes(1))
            print("Relative debug name",f.name)
    f.write_bytes(binary)
for f in (game/out).glob("*.dll"):
    if f.name.startswith(("AuroraLib.","Zio.")):
        portable_debug_names(f)
blocked=["/home/","/var/home/","/Users/","C:\\Users\\",str(root),str(work)]
for f in sorted(dest.rglob("*")):
    if not f.is_file(): continue
    if f.suffix.lower() in (".pdb",".wad",".exe",".sam",".md2",".otpsave",".mp2",".flac",".mp3",".jks",".key"):
        raise ValueError(f)
    data=f.read_bytes()
    for prefix in blocked:
        for codec in ("utf-8","utf-16le"):
            pos=data.find(prefix.encode(codec))
            if pos<0: continue
            # Engine and framework contain literals used to detect e.g. /home/.
            if prefix in blocked[:4] and not re.search(r'(?:/home/|/Users/|C:\\Users\\)[A-Za-z0-9_.-]+[\\/]',data[pos:pos+200].decode(codec,errors="ignore")):
                continue
            raise ValueError(f"Local path in {f.relative_to(dest)}")
print("Portable build",sha(game/out/"OpenTP.dll"))
