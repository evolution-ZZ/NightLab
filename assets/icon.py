from PIL import Image,ImageDraw
from pathlib import Path
b=Image.new('RGBA',(256,256)); d=ImageDraw.Draw(b)
d.rounded_rectangle((4,4,251,251),radius=58,fill='#0A1225',outline='#283F66',width=5)
for x,c in [(29,'#50E5FF'),(91,'#C1A2FF')]:
    d.polygon([(x,196),(x+70,59),(x+112,59),(x+42,196)],fill=c)
d.ellipse((179,155,219,195),fill='#FF85BF')
b.save(Path(__file__).with_name('mark.ico'),sizes=[(i,i) for i in [16,20,24,32,40,48,64,128,256]])
