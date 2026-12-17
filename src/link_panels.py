"""Link two build-specific GUI components for the x86 UniDesk front end.
The Win32 loader resolves imports and relocations. No in-process modification.
"""
import hashlib,json,shutil,collections
from native import *
out=Path('build/ui')
out.mkdir(exist_ok=True,parents=True)
bdir=Path('build/project')
uiA=Module(bdir/'UDskA1.exe')
uiB=Module(bdir/'UDskB2.exe')
hashes=json.loads((bdir/'hashes.json').read_text())
assert hashlib.sha256(uiA.raw).hexdigest()==hashes['UDskA1.exe']
assert hashlib.sha256(uiB.raw).hexdigest()==hashes['UDskB2.exe']
# One Qt application and two independent MainUI contexts.
api={
 'RuntimeImports':('__pei386_runtime_relocator','void',''),
 'InitializeGlobals':('___main','void',''),
 'InitLogging':('__Z11UI_Log_InitPKc','int','string name'),
 'NewApplication':('__ZN17SingleApplicationC1ERiPPc','void','IntPtr self,IntPtr argc,IntPtr argv'),
 'Language':('__Z18SetLanguageSettingv','void',''),
 'ConnectEngine':('__ZN4Util10ConnectRPCEv','int',''),
 'Context':('__ZN9UIContext11GetInstanceEv','IntPtr',''),
 'Mode':('__ZN9UIContext14SetRunningModeE22enCURRENT_RUNNING_MODE','void','IntPtr self,int mode'),
 'ClientMode':('__Z15JudgeClientModePPc','int','IntPtr argv'),
 'ClientMutex':('__Z20UI_ClientEnableMutexv','int',''),
 'InitializeContext':('__ZNK9UIContext14Init_UIContextEv','byte','IntPtr self'),
 'SystemType':('__Z13GetSystemTypev','void',''),
 'PluginLanguage':('__Z21SetPluginLanguageTypev','int',''),
 'NewPanel':('__ZN6MainUIC1EP7QWidget','void','IntPtr self,IntPtr parent'),
 'InitPanel':('__ZN10basewidget10FatherInitEv','void','IntPtr self'),
 'NewBrowser':('__ZNK9UIContext12IsNewBrowserEv','byte','IntPtr self'),
 'BrowserMutex':('__Z21UI_BrowserEnableMutexv','int',''),
 'CloseChannel':('__Z19UI_MainSocket_Closev','void',''),
 'LoggedIn':('__ZNK9UIContext10GetLoginedEv','byte','IntPtr self'),
}
refs=json.loads(Path('build/ui-map.json').read_text())
assert len(refs)==35299 and 0xb1283 in refs and all(y>=x+4 for x,y in zip(refs,refs[1:]))
# Group the verified GUI references by PE page.
pages=collections.defaultdict(list)
for x in refs:pages[x&~4095].append(0x3000+(x&4095))
rel=bytearray()
for page,items in sorted(pages.items()):
 if len(items)%2:items.append(0)
 rel.extend(struct.pack('<II'+'H'*len(items),page,len(items)*2+8,*items))
generated=['using System;','using System.Runtime.InteropServices;']
for label,m in [('A',uiA),('B',uiB)]:
 # Initialize widgets without the standalone client's launch-time auto-dial.
 assert m.pe.get_dword_at_rva(m.names['__ZTV6MainUI']+8+0xe4-m.base)==m.names[api['InitPanel'][0]]
 assert m.names['__ZN8VpnTitle16staticMetaObjectE']-m.base==0x1640f0
 name='Panel'+label+'.dll'
 p=m.pe
 # No debug or certificate overlays in the new UI libraries.
 data=bytearray(m.raw[:0x295400])
 def number(o,v):struct.pack_into('<I',data,o,v)
 def edit(field,val):
  number(p.OPTIONAL_HEADER.get_field_absolute_offset(field),val)
 def directory(i,rva,size):struct.pack_into('<II',data,p.OPTIONAL_HEADER.DATA_DIRECTORY[i].get_file_offset(),rva,size)
 sec=p.sections[2]
 extra=sec.Misc_VirtualSize
 suffix=b'UniVPN.exe\0'
 for ref in [0xa5ec3,0xa5f23]:
  assert struct.unpack_from('<I',data,ref)[0]==0x6469a8
  number(ref,0x595000+extra)
 data[sec.PointerToRawData+extra:sec.PointerToRawData+extra+len(suffix)]=suffix
 number(sec.get_file_offset()+8,extra+len(suffix))
 h=p.FILE_HEADER.get_file_offset()
 struct.pack_into('<H',data,h+2,10)
 number(h+8,0);number(h+12,0)
 struct.pack_into('<H',data,h+18,0x2106)
 edit('AddressOfEntryPoint',0)
 edit('SizeOfImage',0x2a1000+((4096+len(rel)+4095)&~4095))
 directory(4,0,0)
 # Original section /4 is the GCC exception frame section.
 data[p.sections[3].get_file_offset():p.sections[3].get_file_offset()+8]=b'.eh_fram'
 base=0x2a1000
 functions=sorted(api)
 count=len(functions)
 table=bytearray(40+10*count)
 dn=base+len(table)
 table.extend(name.encode()+b'\0')
 struct.pack_into('<IIHHIIIIIII',table,0,0,0,0,0,dn,1,count,count,base+40,base+40+count*4,base+40+count*8)
 generated.append('static class Panel'+label+' {')
 for j,f in enumerate(functions):
  symbol,ret,params=api[f]
  rva=m.names[symbol]-0x400000
  assert 0x1000<=rva<0x1543b0
  struct.pack_into('<I',table,40+j*4,rva)
  struct.pack_into('<I',table,40+count*4+j*4,base+len(table))
  struct.pack_into('<H',table,40+count*8+j*2,j)
  table.extend(f.encode()+b'\0')
  cc='ThisCall' if params.startswith('IntPtr self') else 'Cdecl'
  generated.append(' [DllImport("'+name+'", ExactSpelling=true, CallingConvention=CallingConvention.'+cc+')] internal static extern '+ret+' '+f+'('+params+');')
 generated.append('}')
 directory(0,base,len(table));directory(5,base+4096,len(rel))
 block=table.ljust(4096,b'\0')+rel
 n=(len(block)+511)&~511
 sh=p.sections[9].get_file_offset()
 data[sh:0x400]=bytes(0x400-sh)
 struct.pack_into('<8sIIIIIIHHI',data,sh,b'.qtmeta',len(block),base,n,len(data),0,0,0,0,0x40000040)
 data.extend(block.ljust(n,b'\0'))
 number(p.OPTIONAL_HEADER.get_field_absolute_offset('CheckSum'),pefile.PE(data=bytes(data),fast_load=True).generate_checksum())
 check=pefile.PE(data=bytes(data))
 assert len(check.DIRECTORY_ENTRY_EXPORT.symbols)==count and check.verify_checksum()
 assert sum(x.type==3 for block in check.DIRECTORY_ENTRY_BASERELOC for x in block.entries)==len(refs)
 (out/name).write_bytes(data)
 print(name,len(data),len(refs),len(api))
(out/'Panels.cs').write_text('\n'.join(generated))
for file in root.glob('*.dll'):
 if not file.name.endswith('-x64.dll'):shutil.copyfile(file,out/file.name)
for folder in ['platforms','image','imageformats','language','help']:
 shutil.copytree(root/folder,out/folder,dirs_exist_ok=True)
