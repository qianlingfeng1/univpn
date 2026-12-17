"""Build both project-only panels from the pinned installed version. No writes to the installed originals."""
import hashlib,json,uuid
from native import *
here=Path(__file__).resolve().parent
layout={}
out=here/'build'/'project'
out.mkdir(exist_ok=True,parents=True)
pins={'ui':'1519646b66a037d49f69fc00abf8010144a600dae915e1fa2a6f4f09f4b5e2d1','cs':'e914a2234b94ac995364fd8a47c999a7e80e6c6a992cda6ad8bff0f9a601cca1','svc':'4e1511ba06d870e9b14b58eee21afc70f39766d645e42790c9282fe65bcb3579'}
manifest={}
for label,tag,idkey,service,engine in [('A','UDskA1','Original',29291,19261),('B','UDskB2','Guid',29292,19262)]:
   guid=b'{00000000-0000-0000-0000-000000000000}'
   cfg=b'@PROFILE@'
   layout[label]=L={}
   for k,path in paths.items():
    m=Module(path)
    assert hashlib.sha256(m.raw).hexdigest()==pins[k]
    data=bytearray(m.raw)
    p=m.pe
    def put(off,orig,new):
        assert len(orig)==len(new) and data[off:off+len(orig)]==orig,(k,hex(off))
        data[off:off+len(new)]=new
    def number(off,old,new):
        put(off,struct.pack('<I',old),struct.pack('<I',new))
    def rdata(blob,section=b'.rdata'):
        sec=next(s for s in p.sections if s.Name.rstrip(b'\0')==section)
        sz=struct.unpack_from('<I',data,sec.get_file_offset()+8)[0]
        assert sz+len(blob)<=sec.SizeOfRawData
        put(sec.PointerToRawData+sz,bytes(len(blob)),blob)
        number(sec.get_file_offset()+8,sz,sz+len(blob))
        return m.base+sec.VirtualAddress+sz
    for sec in p.sections:
        if sec.Name.rstrip(b'\0') not in (b'.rdata',b'.data'):continue
        for match in re.finditer(b'(?i)univpn',sec.get_data()):
            off=sec.PointerToRawData+match.start()
            # Keep translated messages, logs and source filenames intact.
            if data[off-1] in b'\0\\/. "' and data[off+6] in b'\0\\.UPCS':
                put(off,match.group(),tag.encode())
    if k=='ui':
        for mutex in [b'SVN_FB_AgentControl',b'SVNIEAgentControl',b'SVNClientMgrControl',b'SVNCMgrControl']:
            off=data.index(b'Global\\'+mutex)+7
            put(off,b'SVN',b'UA1' if label=='A' else b'UB2')
        number(0xb094c,29190,service)
        # New/edit connection duplicate-name lookup uses the same project directory as the engine.
        addr=rdata(cfg.ljust(120,b'\0'))
        L['UiFolder']=p.get_offset_from_rva(addr-m.base)
        number(p.get_offset_from_rva(0xb1283),0x64ac23,addr)
        # x86 IP_ADAPTER_INFO.AdapterName (8) instead of Description (268).
        number(0x8796,268,8)
        addr=rdata(guid+b'\0')
        L['UiGuid']=p.get_offset_from_rva(addr-m.base)
        number(0x879e,0x5969b6,addr)
    elif k=='cs':
        number(0x447b6,19060,engine)
        lower=rdata(guid.lower()+b'\0'+guid+b'\0')
        L['EngineGuid']=p.get_offset_from_rva(lower-m.base)
        # Match the new device alone in VNIC_Get_Regguid and both MTU routines.
        # Only Get_Regguid lowercases its input before the comparison.
        def point(va,old,target):
            pos=p.get_offset_from_rva(va-m.base)
            assert data[pos:pos+3]==bytes.fromhex('48 8d 15')
            prev=struct.unpack_from('<i',data,pos+3)[0]
            assert p.get_string_at_rva(va+7+prev-m.base)==old
            number(pos+3,prev,target-va-7)
        for query,match in [(0x4aa7ea,0x4aa873),(0x4a9f25,0x4a9f62),(0x4ade3c,0x4ade79)]:
            point(query,b'ComponentId',m.base+p.get_rva_from_offset(0x1d2b7f))
            point(match,b'tap0901',lower if query==0x4aa7ea else lower+39)
        # The engine has a per-user folder plus a separately verified, empty
        # default file. Keep both within the slot, including first-run creation.
        def fmt(va,expected,target):
            pos=p.get_offset_from_rva(va-m.base)
            assert data[pos:pos+3]==bytes.fromhex('4c 8d 05')
            prev=struct.unpack_from('<i',data,pos+3)[0]
            assert p.get_string_at_rva(va+7+prev-m.base)==expected
            number(pos+3,prev,target-va-7)
        user=rdata(cfg.ljust(120,b'\0'))
        template=rdata(cfg.ljust(128,b'\0'),b'.data')
        integrity=rdata(cfg.ljust(128,b'\0'),b'.data')
        L['EngineFolder']=p.get_offset_from_rva(user-m.base)
        L['Template']=p.get_offset_from_rva(template-m.base)
        L['Integrity']=p.get_offset_from_rva(integrity-m.base)
        # Include the real template length when sizing the first-run copy buffer.
        pos=p.get_offset_from_rva(0x4285a6-m.base)
        assert data[pos:pos+3]==bytes.fromhex('48 8d 0d')
        prev=struct.unpack_from('<i',data,pos+3)[0]
        assert p.get_string_at_rva(0x4285ad+prev-m.base)==b'\\'
        number(pos+3,prev,template-0x4285ad)
        fmt(0x446e2d,b'%s\\%s',user)
        fmt(0x426f0a,b'%s/%s',template)
        fmt(0x4274c5,b'%s/config/%s',integrity)
        fmt(0x42865b,b'%s\\%s',template)
        # Reject missing device instead of invoking the driver installation fallback.
        put(0xadd68,bytes.fromhex('e8 a3 cf ff ff'),bytes.fromhex('b8 01 00 00 00'))
    else:
        number(0x1317f,29190,service)
        for name in (b'UDskB2Service',b'taskkill /IM UDskB2CS.exe /F',b'taskkill /IM UDskB2.exe /F',b'serviceclient\\UDskB2CS.exe'):
            assert name.replace(b'UDskB2',tag.encode()) in data,name
    for stale in [b'UniVPN.exe',b'UniVPNCS.exe',b'UniVPNService\0',b'UniVPNPromoteService\0']:
        assert stale not in data,(k,stale)
    # The modified image is unsigned. Do not retain the vendor signature.
    d=p.OPTIONAL_HEADER.DATA_DIRECTORY[4]
    assert d.VirtualAddress+d.Size==len(data)
    del data[d.VirtualAddress:]
    put(d.get_file_offset(),struct.pack('<II',d.VirtualAddress,d.Size),bytes(8))
    pe=pefile.PE(data=bytes(data),fast_load=True)
    number(pe.OPTIONAL_HEADER.get_field_absolute_offset('CheckSum'),pe.OPTIONAL_HEADER.CheckSum,pe.generate_checksum())
    dest=out/path.name.replace('UniVPN',tag)
    dest.write_bytes(data)
    m2=Module(dest)
    assert m2.pe.verify_checksum() and not m2.pe.OPTIONAL_HEADER.DATA_DIRECTORY[4].Size
    manifest[dest.name]=hashlib.sha256(data).hexdigest()
    print(dest.name,manifest[dest.name])
(out/'hashes.json').write_text(json.dumps(manifest,indent=2))
(out/'layout.json').write_text(json.dumps(layout,indent=2))
