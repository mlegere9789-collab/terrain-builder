import re, subprocess, html, sys, json
import os
D=os.path.join(os.path.dirname(os.path.abspath(__file__)),'..','..','docs')+os.sep
def pandoc(path, shift):
    r=subprocess.run(['pandoc','-f','gfm','-t','html5','--shift-heading-level-by=%d'%shift,'--no-highlight',path],capture_output=True,text=True,encoding='utf-8',check=True)
    return r.stdout
def drop_first_h1(md):
    return re.sub(r'^# .*\n','',md,count=1)
a_md=drop_first_h1(open(D+'START_HERE.md',encoding='utf-8').read())
b_md=drop_first_h1(open(D+'RHINO_VERIFICATION.md',encoding='utf-8').read())
open('a.md','w',encoding='utf-8').write(a_md); open('b.md','w',encoding='utf-8').write(b_md)
A=pandoc('a.md',0); B=pandoc('b.md',0)
# make ids unique per part and give every heading an id
def idify(frag,prefix):
    n=[0]
    def rep(m):
        n[0]+=1
        tag,attrs,inner=m.group(1),m.group(2),m.group(3)
        attrs=re.sub(r'\s*id="[^"]*"','',attrs)
        return '<%s id="%s-%d"%s>%s</%s>'%(tag,prefix,n[0],attrs,inner,tag)
    return re.sub(r'<(h[1-4])([^>]*)>(.*?)</\1>',rep,frag,flags=re.S)
A=idify(A,'a'); B=idify(B,'b')
def headings(frag,maxlevel):
    out=[]
    for m in re.finditer(r'<(h[1-4]) id="([^"]+)"[^>]*>(.*?)</\1>',frag,flags=re.S):
        lvl=int(m.group(1)[1]); 
        if lvl<=maxlevel: out.append((lvl,m.group(2),re.sub(r'\s+',' ',re.sub(r'<[^>]+>','',m.group(3))).strip()))
    return out
tocA=[(l,i,t) for l,i,t in headings(A,3)]   # START_HERE h2 -> level 2, h3 -> level 3
tocB=[(l,i,t) for l,i,t in headings(B,2)]   # sections only
toc=[(1,'partA','Part A. The easy guide: install, first ten minutes, everyday jobs, problems')]+tocA+[(1,'partB','Part B. Step-by-step Rhino checks (every step: do, expect, send back)')]+tocB
json.dump(toc,open('toc.json','w'),ensure_ascii=False)
def tocrows(pages):
    rows=[]
    for l,i,t in toc:
        pg=pages.get(i,'00') if pages else '00'
        rows.append('<tr class="l%d"><td class="t"><a href="#%s">%s</a></td><td class="p">%s</td></tr>'%(l,i,html.escape(t),pg))
    return '<table class="toc">'+''.join(rows)+'</table>'
css='''
@page{size:A4;margin:20mm 18mm 20mm 18mm}
body{font-family:"Carlito","DejaVu Sans",sans-serif;font-size:10.5pt;line-height:1.38;color:#1b1f24}
h1{font-size:20pt;color:#0b3d6b;border-bottom:2px solid #0b3d6b;padding-bottom:4px;margin-top:0;page-break-before:always}
h2{font-size:15pt;color:#0b3d6b;margin-top:20px;page-break-after:avoid}
h3{font-size:12pt;color:#24527a;margin-top:14px;page-break-after:avoid}
h4{font-size:11pt;page-break-after:avoid}
p,li{orphans:3;widows:3}
code{font-family:"DejaVu Sans Mono",monospace;font-size:9pt;background:#eef2f6;padding:0 2px;border-radius:2px}
pre{background:#f3f5f8;padding:6px;white-space:pre-wrap;word-break:break-word;font-size:9pt;border-left:3px solid #9bb3cc}
table{border-collapse:collapse;margin:8px 0;width:100%;font-size:9.5pt}
td,th{border:1px solid #c5cdd6;padding:3px 5px;vertical-align:top}
th{background:#e8eef5}
.cover{height:240mm;display:flex;flex-direction:column;justify-content:center}
.cover h1{border:0;font-size:34pt;page-break-before:avoid;margin-bottom:6px}
.cover .sub{font-size:16pt;color:#24527a;margin-bottom:30px}
.cover .meta{font-size:11pt;color:#444;line-height:1.7}
.note{border:1px solid #d9a441;background:#fff7e6;padding:8px 10px;margin:14px 0;font-size:10pt}
table.toc{border:0;font-size:10pt}
table.toc td{border:0;padding:1px 4px}
table.toc td.p{text-align:right;width:28px}
table.toc tr.l1 td{font-weight:bold;padding-top:7px;color:#0b3d6b}
table.toc tr.l2 td.t{padding-left:12px}
table.toc tr.l3 td.t{padding-left:28px;font-size:9.5pt}
table.toc a{color:inherit;text-decoration:none}
#toc h1{page-break-before:always}
'''
def page(pages):
    cover='''<section class="cover"><h1>Terrain Builder</h1><div class="sub">Tutorial guide for Windows 11 and Rhino 8</div>
<div class="meta">Version 1.0.2 (offline package)<br>Covers: installing, your first ten minutes, the everyday jobs, messages and codes, problems, and every step-by-step check you can run in Rhino 8.<br>Languages of the program: English and French.</div>
<div class="note"><b>Honest status.</b> The calculation layer (reading data, building and checking the surface, files, reports) has automatic tests that run without Rhino. The Rhino layer (commands, windows, panel) compiles but has never been run inside Rhino by its builders, and nothing was run on Windows: you are the first. This guide says what the program is meant to do and which step checks it. The plug-in files are not signed yet. The licence is not chosen yet: until the owner chooses one, this copy may not be redistributed.</div>
</section>'''
    howto='''<h1 id="howto" style="page-break-before:always">How to use this guide</h1>
<p>Read in this order on a Windows 11 computer:</p><ol>
<li><b>Part A, section 1</b> (what has and has not been tested). Short and important.</li>
<li><b>Part A, section 4</b> (install), including 4.4 (Windows App Control) and 4.6 (what Windows may show for a downloaded file). Install through Rhino&rsquo;s Package Manager (the .yak file) if you can; if you use the zip, right-click it, open Properties and tick Unblock <i>before</i> extracting.</li>
<li><b>Part A, section 5</b> (your first ten minutes), then section 6 (the main jobs) for what you came to do.</li>
<li><b>Part A, section 13</b> (for testers) tells you what to run and what to send back. The detailed steps are in <b>Part B</b>: each step has the same shape: a number, a title, <i>Do and expect</i> and <i>Send back</i>. Start with the smoke test at the top of Part B (about 40 minutes).</li></ol>
<p>The program works for any place on Earth with elevation or LiDAR data: examples in this guide rotate over several countries on purpose. Windows names of menus and Rhino options in this guide are written from memory of Rhino 8 and may differ slightly on your computer; if so, say what you see.</p>'''
    return '<!doctype html><html><head><meta charset="utf-8"><title>Terrain Builder: Tutorial guide for Windows 11</title><style>'+css+'</style></head><body>'+cover+howto+'<div id="toc"><h1>Table of contents</h1>'+tocrows(pages)+'</div><h1 id="partA">Part A. The easy guide</h1>'+A+'<h1 id="partB">Part B. Step-by-step Rhino checks</h1>'+B+'</body></html>'
pages=json.load(open('pages.json')) if len(sys.argv)>1 else None
open('guide.html','w',encoding='utf-8').write(page(pages))
