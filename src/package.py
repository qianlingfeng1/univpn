"""Build the standalone launcher from known vendor components. Never package the user's config or logs."""
from pathlib import Path
import os,sys,subprocess,hashlib,json,zipfile,struct
from native import root,pefile
base=Path(__file__).resolve().parent
os.chdir(base)
out=base/'build'
out.mkdir(exist_ok=True)
ui=out/'ui'
slots=out/'project'
csc=Path(os.environ['SystemRoot'])/'Microsoft.NET/Framework/v4.0.30319/csc.exe'
def compile_cs(arch,target,args):
    subprocess.run([str(csc),'/nologo','/target:winexe','/platform:'+arch,'/out:'+str(target),
        '/optimize+','/win32icon:'+str(ui/'image/ICON.ico'),'/r:System.Windows.Forms.dll','/r:System.Drawing.dll',
        '/r:System.Web.Extensions.dll','/r:System.ServiceProcess.dll',*args],check=True)
if '--refresh' in sys.argv or not (out/'ui-map.json').exists():
    subprocess.run([sys.executable,'ui_map.py'],check=True)
for file in ('build.py','link_panels.py'):
    subprocess.run([sys.executable,file],check=True)
compile_cs('x86',ui/'UniVPN.exe',['/baseaddress:0x11000000',str(base/'ui/Front.cs'),str(base/'ui/Tray.cs'),str(ui/'Panels.cs')])
layout=json.loads((slots/'layout.json').read_text())
assert layout['A']==layout['B']
L=layout['A']
for label,tag in [('A','UDskA1'),('B','UDskB2')]:
    engine=pefile.PE(str(slots/(tag+'CS.exe')))
    panel=pefile.PE(str(ui/('Panel'+label+'.dll')))
    for pe in [panel,engine]:assert pe.verify_checksum()
    for key,loc in [('EngineFolder',0x446e2d),('Template',0x426f0a),('Integrity',0x4274c5),('Template',0x42865b),('Template',0x4285a6)]:
        target=loc+7+struct.unpack('<i',engine.get_data(loc-0x400000+3,4))[0]
        assert engine.get_offset_from_rva(target-0x400000)==L[key]
    assert panel.get_offset_from_rva(panel.get_dword_at_rva(0xb1283)-panel.OPTIONAL_HEADER.ImageBase)==L['UiFolder']
    assert panel.get_offset_from_rva(struct.unpack_from('<I',panel.__data__,0x879e)[0]-panel.OPTIONAL_HEADER.ImageBase)==L['UiGuid']
    for k in ('UiFolder','EngineFolder','Template','Integrity'):
        b=panel.__data__ if k.startswith('Ui') else engine.__data__
        assert b[L[k]:L[k]+9]==b'@PROFILE@'
    assert panel.__data__[L['UiGuid']:L['UiGuid']+39]==b'{00000000-0000-0000-0000-000000000000}\0'
    assert engine.__data__[L['EngineGuid']:L['EngineGuid']+78]==b'{00000000-0000-0000-0000-000000000000}\0'*2
zipname=out/'package.zip'
with zipfile.ZipFile(zipname,'w',compression=zipfile.ZIP_DEFLATED,compresslevel=6) as z:
    def add(path,name):
        assert path.is_file() and not path.is_symlink() and '/config/' not in name and '/log/' not in name
        z.write(path,name)
    for name in ('UniVPN.exe','libcrypto-1_1.dll','libgcc_s_dw2-1.dll','libssl-1_1.dll','libstdc++-6.dll','libwinpthread-1.dll','Qt5Core.dll','Qt5Gui.dll','Qt5Network.dll','Qt5Widgets.dll','zlib1.dll',
                 'help/help_en.html','help/help_zh.html','platforms/qwindows.dll','imageformats/qico.dll','language/language.ini','language/1033/l_UILabel.ini','language/2052/l_UILabel.ini','image/ICON.ico'):
        add(ui/name,'ui/'+name)
    add(ui/'image/Customized/customized.ini','ui/image/Customized/customized.ini')
    for tag,label in [('UDskA1','A'),('UDskB2','B')]:
        for suffix in ('CS.exe','PromoteService.exe'):add(slots/(tag+suffix),'slots/'+tag+suffix)
        add(ui/('Panel'+label+'.dll'),'slots/Panel'+label+'.dll')
    for name in ['epsdll.dll','EPSShellHook.dll','EPSShellHook64.dll','libcrypto-1_1-x64.dll','libgmcrypto-1_1-x64.dll','libgmcrypto-1_1.dll','libgmssl-1_1-x64.dll','libgmssl-1_1.dll','libssl-1_1-x64.dll','libwinpthread-1.dll','eps_software.xml']:
        add(root/'serviceclient'/name,'backend/serviceclient/'+name)
    # epsdll.dll launches both signed vendor helpers by their original filenames.
    for name,sha in {
        'UniVPNUserConsole.exe':'00febf87026852b27fa231c0bba05e5a0a3f22c381d2b5f0f7624cf6f5abdd54',
        'UniVPNUserShell.exe':'8279513710a14b1e1e71280234800b2aadc2f9abd97fdf6895b0c6d5a20ed6d7'
    }.items():
        source=root/'serviceclient'/name
        if hashlib.sha256(source.read_bytes()).hexdigest()!=sha:
            raise ValueError('Unexpected host check version: '+name)
        add(source,'backend/serviceclient/'+name)
    add(root/'promote/libwinpthread-1.dll','backend/promote/libwinpthread-1.dll')
    for name in ['OemVista.inf','tap0901.cat','tap0901.sys']:add(root/'driver/ev'/name,'tap/'+name)
    for name in ['libssl-1_1-x64.dll','libcrypto-1_1-x64.dll']:add(root/name,'backend/'+name)
    print('Resources:',len(z.namelist()))
digest=hashlib.sha256(zipname.read_bytes()).hexdigest()
# Old engines can contain machine-specific paths and adapter GUIDs.
# Omit their fingerprints in a fresh checkout. Only a local upgrade needs them.
legacy=base/'legacy.local.json'
previous=json.loads(legacy.read_text(encoding='ascii')) if legacy.exists() else [None,None]
if not isinstance(previous,list) or len(previous)!=2 or any(
        h is not None and (not isinstance(h,str) or len(h)!=64 or any(c not in '0123456789abcdef' for c in h))
        for h in previous):
    raise ValueError('Expected two optional legacy SHA-256 values')
(out/'Layout.cs').write_text(
    'internal static partial class Portable {\n'
    +''.join(f' const int {k}={v};\n' for k,v in L.items())
    +f' const string PackageHash="{digest}";\n'
    +' static readonly string[] Previous={'+','.join(json.dumps(h) for h in previous)+'};\n'
    +'}\n')
target=base.parent/'UniVPN 多连接.exe'
compile_cs('x64',target,['/resource:'+str(zipname)+',package.zip','/r:System.IO.Compression.dll','Portable.cs','Prepare.cs','TapDevice.cs',str(out/'Layout.cs')])
print('File:',target.name,'bytes:',target.stat().st_size)
