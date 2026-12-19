"""Regenerate the C# slices from the pinned recovered source, preserving method bodies."""
from pathlib import Path
from textwrap import dedent,indent
root=Path(__file__).resolve().parents[3]/'Source'
def lines(path,a,b):
    code=(root/(path+'.cs')).read_text().splitlines()[a-1:b]
    return indent(dedent('\n'.join(code)).expandtabs(4),'    ')
template=Path(__file__).with_name('Adapters.template').read_text()
import re
def insert(m):
    path,a,b=m.groups()
    return lines(path,int(a),int(b))
result=re.sub(r'@([\w/]+):(\d+)-(\d+)',insert,template)
Path(__file__).with_name('Slices.cs').write_text(result)
