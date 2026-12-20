import re

def strip_comments(s):
    out=[];i=0;n=len(s)
    while i<n:
        c=s[i]
        if s.startswith('//',i):
            j=s.find('\n',i); j=n if j<0 else j; out.append(' '*(j-i)); i=j
        elif s.startswith('/*',i):
            j=s.find('*/',i+2); j=n if j<0 else j+2; out.append(re.sub(r'[^\n]',' ',s[i:j])); i=j
        elif c in '"$@' and string_start(s,i):
            j=scan_string(s,i); out.append(s[i:j]); i=j
        elif c=="'":
            j=i+1
            while j<n and s[j]!="'":
                j+=2 if s[j]=='\\' else 1
            out.append(s[i:j+1]); i=j+1
        else: out.append(c); i+=1
    return ''.join(out)

def string_start(s,i):
    # returns True if a string literal starts at i ($"  @"  $@"  @$"  ")
    if s[i]=='"': return True
    if s[i]=='$' and i+1<len(s) and (s[i+1]=='"' or (s[i+1]=='@' and i+2<len(s) and s[i+2]=='"')): return True
    if s[i]=='@' and i+1<len(s) and (s[i+1]=='"' or (s[i+1]=='$' and i+2<len(s) and s[i+2]=='"')): return True
    return False

def scan_string(s,i):
    """s[i] starts a string literal; return end index (exclusive)."""
    n=len(s); interp=False; verb=False
    j=i
    while s[j]!='"':
        if s[j]=='$': interp=True
        if s[j]=='@': verb=True
        j+=1
    j+=1
    while j<n:
        c=s[j]
        if interp and c=='{':
            if j+1<n and s[j+1]=='{': j+=2; continue
            j=scan_hole(s,j+1); continue
        if interp and c=='}' and j+1<n and s[j+1]=='}': j+=2; continue
        if not verb and c=='\\': j+=2; continue
        if c=='"':
            if verb and j+1<n and s[j+1]=='"': j+=2; continue
            return j+1
        j+=1
    return n

def scan_hole(s,j):
    """j is just after '{' of an interpolation hole; return index just after the closing '}'."""
    n=len(s); depth=0
    while j<n:
        c=s[j]
        if c in '"' or (c in '$@' and string_start(s,j)):
            j=scan_string(s,j); continue
        if c=="'":
            j+=1
            while j<n and s[j]!="'": j+=2 if s[j]=='\\' else 1
            j+=1; continue
        if c in '([': depth+=1
        elif c in ')]': depth-=1
        elif c=='{': depth+=1
        elif c=='}':
            if depth==0: return j+1
            depth-=1
        j+=1
    return n

def split_args(s,start):
    """start = index just after '('. returns (list of (a,b) arg spans, end index after ')')."""
    n=len(s); depth=0; j=start; a=start; args=[]
    while j<n:
        c=s[j]
        if c=='"' or (c in '$@' and string_start(s,j)):
            j=scan_string(s,j); continue
        if c=="'":
            j+=1
            while j<n and s[j]!="'": j+=2 if s[j]=='\\' else 1
            j+=1; continue
        if c in '([{': depth+=1
        elif c in ')]}':
            if depth==0:
                args.append((a,j)); return args,j+1
            depth-=1
        elif c==',' and depth==0:
            args.append((a,j)); a=j+1
        j+=1
    return args,n

def split_top(s,a,b,ch):
    """split s[a:b] on top-level char ch; return list of (a,b)."""
    parts=[]; depth=0; j=a; p=a
    while j<b:
        c=s[j]
        if c=='"' or (c in '$@' and string_start(s,j)):
            j=scan_string(s,j); continue
        if c=="'":
            j+=1
            while j<b and s[j]!="'": j+=2 if s[j]=='\\' else 1
            j+=1; continue
        if c in '([{': depth+=1
        elif c in ')]}': depth-=1
        elif c==ch and depth==0:
            # avoid '++' and '+=' 
            if ch=='+' and ((j+1<b and s[j+1] in '+=') or (j>a and s[j-1]=='+')): j+=1; continue
            parts.append((p,j)); p=j+1
        j+=1
    parts.append((p,b)); return parts

def parse_literal(s,a,b):
    """s[a:b] stripped is a single string literal? return list of pieces [('t',text)|('h',expr,fmt)] or None."""
    t=s[a:b].strip()
    if not t: return None
    k=a+s[a:b].index(t[0])
    if not string_start(s,k): return None
    e=scan_string(s,k)
    if s[e:b].strip(): return None
    head=s[k:s.index('"',k)]
    interp='$' in head; verb='@' in head
    body=s[s.index('"',k)+1:e-1]
    pieces=[]
    i=0; buf=[]
    def flush():
        if buf: pieces.append(('t',''.join(buf))); buf.clear()
    while i<len(body):
        c=body[i]
        if interp and c=='{':
            if body[i+1:i+2]=='{': buf.append('{'); i+=2; continue
            end=scan_hole(body,i+1)
            hole=body[i+1:end-1]
            # split format specifier at top-level ':' (after last depth-0 colon)
            expr,fmt=hole,''
            depth=0; jj=0; colon=-1
            while jj<len(hole):
                ch=hole[jj]
                if ch=='"' or (ch in '$@' and string_start(hole,jj)): jj=scan_string(hole,jj); continue
                if ch in '([{': depth+=1
                elif ch in ')]}': depth-=1
                elif ch==':' and depth==0: colon=jj; break
                elif ch==',' and depth==0 and colon<0:
                    pass
                jj+=1
            if colon>=0: expr,fmt=hole[:colon],hole[colon+1:]
            flush(); pieces.append(('h',expr.strip(),fmt)); i=end; continue
        if interp and c=='}' and body[i+1:i+2]=='}': buf.append('}'); i+=2; continue
        if verb:
            if c=='"' and body[i+1:i+2]=='"': buf.append('"'); i+=2; continue
            buf.append(c); i+=1; continue
        if c=='\\':
            nx=body[i+1:i+2]
            m={'n':'\n','t':'\t','"':'"','\\':'\\',"'":"'",'r':'\r','0':'\0'}
            if nx=='u':
                buf.append(chr(int(body[i+2:i+6],16))); i+=6; continue
            buf.append(m.get(nx,nx)); i+=2; continue
        buf.append(c); i+=1
    flush()
    return pieces

def template_of(s,a,b):
    """Turn the expression s[a:b] (a string literal, interpolation or + chain) into (template, [arg exprs]) or None if it has no literal text."""
    ops=split_top(s,a,b,'+')
    tpl=[]; args=[]; has_text=False
    for (x,y) in ops:
        pieces=parse_literal(s,x,y)
        if pieces is None:
            expr=s[x:y].strip()
            if not expr: return None
            tpl.append('{%d}'%len(args)); args.append(expr); continue
        for p in pieces:
            if p[0]=='t':
                if re.search(r'[A-Za-z]',p[1]): has_text=True
                tpl.append(p[1].replace('{','{{').replace('}','}}'))
            else:
                idx=len(args); args.append(p[1])
                tpl.append('{%d%s}'%(idx,(':'+p[2]) if p[2] else ''))
    if not has_text: return None
    return ''.join(tpl),args
