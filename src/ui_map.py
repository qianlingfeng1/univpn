"""Build map for local 10781.3.564.0729 UI COFF symbols. Addresses below are specific to this release."""
from native import *
import hashlib,json
ui=Module(paths['ui'])
assert hashlib.sha256(ui.raw).hexdigest()=='1519646b66a037d49f69fc00abf8010144a600dae915e1fa2a6f4f09f4b5e2d1'
section=ui.pe.sections[0]
addr=0x401000
raw=section.get_data()
refs=set()
def val(x):return struct.unpack_from('<I',raw,x-addr)[0]
def inside(x):return 0x400000<=x<=0x68f008
ui.md.skipdata=True
detail=cs.Cs(cs.CS_ARCH_X86,cs.CS_MODE_32)
detail.detail=True
odd=[]
for pc,n,op,args in ui.md.disasm_lite(raw[:0x1533b0],addr):
 if n<5 or '0x' not in args or (op.startswith('j') and '[' not in args):continue
 if op=='call' and args.startswith('0x'):continue
 if not re.search(r'0x[456][0-9a-f]{5}(?![0-9a-f])',args):continue
 inst=next(detail.disasm(raw[pc-addr:pc-addr+n],pc))
 for offset,size in [(inst.disp_offset,inst.disp_size),(inst.imm_offset,inst.imm_size)]:
  if size!=4 or not inside(val(pc+offset)):continue
  x=val(pc+offset)
  if x==0x400000 and not (0x4b9000<=pc<0x4c1000):continue
  if x<0x401000 and not 0x4b9000<=pc<0x4c1000:continue
  if x in (0x510000,0x550000,0x4d4c44):continue
  if x<0x564000 and x not in ui.func and x!=0x400000:odd.append((hex(pc),hex(x),op,ui.location(pc)))
  refs.add(pc+offset)
for loc in range(0x5543b4,0x5544e8,4):
 if 0x401000<=val(loc)<0x5543b0:refs.add(loc)
print('code',len(refs),'odd',len(odd),odd[:3])
# Ranges taken from the UI's jump tables, Qt metaobjects and its MinGW CRT.
spans=[(0x164000,0x194590),(0x19465c,0x19466c),(0x2555cc,0x2555e8),(0x25601c,0x256200),(0x256494,0x25816c),(0x28e000,0x28e034)]
for first,n in [(0x199ec0,68),(0x19a388,4),(0x19d194,11),(0x19e034,10),(0x1a1bcc,11),(0x1a3f1c,8),(0x1a4bf8,16),(0x1acc68,10),(0x1b0458,4),(0x1b09c0,5),(0x1b0d8c,4),(0x1b13f8,4),(0x1b1560,10),(0x1b1940,4),(0x1b2058,4),(0x1b2680,17),(0x1b2a7c,4),(0x1b3060,37),(0x1b34ac,4),(0x1b45c0,7),(0x1b4994,4),(0x1b4c20,8),(0x1b5280,56),(0x1b5718,4),(0x1b68e0,6),(0x1b6cb0,4),(0x1b6f40,6),(0x1b7740,7),(0x1b7980,6),(0x1bab00,9),(0x1baedc,4),(0x1bb578,4),(0x1bb9d8,4),(0x1bbbc0,6),(0x1bbf90,4),(0x1bc578,4),(0x2432ac,48),(0x24b074,10),(0x25443c,37),(0x249eb8,5),(0x24af5c,5),(0x24d608,20),(0x24da5c,40),(0x24dbb8,40),(0x24de10,20),(0x24dec4,40),(0x24e5cc,9),(0x24e7ec,13),(0x2550a8,106),(0x2553c8,136),(0x25570c,6),(0x25581c,7),(0x255aac,46),(0x255c34,91),(0x255db0,5)]:
 spans.append((first,first+4*n))
for first,last in spans:
 data=ui.pe.get_data(first,last-first)
 for i,(v,) in enumerate(struct.iter_unpack('<I',data)):
  if 0x401000<=v<=0x68f008:refs.add(0x400000+first+4*i)
for i in range(0x25bcd4,0x25c22c,12):
 imp,offset,bits=struct.unpack('<III',ui.pe.get_data(i,12))
 assert bits==32
 if offset+0x400000 not in refs:print('missing import',hex(offset),hex(imp))
 refs.add(0x400000+offset)
print('total',len(refs))
miss=[]
for i in range(len(raw)-3):
 if not (raw[i+3]==0 and 0x40<=raw[i+2]<=0x68) or i+addr in refs:continue
 v=val(i+addr)
 if 0x684000<v<0x685000 or v in ui.func or (0x67d000<v<0x682840 and v%4==0):
  miss.append((hex(i+addr),hex(v),raw[max(i-3,0):i+5].hex(),ui.location(i+addr)))
print('check',len(miss),miss[:7])
Path('build/ui-map.json').write_text(json.dumps(sorted(x-0x400000 for x in refs)))
