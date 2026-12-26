"""Remove file-browser defaults, stale bytes after packed paths, and PNG text metadata."""
from pathlib import Path
import re, struct
root=Path(__file__).resolve().parents[1]
def scrub():
 source=root/'blender/SprigBun.blend'
 raw=source.read_bytes()
 assert raw.startswith(b'BLENDER')
 raw=re.sub(rb'(?i)[a-z]:\\users\\[^\x00]{1,300}(?=\x00)',lambda m:b'//'.ljust(len(m[0]),b'\x00'),raw)
 pattern=rb'((?://\.\.[/\\]assets[/\\])?(?:Aurora|Blossom)\.png\x00)([^\x00]{1,400}(?:Aurora|Blossom)\.png)(?=\x00)'
 raw=re.sub(pattern,lambda m:m[1]+b'\x00'*len(m[2]),raw)
 source.write_bytes(raw)
 for name in ['Front','Side','Back','Portrait']:
  path=root/'docs'/(name+'.png')
  if not path.exists():continue
  png=path.read_bytes();out=bytearray(png[:8]);i=8
  while i<len(png):
   total=struct.unpack_from('>I',png,i)[0]+12
   if png[i+4:i+8] not in [b'tEXt',b'iTXt',b'zTXt',b'eXIf']:out+=png[i:i+total]
   i+=total
  path.write_bytes(out)
if __name__=='__main__':scrub()
