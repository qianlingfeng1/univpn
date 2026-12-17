from pathlib import Path
import sys,os,struct,re,bisect
sys.path.insert(0,os.path.join(os.environ['LOCALAPPDATA'],'Programs','REA','pytools'))
import pefile,capstone as cs
root=Path(r'C:\Program Files (x86)\UniVPN')
paths={'ui':root/'UniVPN.exe','cs':root/'serviceclient/UniVPNCS.exe','svc':root/'promote/UniVPNPromoteService.exe'}
class Module:
 def __init__(self,path):
  self.raw=raw=path.read_bytes()
  self.pe=p=pefile.PE(data=raw,fast_load=True)
  self.base=b=p.OPTIONAL_HEADER.ImageBase
  h=p.FILE_HEADER
  pos=h.PointerToSymbolTable
  end=pos+h.NumberOfSymbols*18
  self.names={}
  self.func={}
  while pos<end:
   n,off,idx,t,cl,naux=struct.unpack_from('<8sIhHBB',raw,pos)
   pos+=18*(naux+1)
   if idx<=0:continue
   if n[:4]==bytes(4):
    sp=end+struct.unpack('<II',n)[1];n=raw[sp:raw.index(b'\x00',sp)]
   name=n.strip(b'\x00').decode(errors='replace')
   addr=b+p.sections[idx-1].VirtualAddress+off
   self.names[name]=addr
   if t==32 or (idx==1 and not name.startswith('.')):self.func[addr]=name
  self.pc=sorted(self.func)
  self.md=cs.Cs(cs.CS_ARCH_X86,cs.CS_MODE_32 if h.Machine==332 else cs.CS_MODE_64)
 def location(self,va):
  i=bisect.bisect_right(self.pc,va)-1
  return self.func[self.pc[i]]+'+'+hex(va-self.pc[i]) if i>=0 else '?'
 def instructions(self,name):
  a=self.names[name]
  i=bisect.bisect_right(self.pc,a)
  size=self.pc[i]-a if i<len(self.pc) else 1024
  return self.md.disasm(self.pe.get_data(a-self.base,size),a)
 def show(self,pattern):
  for name,a in self.names.items():
   if re.search(pattern,name,re.I) and not name.startswith('.'):print(hex(a),name)
 def dump(self,pattern):
  for a,name in sorted(self.func.items()):
   if not re.search(pattern,name,re.I): continue
   print(hex(a),name)
   for ins in self.instructions(name):
    v=ins.op_str
    if ins.mnemonic in ('call','jmp') and v.startswith('0x'):v=self.func.get(int(v,16),v)
    print(hex(ins.address),ins.mnemonic,v)
if __name__=='__main__':
 for k in sys.argv[1].split(','):
  m=Module(paths[k])
  getattr(m,sys.argv[2])(sys.argv[3])
