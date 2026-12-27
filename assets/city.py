"""Night station. Procedural pixel landscape, painted at 1:1."""
import os
from pathlib import Path
import random as ran, math
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont
ran.seed(16165)
rng = np.random.default_rng(212)
ri, u, c, p = ran.randint, ran.uniform, ran.choice, ran.random
W,H=768,400
Y,X=np.mgrid[:H,:W].astype(np.float32)
def fade(a,b,t):
    return tuple(int(v+(w-v)*t) for v,w in zip(a,b))
def asrgb(v):
    return Image.fromarray(np.clip(v,0,255).astype(np.uint8))
def noise(w,h):
    a=Image.fromarray(rng.standard_normal((h,w),dtype='f'))
    return np.asarray(a.resize((W,H),Image.Resampling.BICUBIC))
def colored(x,C):
    return x[:,:,None]*np.float32(C)
def blurspot(x,y,w,h):
    return np.exp(-((X-x)/w)**2-((Y-y)/h)**2)
def grad(z,stops):
    return np.stack([np.interp(z,[s[0] for s in stops],[s[1][i] for s in stops]) for i in range(3)],axis=2)
sky=grad(Y,[(0,(5,10,36)),(85,(14,27,76)),(156,(36,53,130)),(211,(106,66,169)),(260,(244,103,179)),(295,(74,67,145)),(342,(44,58,102))])
sky+=colored(blurspot(125,164,111,148),(81,2,50))+colored(blurspot(341,197,148,125),(43,2,40))
noise1=noise(15,11)*.59+noise(39,26)*.32+noise(99,63)*.22+noise(230,130)*.15
band=np.exp(-((Y+X*.28-175+noise1*12)/38)**2)
sky+=colored(band*np.maximum(noise1+.52,0),(15,14,31))
cx,cy,R=510,111,77
radius=np.hypot(X-cx,Y-cy)
sky+=colored(np.exp(-np.maximum(0,radius-R)/55),(4,105,133))
sky+=colored(np.exp(-abs(radius-R)/8),(48,92,104))
img=asrgb(sky)
def init():
    global d
    d=ImageDraw.Draw(img)
init()
def line(x,y,a,b,col,w=1):d.line((x,y,a,b),col,w)
def box(x,y,a,b,col):d.rectangle((x,y,a,b),col)
def dot(x,y,col):d.point((x,y),col)
def poly(pts,col):d.polygon(pts,col)
def light(x,y,col,k=5):
    px0,py0,px1,py1=max(x-2*k,0),max(y-2*k,0),min(W,x+2*k+1),min(H,y+2*k+1)
    if px0>=px1 or py0>=py1:return
    v=(px0,py0,px1,py1)
    patch=np.asarray(img.crop(v)).astype('f')
    patch+=colored(np.exp(-((X[py0:py1,px0:px1]-x)**2+(Y[py0:py1,px0:px1]-y)**2)/(k*k)),col)
    img.paste(asrgb(patch),(px0,py0))
blue=(62,200,253)
ice=(115,249,255)
pink=(255,69,155)
lilac=(174,119,255)
deep=(10,11,34)
def star(x,y,col,size):
    r=tuple(int(a*.62) for a in col)
    if size>0:line(x-size,y,x+size,y,r);line(x,y-size-1,x,y+size+1,r)
    if size>1:light(x,y,r,3)
    dot(x,y,col)
for _ in range(1450):
    x,y=ri(0,W-1),ri(0,223)
    if p()>.36+band[y,x]*.56:continue
    dot(x,y,fade(img.getpixel((x,y)),c([blue,pink,ice,(250,244,255)]),u(.14,.85)))
for x,y,s in [(421,70,1),(274,124,2),(648,45,2),(286,26,1),(341,17,1),(596,130,1),(221,94,1),(92,41,2),(725,81,2),(577,16,1),(563,24,1),(370,62,1),(225,32,1),(239,132,1)]:
    star(x,y,c([lilac,ice,(236,255,255)]),s)
# Sparse orbital arcs against the atmosphere.
orbit=Image.new("L",(W,H))
od=ImageDraw.Draw(orbit)
for index in [0,1,6]:
    pts=[(x,round(287-x*.294-.00043*(x-400)**2+index)) for x in range(300,750)]
    od.line(pts,255 if not index else 76)
img=asrgb(np.asarray(img)+colored(np.asarray(orbit)/255,(28,54,70)))
init()
# Cratered ice moon. Quantized tones over the disc and smaller rim craters.
moon=grad(Y,[(33,(223,255,252)),(87,(175,251,255)),(130,(105,225,249)),(188,(105,146,243))])
land=noise(32,15)+noise(70,26)*.72+noise(96,48)*.55+noise(209,96)*.47+noise(443,198)*.28
for _ in range(40):
    x,y=ri(cx-R,cx+R),ri(cy-R,cy+R)
    k=u(1.5,11)
    land+=blurspot(x,y,k,k*.8)*u(.4,2.3)
moon-=colored(np.floor(np.clip(land+.2,0,3))*np.clip((Y-20)/130,.5,1),(18,8,3))
moon+=colored(np.exp(-np.abs(radius-R)/3.8),(117,75,50))
img=asrgb(np.where((radius<R)[:,:,None],moon,np.asarray(img)))
init()
for a,b in [(197,253),(254,274),(275,336),(8,45)]:
    d.arc((cx-R-5,cy-R-5,cx+R+5,cy+R+5),a,b,(136,230,255))
for _ in range(14):
    deg=ri(0,360);r=R+ri(8,12)
    d.arc((cx-r,cy-r,cx+r,cy+r),deg,deg+ri(2,12),(78,151,218))
# Offset clouds in sharp, layered horizontal strokes.
clouds=noise(18,39)+.45*noise(43,98)+.32*noise(124,208)+.15*noise(210,330)
ct=Image.new('L',(W,H))
cd=ImageDraw.Draw(ct)
for x,y,w,h in [(126,94,110,6),(349,96,105,8),(448,125,68,4),(579,79,75,3),(665,69,62,10),(586,154,78,9),(317,181,121,11),(400,163,73,4),(512,187,61,5),(538,199,102,4),(105,58,52,3),(276,58,65,3),(719,121,89,7)]:
    for _ in range(80):
        z=ri(-w,w);k=ri(2,28)
        a=int((1-abs(z)/w)*h)
        yy=y+ri(-a,a)+int(z*-.043)
        cd.line((x+z,yy,x+z+k,yy),ri(95,255),ri(1,3))
mask=(np.asarray(ct)>100).astype(float)*np.clip(.64+clouds*.45,0,1)
rim=mask-np.roll(mask,2,0)
cc=grad(Y,[(48,(28,48,108)),(146,(78,103,184)),(236,(173,99,191))])+colored(blurspot(cx,cy,142,120),(18,74,35))
cc+=colored(np.maximum(0,rim),(68,62,81))
img=asrgb(np.asarray(img)*(1-mask[:,:,None]*.68)+cc*mask[:,:,None]*.68)
init()
def plane(x,y,k):
    for i in range(k*13):
        line(x-i,y+int(i*.24),x-i,y+int(i*.24),fade(img.getpixel((x-i,y+int(i*.24))),ice,.73*(1-i/(k*13))))
    poly([(x-4*k,y),(x+2*k,y-2*k),(x+8*k,y-k),(x+k,y+k),(x-5*k,y+2*k)],(18,38,77))
    line(x-3*k,y-1,x+5*k,y-k,blue)
    line(x-5*k,y,x-2*k,y,ice)
    light(x-4*k,y,(8,90,165),3*k)
    dot(x+4*k,y,pink)
plane(359,81,2);plane(335,97,1);plane(593,54,1);plane(455,182,1)
# Haze between rows of buildings.
def haze(y,k,col):
    global img
    img=asrgb(np.asarray(img)+colored(np.exp(-((Y-y)/k)**2),col))
    init()
def building(x,y,w,bottom,col,side,lamps,scale=1,facade=0):
    if w<4 or bottom<y:return
    top=ri(2,9)*scale
    right=x+w
    edge=x+int(w*u(.45,.86))
    if p()<.86:
        box(x+2,y-top,right-2,y,col)
        for _ in range(ri(1,5)):
            xx=ri(x+1,right-1)
            line(xx,y,xx,y-ri(1,10)*scale,col)
        if p()<.38:
            xx=x+w//2
            v=y-ri(11,22)*scale
            line(xx,v,xx,y,col,scale)
            dot(xx,v,pink)
    box(x,y,right,bottom,col)
    box(edge,y,right,bottom,side)
    if p()>.42:line(x,y,right,y,c(lamps))
    freq=ri(3,6)*scale
    step=ri(2,5)*scale
    for xx in range(x+1,right,step):
        cc=c(lamps)
        for yy in range(y+2,bottom-1,freq):
            if p()<.36:
                shade=col if xx<edge else side
                ccc=fade(shade,cc,u(.15,.84))
                line(xx,yy,min(xx+ri(0,step-1),right),yy,ccc,scale)
    if facade:
        accent=c(lamps)
        for v in range(y+5,bottom,ri(12,21)*scale):
            line(x,v,right,v,col,2)
            if p()<.6:line(x,v,edge,v,fade(col,accent,.53))
        if p()<.6:
            for i in range(ri(1,2)):
                xx=c([x+1,edge,right-1])-i*2
                line(xx,y+1,xx,y+(bottom-y)*u(.15,.97),accent)
        if p()<.47:
            box(x+1,y+3,x+min(w-1,ri(4,11)),y+4,accent)
for i in range(106):
    x=ri(-10,766);y=int(ri(185,252)+np.cos(x/38)*13)
    building(x,y,ri(7,19),316,(84,70,144),(116,82,162),[(236,129,217),(108,200,248),(153,137,219)])
haze(267,74,(78,9,57))
for i in range(58):
    x=ri(-10,766);y=int(ri(203,281)+np.cos((x-70)/43)*12)
    building(x,y,ri(10,30),326,(46,51,114),(76,57,134),[blue,(242,117,215),lilac],1,1)
haze(294,57,(47,15,58))

# Needle spire and ring antenna.
def spire(x,y,w,accent,h):
    body=(17,27,75);edge=(45,61,125)
    line(x,y,x,h,body,2)
    line(x,y+19,x,h,body,5)
    dot(x,y,(255,224,205))
    light(x,y,(193,25,66),4)
    line(x,y+18,x,y+22,accent)
    poly([(x-3,y+31),(x+4,y+31),(x+w//2,h),(x-w//2,h)],body)
    for yy in range(y+39,h-5,5):
        ww=int(3+(yy-y-30)/(h-y-30)*(w//2-2))
        line(x-ww,yy,x+ww,yy,edge)
        line(x+ww-1,yy,x+ww,yy,accent)
        line(x-ww,yy,x-ww+1,yy,accent)
    for yy,k in [(y+34,w//2+3),(y+41,w//3+2),(y+43,w//3)]:
        d.ellipse((x-k,yy-3,x+k,yy+2),body,accent)
    line(x,y+55,x,h-8,accent)
    light(x,y+34,tuple(int(q*.38) for q in accent),w)
spire(388,105,30,ice,307);spire(597,137,17,pink,289)
for x,y,w in [(92,157,40),(152,143,31),(211,113,26),(240,142,24),(270,177,37),(329,204,26),(416,224,21),(470,230,15),(542,227,30),(623,109,46),(664,133,37),(700,85,35)]:
    building(x,y,w,320,(19,28,75),(36,53,108),[pink,blue,lilac],1,1)
for i in range(41):
    x=ri(-10,766);y=int(ri(224,288)+np.cos((x+20)/35)*17)
    building(x,y,ri(10,38),337,(19,24,69),(43,43,100),[blue,pink,lilac,(255,157,144)],1,1)
haze(319,35,(28,27,64))
for x in range(0,768,19):
    building(x,ri(278,316),ri(17,37),348,(8,19,53),(28,39,84),[blue,ice,pink,lilac],1,1)
for x in range(0,768,7):
    box(x,ri(337,343),x+8,349,(11,20,58))
    if p()<.6:line(x,346,x+ri(2,6),346,c([pink,blue,ice,lilac]))
def tower(x,y,w,accent):
    body=(9,12,41);wall=(24,29,75);face=(18,39,85)
    right=x+w
    building(x+6,y,w-13,345,body,wall,[blue,lilac,pink],1,1)
    for j in [0,1]:
        xx=x+3+j*(w-7)
        line(xx,y+6,xx,345,body,7)
        line(xx,y+12,xx,ri(y+65,344),accent,2)
    for yy in range(y+19,341,29):
        box(x-1,yy,right+1,yy+4,body)
        line(x,yy,right,yy,wall)
        line(x+6,yy,right-5,yy,accent)
        line(x+6,yy+2,right-5,yy+2,fade(body,accent,.48))
        if p()<.64:
            for xx in range(x+7,right-7,4):
                box(xx,yy+7,xx+2,yy+10,fade(face,accent,u(.13,.79)))
    for yy in range(y+14,341,10):
        line(right-3,yy,right+1,yy,accent)
    for yy in range(y+19,341,58):
        light(x+w//2,yy,tuple(int(q*.21) for q in accent),w//2)
tower(175,89,37,blue);tower(289,195,34,pink);tower(639,172,35,ice)
def sign(x,y,sz,chars,accent):
    font=ImageFont.truetype(str(Path(os.environ['WINDIR'])/'Fonts'/'msyhbd.ttc'),sz)
    height=sz*len(chars)+5+3*len(chars)
    col=fade((11,8,40),accent,.1)
    box(x-3,y-3,x+sz+8,y+height+3,deep)
    box(x,y,x+sz+5,y+height,col)
    d.rectangle((x,y,x+sz+5,y+height),outline=accent)
    for i,ch in enumerate(chars):
        yy=y+i*(sz+3)+1
        d.text((x+3,yy),ch,font=font,fill=fade(accent,(255,255,255),.43))
        light(x+sz//2,yy+sz//2,tuple(int(q*.32) for q in accent),sz)
    for i in range(1,4):
        line(x+i*4,y+height+5,x+i*4+2,y+height+5,accent)
sign(268,224,11,'星港',ice)
sign(645,207,13,'極光',pink)

# Near-bank towers framing the river.
for x,y,w in [(73,114,49),(133,202,48),(158,251,57),(203,282,44),(226,304,32),(676,214,51),(624,288,64),(596,321,53),(711,131,45)]:
    building(x,y,w,349,(6,12,40),(24,24,69),[lilac,pink,blue],2,1)
tower(79,145,49,pink)
tower(694,177,60,lilac)
sign(701,202,17,'電波',ice)
# Elevated maglev viaduct and support pylons.
for x in [195,277,359,441,523,605,687]:
    yy=271+int((x-195)*.10)
    box(x-2,yy,x+2,349,(8,13,46))
    line(x+2,yy,x+2,347,(49,73,131))
    line(x-10,yy,x,yy+14,deep,3)
    line(x+10,yy+2,x,yy+14,deep,3)
line(195,278,700,328,(11,13,44),9)
line(195,273,700,323,(113,126,207))
line(195,276,700,326,(14,100,156))
for i in range(200,700,18):
    yy=275+(i-195)//10
    line(i,yy,i+6,yy,ice)
    if i%3==0:light(i,yy,(13,76,105),4)
for i in range(5):
    x=368+i*28;y=282+i*3
    poly([(x,y),(x+20,y+2),(x+26,y+7),(x,y+5)],(87,162,227))
    line(x,y+4,x+21,y+6,(17,44,85),2)
    for j in range(5):line(x+2+j*4,y+3+j//2,x+4+j*4,y+3+j//2,ice)
    line(x,y+6,x+25,y+8,pink)
light(503,301,(55,147,165),6)
# High-rise silhouette, lit server rooms, and hanging shop signs.
building(-13,30,68,349,(6,9,32),(18,21,53),[blue,pink],2,1)
building(43,75,35,349,(5,12,37),(24,30,69),[blue,lilac],2,1)
for y in [84,161,225,287]:
    box(-1,y,84,y+9,deep)
    line(0,y,82,y,blue,2)
    for x in range(1,85,4):
        line(x,y-6,x,y,deep)
    line(0,y-6,82,y-6,deep)
    line(0,y+7,40,y+7,pink)
    for x in [18,55,71]:line(x,y+8,x-9,y+18,deep,3)
for y in [44,99,129]:
    line(44,y,108,y,deep,4)
    line(49,y+17,84,y,deep,3)
    line(85,y,85,y+12,deep,2)
sign(78,49,21,'夜航局',pink)
sign(44,173,15,'天文台',ice)
for x,y,w in [(-1,209,35),(33,290,58),(97,255,37),(140,303,40),(728,245,46),(696,308,40)]:
    building(x,y,w,349,(5,9,29),(14,20,52),[blue,pink,lilac],2,1)
# Overhead wires.
for xa,ya,xb,yb,k in [(2,8,188,89,18),(4,23,185,92,21),(-5,54,160,195,37),(655,133,787,43,34),(650,134,787,43,29)]:
    for off in [0,3]:
        pts=[]
        for xx in range(xa,xb):
            t=(xx-xa)/(xb-xa)
            pts.append((xx,round(ya+(yb-ya)*t+4*k*t*(1-t)+off)))
        d.line(pts,(9,13,44))
# Parapets, rooftop machinery and lights along the waterfront.
for x,y,w in [(81,319,38),(19,283,47),(12,305,50),(121,326,32),(164,333,40),(679,324,44),(730,302,49)]:
    color=c([blue,lilac,pink])
    box(x,y-7,x+15,y,(9,21,53))
    line(x,y-7,x+15,y-7,(62,72,127))
    for i in range(3):
        line(x+2,y-6+2*i,x+12,y-6+2*i,(5,11,39))
    for xx in range(x+18,x+w,5):line(xx,y-5,xx,y,(5,17,47))
    line(x+16,y-5,x+w,y-5,(25,45,80))
    box(x,y,x+w,348,(5,13,34))
    for yy in range(y,343,9):
        line(x,yy,x+w,yy,(36,50,99))
        line(x+2,yy+2,x+w-6,yy+2,fade(deep,color,u(.3,.96)))
        for xx in range(x+2,x+w-4,5):
            box(xx,yy+4,xx+2,yy+7,c([(15,34,80),(18,41,68),(42,37,85),fade(deep,color,u(.17,.69))]))
    light(x+w//2,y,tuple(int(q*.19) for q in color),14)
for x,y in [(15,181),(124,238),(163,278),(743,167),(737,277)]:
    col=c([blue,ice,pink])
    line(x,y,x,y+44,deep,3)
    for j in range(3):
        line(x-6,y+9+j*5,x+6,y+9+j*5,deep,2)
        line(x-5,y+8+j*5,x+4,y+8+j*5,fade(deep,col,.62))
    dot(x,y,col);light(x,y,(75,48,90),3)
for xx in range(0,W,17):
    col=c([blue,lilac,pink,(255,147,93)])
    yy=ri(339,344)
    line(xx,yy,xx,348,deep)
    line(xx,yy,xx+4,yy,col)
    light(xx+2,yy,tuple(int(q*.46) for q in col),4)
# Shoreline and river. Broken reflections are constrained to brighter sources.
line(0,349,W,349,(9,17,46),3)
for _ in range(55):
    x=ri(0,W)
    line(x,348,x+ri(1,8),348,c([blue,ice,pink,lilac]))
a=np.array(img).astype('f')
for y in range(350,H):
    q=y-350
    disp=noise1[y]*q*.4+rng.normal(0,1+q*.07,W)
    sx=(np.arange(W)+disp).astype('i')%W
    source=a[348-np.abs((q*2.8+rng.normal(0,3,W)).astype('i')),sx]
    a[y]=source*(.66-q*.006)+[5,12,28]
img=asrgb(a)
init()
for i in range(1350):
    x,y=ri(0,W-1),ri(350,399)
    cc=fade(img.getpixel((x,y)),c([ice,pink,lilac]) if p()<.22 else deep,u(.1,.65))
    line(x,y,x+ri(1,11),y,cc)
for x,col in [(92,pink),(197,blue),(305,pink),(362,blue),(479,ice),(521,lilac),(651,ice),(720,pink)]:
    for i in range(73):
        dy=ri(0,49)
        xx=int(ran.gauss(x,3+dy*.3))
        yy=350+dy
        clr=fade((8,14,42),col,u(.1,.96)*(1-.008*dy))
        line(xx,yy,xx+ri(1,9),yy,clr)
# Bloom from saturated pixels and cool edges.
a=np.asarray(img).astype('f')
hot=np.clip((a.max(2)-149)/106,0,1)
lit=asrgb(np.maximum(a-42,0)*hot[:,:,None])
protect=(1-.93*np.clip((R+6-radius)/7,0,1))*(1-.34*blurspot(465,189,117,62))
for k,scale in [(1.4,.47),(4,.31),(11,.22)]:
    a+=np.asarray(lit.filter(ImageFilter.GaussianBlur(k)))*scale*protect[:,:,None]
a*=1-.26*((X-W/2)/(W/2))[:,:,None]**4-.28*np.clip((Y-342)/58,0,1)[:,:,None]
img=asrgb(a)
img.save(Path(__file__).with_name("city.png"))
