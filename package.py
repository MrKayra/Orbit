from pathlib import Path
import hashlib,json,zipfile
import sys
v=Path(__file__).resolve().parent
s=v/'installer'
p=Path(sys.argv[1])
(v/'dist').mkdir(exist_ok=True)
dest=v/'dist'/'Orbit-3.47.40-Automatic-Installer.zip'
dll=(v/'source-files/bin/Release/net8.0/OrbitMenu.dll').read_bytes()
def sha(b):return hashlib.sha256(b).hexdigest().upper()
m=json.loads((p/'Package.json').read_bytes())
m.update(Version='3.47.40',PluginVersion='3.47.40',InstallerRevision=3,PluginSHA256=sha(dll),Files=[])
data={f.name:f.read_bytes() for f in s.iterdir() if f.is_file()}
release=v/'releases'/'3.47.40'
for f in [*(v/'licenses').glob('*-LICENSE.txt'), release/'Changes-3.47.40.md', release/'Quick-Guide-3.47.40.md', v/'docs'/'THIRD-PARTY.md']:
 data[f.name]=f.read_bytes()
data['START-HERE.txt']=data['Quick-Guide-3.47.40.md']
for a in ['install','install-x86']:
 for f in (p/a).rglob('*'):
  if f.is_file():data[f.relative_to(p).as_posix()]=dll if f.name=='OrbitMenu.dll' else f.read_bytes()
with zipfile.ZipFile(dest,'w',8) as z:
 for n,b in sorted(data.items()):
  z.writestr(n,b)
  m['Files'].append(dict(Path=n,SHA256=sha(b)))
 z.writestr('Package.json',json.dumps(m,indent=2))
with zipfile.ZipFile(dest) as z:
 assert z.testzip()==None

print(len(data),sha(dest.read_bytes()))
