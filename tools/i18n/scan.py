import re,glob,sys,json,os
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
ROOT=os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','src'))
FILES=[f for d in ('Terra.Plugin','Terra.Rhino','Terra.UI','Terra.Gh') for f in sorted(glob.glob(ROOT+'/'+d+'/**/*.cs',recursive=True)) if '/obj/' not in f and '/bin/' not in f]
CALLS=[('prompt',re.compile(r'\.SetCommandPrompt\(')),('write',re.compile(r'RhinoApp\.WriteLine\(')),('option',re.compile(r'\.AddOption(?:Toggle|List|Integer|Double|Color)?\('))]
def sites():
    out=[]
    for f in FILES:
        raw=open(f,encoding='utf-8',newline='').read()
        s=strip_comments(raw)
        for kind,rx in CALLS:
            for m in rx.finditer(s):
                args,end=split_args(s,m.end())
                out.append(dict(file=f,kind=kind,start=m.start(),call_end=end,args=args,method=m.group(0)))
    return raw,out
if __name__=='__main__':
    cnt={}
    for f in FILES:
        raw=open(f,encoding='utf-8',newline='').read(); s=strip_comments(raw)
        for kind,rx in CALLS:
            for m in rx.finditer(s):
                args,end=split_args(s,m.end())
                if not args: continue
                a,b=args[0]
                if kind=='option':
                    lit=parse_literal(s,a,b)
                    if lit is None: continue
                    name=''.join(p[1] for p in lit if p[0]=='t')
                    cnt.setdefault(('option',name),0); cnt[('option',name)]+=1
                else:
                    t=template_of(s,a,b)
                    if t: cnt.setdefault((kind,t[0]),[]).append((os.path.basename(f),t[1]))
    for k,v in cnt.items():
        if k[0]=='option': print('OPT',k[1],v)
    n=sum(1 for k in cnt if k[0]!='option'); print('templates',n,'sites',sum(len(v) for k,v in cnt.items() if k[0]!='option'))
