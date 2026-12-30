#!/usr/bin/env python3
"""3-way merge helpers for shared files. Run during a conflicted `git merge` in the repo root."""
import json,re,subprocess,sys
def sh(r,p): return json.loads(subprocess.check_output(['git','show',r+':'+p]))
def base(): return subprocess.check_output(['git','merge-base','HEAD','MERGE_HEAD']).decode().strip()
def dump(o,p): json.dump(o,open(p,'w',encoding='utf-8'),indent=1,ensure_ascii=False)
def flatmerge(p):
    b,o,t=sh(base(),p),sh('HEAD',p),sh('MERGE_HEAD',p)
    for k,v in t.items():
        if k not in o: o[k]=v
        elif o[k]!=v and b.get(k)==o[k]: o[k]=v
        elif o[k]!=v and b.get(k)!=v: print('CONFLICT key',p,k)
    dump(o,p)
def listmerge(p,key,lst=None):
    b,o,t=sh(base(),p),sh('HEAD',p),sh('MERGE_HEAD',p)
    get=(lambda d:d[lst]) if lst else (lambda d:d)
    bi={key(e):e for e in get(b)}; oi={key(e):i for i,e in enumerate(get(o))}
    for e in get(t):
        k=key(e)
        if k not in oi and k not in bi: get(o).append(e)
        elif k in oi and get(o)[oi[k]]!=e:
            if bi.get(k)==get(o)[oi[k]]: get(o)[oi[k]]=e
            elif bi.get(k)!=e: print('CONFLICT item',p,k)
    dump(o,p)
def union(p,sln=False):
    s=open(p,encoding='utf-8').read()
    def rep(m):
        a,b=m.group(1),m.group(2)
        if sln and a.lstrip().startswith('Project('): a+='EndProject\n'
        return a+b
    open(p,'w',encoding='utf-8').write(re.sub(r'<<<<<<< [^\n]*\n(.*?)=======\n(.*?)>>>>>>> [^\n]*\n',rep,s,flags=re.S))
if __name__=='__main__':
    for f in subprocess.check_output(['git','diff','--name-only','--diff-filter=U']).decode().split():
        if f.endswith('SettingsCatalog.json'): listmerge(f,lambda e:e['path'],'settings')
        elif f.endswith('traceability_expansion.json'): listmerge(f,lambda e:e['id'],'rows')
        elif re.search(r'Strings\.(en|fr)\.json$',f): flatmerge(f)
        elif f.endswith('.sln'): union(f,True)
        elif f.endswith(('.md','.csproj')): union(f)
        else: print('MANUAL',f)
