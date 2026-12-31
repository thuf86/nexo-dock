"""Converte SVGs do Lucide (ISC) em Geometry do WPF. Uso: gerar-icones.py <pasta-svg> <saida.xaml>"""
import re,sys,xml.etree.ElementTree as E
M=dict(settings="settings",briefcase="briefcase",code="code-xml",shield="shield",user="user",gamepad="gamepad-2",network="network",server="server",monitor="monitor",sparkles="sparkles",wrench="wrench",
search="search",grid="layout-grid",list="list",trash="trash-2",clock="clock",calendar="calendar",battery="battery-medium",charging="battery-charging",volume="volume-2",volumelow="volume-1",mute="volume-x",
wifi="wifi",wifioff="wifi-off",ethernet="ethernet-port",cpu="cpu",memory="memory-stick",disk="hard-drive",play="play",pause="pause",next="skip-forward",previous="skip-back",music="music",clipboard="clipboard-list",bell="bell",
tray="panel-bottom-open",history="history",star="star",power="power",lock="lock",moon="moon",restart="rotate-cw",logout="log-out",palette="palette",move="move",motion="activity",apps="package",folder="folder",widgets="blocks",
profiles="users",keyboard="keyboard",backup="archive-restore",update="download",info="info",plus="plus",minus="minus",close="x",check="check",down="chevron-down",up="chevron-up",right="chevron-right",left="chevron-left",
copy="copy",edit="pencil",export="upload",globe="globe",terminal="terminal",file="file",image="image",pin="pin",unpin="pin-off",external="external-link",maximize="maximize-2",minimize="minimize-2",eye="eye",eyeoff="eye-off",
separator="separator-vertical",drive="cloud",heart="heart",rocket="rocket",database="database",book="book-open",mail="mail",camera="camera",window="app-window",sun="sun",warning="triangle-alert",link="link")
d,out=sys.argv[1:]
def path(e):
    t=e.tag.split('}')[1]; g=lambda k,v=0:float(e.get(k,v))
    if t=="path":
        # Um "m" inicial é absoluto no SVG; ao juntar vários traços ele viraria relativo ao anterior.
        m=re.match(r"\s*m\s*([-+]?[\d.]+)[\s,]*([-+]?(?:\d*\.\d+|\d+))\s*(.*)$",e.get("d"),re.S)
        if not m: return e.get("d")
        r=m.group(3); return f"M{m.group(1)},{m.group(2)}"+("l" if r[:1] in "-+.0123456789" and r else "")+r
    if t=="circle" or t=="ellipse":
        r=g("r") or g("rx"); y=g("ry") or r; return f"M{g('cx')-r:g},{g('cy'):g}A{r:g},{y:g} 0 1 1 {g('cx')+r:g},{g('cy'):g}A{r:g},{y:g} 0 1 1 {g('cx')-r:g},{g('cy'):g}Z"
    if t=="line": return f"M{e.get('x1')},{e.get('y1')}L{e.get('x2')},{e.get('y2')}"
    if t in("polyline","polygon"): return "M"+e.get("points").strip()+("Z" if t=="polygon" else "")
    if t=="rect":
        x,y,w,h=g("x"),g("y"),g("width"),g("height"); r=g("rx") or g("ry")
        if not r: return f"M{x:g},{y:g}h{w:g}v{h:g}h{-w:g}Z"
        return f"M{x+r:g},{y:g}H{x+w-r:g}A{r:g},{r:g} 0 0 1 {x+w:g},{y+r:g}V{y+h-r:g}A{r:g},{r:g} 0 0 1 {x+w-r:g},{y+h:g}H{x+r:g}A{r:g},{r:g} 0 0 1 {x:g},{y+h-r:g}V{y+r:g}A{r:g},{r:g} 0 0 1 {x+r:g},{y:g}Z"
    raise SystemExit(t)
def fix(p):  # separa os indicadores compactados dos arcos (a2 2 0 012 2 -> 0 0 1 2 2)
    def arc(m):
        toks=[];s=m.group(2);i=0;n=0
        num=re.compile(r"[\s,]*([-+]?(?:\d*\.\d+|\d+\.?)(?:e[-+]?\d+)?)")
        while i<len(s.rstrip()):
            if n%7 in(3,4):
                q=re.compile(r"[\s,]*([01])").match(s,i)
            else: q=num.match(s,i)
            toks.append(q.group(1));i=q.end();n+=1
        return m.group(1)+" ".join(toks)
    return re.sub(r"([aA])([^a-zA-Z]+)",arc,p)
o=['<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">','  <!-- Gerado por scripts/gerar-icones.py a partir do Lucide (licença ISC). -->']
for k,f in M.items():
    r=E.parse(f"{d}/{f}.svg").getroot()
    o.append(f'  <Geometry x:Key="i.{k}">{" ".join(fix(path(e)) for e in r)}</Geometry>')
o.append('  <!-- Lixeira vazia: a mesma forma, sem as hastes. -->\n  <Geometry x:Key="i.trashempty">M19 6v14a2 2 0 0 1 -2 2H7a2 2 0 0 1 -2 -2V6 M3 6h18 M8 6V4a2 2 0 0 1 2 -2h4a2 2 0 0 1 2 2v2</Geometry>')
open(out,"w",encoding="utf-8").write("\n".join(o+["</ResourceDictionary>",""]))
print(len(M),"icones")
