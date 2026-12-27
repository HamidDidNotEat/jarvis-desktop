# vt.py header Interface [method ...]  -> place in the function table, from the Windows SDK header
import re,sys
root=r'C:\Program Files (x86)\Windows Kits\10\Include\10.0.26100.0'
def cpp(text):
    out={}
    for m in re.finditer(r'(?:interface|MIDL_INTERFACE\([^)]*\)|struct)\s*(?:DX_DECLARE_INTERFACE|DWRITE_DECLARE_INTERFACE|DECLSPEC_UUID)?\(?"?([0-9a-fA-F-]{36})?"?\)?\s*(?:DECLSPEC_NOVTABLE\s*)?(\w+)\s*:\s*public\s+(\w+)\s*\{(.*?)\n\};?',text,re.S):
        body=re.sub(r'//[^\n]*','',m.group(4)); body=re.sub(r'/\*.*?\*/','',body,flags=re.S); ms=[]
        for k in re.finditer(r'STDMETHOD(?:_\(\s*([\w\s\*]+?)\s*,\s*(\w+)\s*\)|\(\s*(\w+)\s*\))\s*\((.*?)\)\s*(?:CONST|const)?\s*PURE',body,re.S): ms.append((k.group(2) or k.group(3),k.group(1) or 'HRESULT',re.sub(r'\s+',' ',k.group(4)).strip()))
        out[m.group(2)]=(m.group(1),m.group(3),ms)
    return out
def c(text):
    out={}
    for m in re.finditer(r'typedef struct (\w+)Vtbl\s*\{(.*?)END_INTERFACE',text,re.S):
        ms=[(k.group(2),k.group(1).strip(),re.sub(r'\s+',' ',k.group(3)).strip()) for k in re.finditer(r'([\w\s\*]+?)\(\s*STDMETHODCALLTYPE\s*\*\s*(\w+)\s*\)\s*\((.*?)\);',m.group(2),re.S)]
        out[m.group(1)]=ms
    return out
f=sys.argv[1]; name=sys.argv[2]; want=sys.argv[3:]
t=open(root+'\\'+f,encoding='utf-8',errors='replace').read()
v=c(t); names=[n for n in v if n==name or n.endswith('_C'+name) or n.endswith(name)]
if names:
    n=names[0]; g=re.search(r'IID_'+re.escape(n)+r'\s*[;,]|MIDL_INTERFACE\("([0-9a-fA-F-]{36})"\)\s*'+re.escape(name),t); print(n, (g.group(1) if g and g.group(1) else ''))
    for i,(m,r,a) in enumerate(v[n]):
        if not want or m in want: print(f'{i:4} {r.split()[-1]:8} {m}({a[:330]})')
else:
    x=cpp(t); chain=[]; n=name
    while n in x: chain.insert(0,n); n=x[n][1]
    i=3; print(name, x[name][0], 'from', ' > '.join(['IUnknown']+chain))
    for n in chain:
        for (m,r,a) in x[n][2]:
            if not want or m in want: print(f'{i:4} {r:8} {m}({a[:330]})')
            i+=1
