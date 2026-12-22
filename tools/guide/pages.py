import json,subprocess,re
toc=json.load(open('toc.json'))
n=int(re.search(r'Pages:\s+(\d+)',subprocess.run(['pdfinfo','pass1.pdf'],capture_output=True,text=True).stdout).group(1))
txt=[]
for p in range(1,n+1):
    t=subprocess.run(['pdftotext','-f',str(p),'-l',str(p),'-layout','pass1.pdf','-'],capture_output=True,text=True).stdout
    txt.append(re.sub(r'\s+',' ',t))
norm=lambda s:re.sub(r'\s+',' ',s).strip()
# TOC pages: those containing 'Table of contents' or many dotted entries; find first page of Part A heading as 'Part A. The easy guide' after TOC
start=0
for i,t in enumerate(txt):
    if 'Table of contents' in t: start=i
# the TOC may span several pages: skip pages until the page whose text starts with 'Part A. The easy guide' heading alone
first_body=None
for i in range(start+1,n):
    if re.search(r'Part A\. The easy guide(?! :)',txt[i][:200]) and 'Terrain Builder: tutorial' in txt[i] and 'Part A. The easy guide: install' not in txt[i][:400]:
        first_body=i;break
print('toc start',start+1,'body starts',first_body+1 if first_body is not None else None)
pages={};cur=first_body
for l,i,t in toc:
    key=norm(t)[:45]
    if i=='partA': pages[i]=str(first_body+1); continue
    found=None
    for j in range(cur,n):
        if key in txt[j]: found=j;break
    if found is None:
        key2=norm(t)[:25]
        for j in range(cur,n):
            if key2 in txt[j]: found=j;break
    if found is None:
        key3=norm(t)[:11]
        for j in range(cur,n):
            if key3 in txt[j]: found=j;break
    if found is None: print('NOT FOUND',t); continue
    cur=found; pages[i]=str(found+1)
json.dump(pages,open('pages.json','w'))
print(len(pages),'of',len(toc))
