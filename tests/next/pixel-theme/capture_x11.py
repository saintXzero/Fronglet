"""One private X11 display, one player, five uncropped client-drawable captures.
Start before the GDScript engine command, with the same DISPLAY, XAUTHORITY and an empty dir.
No whole-desktop capture and no portable app dependency.
"""
import json, pathlib, struct, subprocess, sys, time
directory=pathlib.Path(sys.argv[1])
directory.mkdir(parents=True,exist_ok=True)
if list(directory.glob('*.request')):sys.exit('Use a new empty directory for each run.')
done=set(); end=time.monotonic()+80
while len(done)<5 and time.monotonic()<end:
    for marker in directory.glob('*.request'):
        if marker in done: continue
        try: task=json.loads(marker.read_text())
        except (json.JSONDecodeError, FileNotFoundError):continue
        path=marker.with_suffix('')
        # Match only the numeric native_window_handle supplied by this disposable player.
        xid=int(task['window']); assert xid>0
        subprocess.run(['import','-silent','-window',hex(xid),'PNG24:'+str(path)],check=True,timeout=6)
        with path.open('rb') as f:header=f.read(24)
        assert header[:8]==b'\x89PNG\r\n\x1a\n' and struct.unpack('>II',header[16:24])==(task['width'],task['height'])
        pathlib.Path(str(path)+'.done').touch();done.add(marker)
    time.sleep(.025)
if len(done)!=5:sys.exit('Not all five native window captures arrived.')
