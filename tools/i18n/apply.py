import re,sys,os,json,collections
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__)))
from lib import *
from scan import FILES,CALLS,ROOT
from fr_templates import FR,EN_FIX
from opts_fr import OPT_FR
DRY='--dry' in sys.argv
SKIP_FILES=set(a for a in sys.argv if a.startswith('--skip=')); SKIP_FILES={a[7:] for a in SKIP_FILES}
STRINGS_DIR=ROOT+'/Terra.Core/'
templ_key={}     # EN template -> key
new_en={}; new_fr={}
per_file_count=collections.Counter()
missing_fr=[]; warnings=[]; opt_names=set()
edits_by_file={}
def key_for(stem,en):
    if en in templ_key: return templ_key[en]
    per_file_count[stem]+=1
    k='cmd.%s.%d'%(stem,per_file_count[stem])
    templ_key[en]=k; new_en[k]=en
    if en not in FR: missing_fr.append(en)
    else: new_fr[k]=FR[en]
    return k
def has_eng_literal(s,a,b):
    for m in re.finditer(r'"([^"\n]*)"',s[a:b]):
        if re.search(r'[A-Za-z]{3}',m.group(1)) and not re.fullmatch(r'[A-Za-z0-9.#,:{}\[\]\- ]*[A-Z0-9][0-9.#,]*',m.group(1)): return True
    return False
LOCCALL='Terra.Core.Localization'

def find_top(s,a,b,pred):
    depth=0;j=a
    while j<b:
        c=s[j]
        if c=='"' or (c in '$@' and string_start(s,j)): j=scan_string(s,j); continue
        if c=="'":
            j+=1
            while j<b and s[j]!="'": j+=2 if s[j]=='\\' else 1
            j+=1; continue
        if c in '([{': depth+=1
        elif c in ')]}': depth-=1
        elif depth==0 and pred(s,j): return j
        j+=1
    return -1
def is_tern_q(s,j): return s[j]=='?' and s[j+1:j+2] not in ('?','.','[') and s[j-1:j] not in ('?',)
def is_coalesce(s,j): return s[j:j+2]=='??'
def conv(s,a,b,stem,kind='msg'):
    """convert expression s[a:b]; return new text (or None if nothing to convert)."""
    seg=s[a:b]
    q=find_top(s,a,b,is_tern_q)
    if q>=0:
        # matching ':' (skipping nested ternaries)
        depth=0;j=q+1;nest=0;colon=-1
        while j<b:
            c=s[j]
            if c=='"' or (c in '$@' and string_start(s,j)): j=scan_string(s,j); continue
            if c in '([{': depth+=1
            elif c in ')]}': depth-=1
            elif depth==0 and is_tern_q(s,j): nest+=1
            elif depth==0 and c==':':
                if nest==0: colon=j; break
                nest-=1
            j+=1
        if colon>0:
            x=conv(s,q+1,colon,stem,kind); y=conv(s,colon+1,b,stem,kind)
            if x is None and y is None: return None
            return s[a:q]+'? '+(x if x is not None else s[q+1:colon].strip())+' : '+(y if y is not None else s[colon+1:b].strip())
    c2=find_top(s,a,b,is_coalesce)
    if c2>=0:
        y=conv(s,c2+2,b,stem,kind)
        if y is None: return None
        return s[a:c2]+'?? '+y
    t=template_of(s,a,b)
    if not t: return None
    en,ex=t; en=EN_FIX.get(en,en)
    k=key_for(stem,en)
    exs=[]
    for e in ex:
        ee=conv_expr_str(e,stem)
        exs.append(ee)
    return '%s.F("%s", %s)'%(LOCCALL,k,', '.join(exs)) if ex else '%s.T("%s")'%(LOCCALL,k)
def conv_expr_str(e,stem):
    n=conv(e,0,len(e),stem)
    return n if n is not None else e

for f in FILES:
    stem=os.path.basename(f)[:-3]
    raw=open(f,encoding='utf-8',newline='').read(); s=strip_comments(raw)
    if os.path.basename(f) in SKIP_FILES: continue
    edits=[]
    for kind,rx in CALLS:
        for m in rx.finditer(s):
            args,end=split_args(s,m.end())
            if not args: continue
            a,b=args[0]
            if kind in ('prompt','write'):
                if len(args)>1:
                    if template_of(s,a,b): warnings.append('%s: %s call with %d args: %s'%(stem,kind,len(args),s[a:b][:80]))
                    continue
                n=conv(s,a,b,stem)
                if n is None: continue
                edits.append((a,b,n))
            else:
                lit=parse_literal(s,a,b)
                if lit is None:
                    seg=s[a:b]
                    if re.search(r'"[A-Za-z][A-Za-z0-9]*"',seg) and not re.search(r'CmdOpt|LocalizeStringPair|\bPair\(|Opt\(',seg):
                        edits.append((a,b,'CmdOpt.Pair('+raw[a:b].strip()+')'))
                        for it in re.findall(r'"([A-Za-z][A-Za-z0-9]*)"',seg): opt_names.add(it)
                        m2=m.group(0)
                        if m2.endswith('.AddOption(') and len(args)==2:
                            a2,b2=args[1]; edits.append((a2,b2,'CmdOpt.Value('+raw[a2:b2].strip()+')'))
                    continue
                name=''.join(p[1] for p in lit if p[0]=='t')
                if not re.fullmatch(r'[A-Za-z][A-Za-z0-9]*',name): warnings.append('%s: option name not letters+digits: %r'%(stem,name))
                opt_names.add(name)
                edits.append((a,b,'CmdOpt.Pair("%s")'%name))
                meth=m.group(0)
                if meth.endswith('.AddOption(') and len(args)>=2:
                    a2,b2=args[1]
                    if len(args)==2: edits.append((a2,b2,'CmdOpt.Value('+raw[a2:b2].strip()+')'))
                    else: warnings.append('%s: AddOption with %d args'%(stem,len(args)))
                elif 'AddOptionList' in meth and len(args)>=2:
                    a2,b2=args[1]
                    edits.append((a2,b2,'CmdOpt.List('+raw[a2:b2].strip()+')'))
                    for it in re.findall(r'"([A-Za-z][A-Za-z0-9]*)"',raw[a2:b2]): opt_names.add(it)
    if edits:
        edits_by_file[f]=(raw,edits)
# write
unknown=[n for n in sorted(opt_names) if n not in OPT_FR]
print('templates',len(new_en),'missing FR',len(missing_fr),'option names',len(opt_names),'unknown option names',unknown)
for w in warnings: print('WARN',w)
for en in missing_fr: print('MISSING FR:',en[:100])
if DRY: sys.exit(0)
for f,(raw,edits) in edits_by_file.items():
    edits.sort(key=lambda e:-e[0])
    for a,b,new in edits:
        raw=raw[:a]+new+raw[b:]
    open(f,'w',encoding='utf-8',newline='').write(raw)
# string tables
def add_strings(path,d):
    t=open(path,encoding='utf-8',newline='').read()
    data=json.loads(t)
    d={k:v for k,v in d.items() if k not in data}
    if not d: return
    body=t.rstrip(); assert body.endswith('}'); body=body[:-1].rstrip()
    t=body+',\n'+',\n'.join(' %s: %s'%(json.dumps(k),json.dumps(v,ensure_ascii=False)) for k,v in d.items())+'\n}\n'
    json.loads(t); open(path,'w',encoding='utf-8',newline='').write(t)
en=dict(new_en); fr=dict(new_fr)
for n in opt_names:
    en['cmd.opt.'+n]=n; fr['cmd.opt.'+n]=OPT_FR.get(n,n)
for n in ('Yes','No','none','auto'): pass
vals={'cmd.yes':('Yes','Oui'),'cmd.no':('No','Non'),'cmd.none':('none','aucun'),'cmd.auto':('auto','auto')}
for k,(e,fv) in vals.items(): en[k]=e; fr[k]=fv
add_strings(STRINGS_DIR+'Terra.Strings.Strings.en.json',en); add_strings(STRINGS_DIR+'Terra.Strings.Strings.fr.json',fr)
print('applied to',len(edits_by_file),'files')
