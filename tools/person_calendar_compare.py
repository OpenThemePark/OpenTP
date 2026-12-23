"""Compile the actual clock core in isolation; read the paired native receipts."""
from pathlib import Path
import hashlib
import json
import subprocess
import tempfile
from xml.sax.saxutils import quoteattr

ROOT = Path(__file__).resolve().parents[1]
BASE = ROOT/'tools/session-state/person-calendar-r1'
CORE = ROOT/'source/OpenTP.Simulation/Timing/GameTimeFunnyClockCore.cs'
PROGRAM = r"""
using System;
using System.IO;
using System.Text.Json;
using OpenTP.Simulation.Timing;
var rows = JsonSerializer.Deserialize<Row[]>(File.ReadAllText(args[0]))!;
int compared = 0, rejected = 0, swaps = 0;
foreach (var r in rows) {
    if (r.after != unchecked(r.before+1) || r.source != (r.swap ? 77u : r.after))
        throw new Exception("turn/source mismatch");
    if (r.gate != 0) {
        if (r.filetime.HasValue) throw new Exception("unexpected conversion");
        rejected++;
        continue;
    }
    ulong actual = GameTimeFunnyClockCore.ComputeFileTime(r.source, r.scale, r.start);
    if (r.filetime != actual) throw new Exception($"FILETIME diverged at {r}");
    if (r.swap) swaps++;
    compared++;
}
if (compared != 11 || rejected != 14 || swaps != 1) throw new Exception("corpus mismatch");
Console.WriteLine($"PASS FILETIME={compared} bypass={rejected} map_replacement={swaps}");
record Row(uint before,uint after,uint source,uint scale,ulong start,int gate,bool swap,ulong? filetime);
"""


def main():
    receipt = json.loads(BASE.with_suffix('.json').read_text())
    logs = [Path(f'{BASE}-{i}.log') for i in range(2)]
    if receipt['status'] != 'passed' or logs[0].read_bytes() != logs[1].read_bytes():
        raise ValueError('native receipt or paired logs')
    for path in ('OGData/Game.exe','tools/person_calendar_x86.py'):
        if hashlib.sha256((ROOT/path).read_bytes()).hexdigest() != receipt['input_hashes'][path]:
            raise ValueError(path)
    with tempfile.TemporaryDirectory(prefix='person-clock-') as tmp:
        project = Path(tmp)/'Check.csproj'
        project.write_text(f'''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup>
<TargetFramework>net8.0</TargetFramework><OutputType>Exe</OutputType>
<NuGetAudit>false</NuGetAudit></PropertyGroup><ItemGroup>
<Compile Include={quoteattr(str(CORE))}/></ItemGroup></Project>''')
        (Path(tmp)/'Program.cs').write_text(PROGRAM)
        subprocess.run(['dotnet','run','--project',str(project),'--',str(logs[0])],cwd=tmp,check=True)


if __name__ == '__main__':
    main()
