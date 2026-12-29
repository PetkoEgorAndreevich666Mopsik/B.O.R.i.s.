"""C-07 perforated racking, reusable trays and stores. Uses the Y-up joinery kit."""
# Front face of the channel is folded behind the flanges. Each slot is
# through-cut, backed by the central web. An unbroken row of *real* rectangular
# slots lets light enter from both sides at oblique viewing angles.
def upright(x, front, back, height, levels):
    for z in (front, back):
        box('cast',(x,.014,z+.026),(.109,.028,.115),.004)
        box('iron',(x,height/2+.014,z+.045),(.057,height-.028,.01),.002)
        for s in (-1,1):
            box('cast',(x+s*.028,height/2+.01,z+.024),(.009,height-.032,.051),.0015)
        if z == back:
            box('iron',(x,height/2+.014,z),(.054,height-.028,.009),.002)
    for s in (-1,1):
        box('iron',(x+s*.020,height/2+.014,front),(.021,height-.028,.008))
    # Coplanar, edge-to-edge steel strips leave 19 mm slots on 61 mm centres.
    for k in range(int(height/.061)):
        box('iron',(x,.0305+k*.061,front),(.019,.030,.008))
    for y in levels:
        box('cast',(x,y-.029,front-.01),(.067,.125,.017),.003)
        fastener((x,y+.001,front-.018),-Z,.012)
        fastener((x,y-.062,front-.018),-Z,.011)

def rack(cx, span, count, front, back, levels, gauge, height):
    width=span/count
    for i in range(count+1):
        upright(cx-span/2+width*i,front,back,height,levels)
    for i in range(count):
        mx=cx-span/2+(i+.5)*width
        for s in (-1,1):
            x=mx+s*(width/2-.025)
            z=back+.058+.009*s
            beam('iron',(x,.086,z),(2*mx-x,height-.064,z),.028,.012,.0015)
            for y in (.078,height-.064): fastener((x,y,back+.012),-Z,.012)
        fastener((mx,(height+.022)*.5,back+.042),-Z,.014)
        for y in levels:
            box('oak',(mx,y,(back+front)*.5+.017),(width-.068,gauge,back-front-.012),.005,seg=2)
            h=y-gauge*.5
            for s in (-1,1):
                x=mx+s*(width/2-.053)
                box('iron',(x,h-.017,(back+front)*.5+.019),(.042,.034,back-front+.034),.002)
                # Front consoles and locking tongue.
                beam('cast',(x+s*.033,h-.063,front-.012),(x-s*.056,h-.011,front-.012),.021,.017)
                box('iron',(x-s*.028,h-.009,front-.007),(.134,.018,.02),.002)
                box('oxide',(x-s*.009,h-.016,front-.025),(.031,.014,.021),.003)

def stamp(x,y,z):
    box('cast',(x,y,z),(.305,.067,.011),.003)
    for s in (-1,1): fastener((x+s*.131,y,z-.006),-Z,.007)
    for i,segments in enumerate(('adef','g','abcdef','abc')):
        for k,(u,v) in enumerate(((0,1),(1,.5),(1,-.5),(0,-1),(-1,-.5),(-1,.5),(0,0))):
            if 'abcdefg'[k] in segments:
                box('bone',(x+(i-1.5)*.047+u*.012,y+v*.018,z-.006),
                    (.025,.004,.002) if not u else (.004,.017,.002))

def tag(x,y,z,w=.151):
    box('rubber',(x,y,z),(w+.01,.059,.005),.002)
    box('linen',(x,y,z-.003),(w,.047,.003),.001)
    for s in (-1,1): box('alloy',(x+w*.49*s,y,z-.005),(.009,.052,.005))

def cog(x,y,z,r,teeth=15,metal='alloy',angle=0):
    # Profile extruded around a bored hub, cut shoulders on both sides.
    v=rot(angle,'X')@Y
    axis=rot(angle,'X')@(-Z)
    c=V((x,y,z))
    profile=[X*sin((i+u)*tau/teeth)+v*cos((i+u)*tau/teeth)
             for i in range(teeth) for u in (0,.115,.48,.605)]
    rings=[]
    for depth,root,tip in ((-.182,.28,.28),(-.182,.83,1),(.182,.83,1),(.182,.28,.28)):
        rings.append([c+axis*r*depth+p*r*(tip if j%4 in (1,2) else root) for j,p in enumerate(profile)])
    mesh(metal,rings,loop=True)
    spin(metal,c,axis,[(.16*r,.45*r),(.27*r,.45*r),(.29*r,.42*r),(.29*r,.28*r),(.16*r,.28*r)],18,True)
    if r>.075:
        spin('nickel',c,axis,[(.17*r,.78*r),(.208*r,.78*r),(.208*r,.71*r),(.17*r,.71*r)],24,True)

def bin_at(x,y,z,w,m,index):
    # Low nose, sloped side cheeks. Coordinates relative to open front edge.
    box(m,(x,y+.008,z+.204),(w,.016,.404),.004)
    box(m,(x,y+.063,z),(w-.021,.106,.012),.003)
    box(m,(x,y+.12,z+.405),(w-.021,.22,.012),.003)
    for s in (-1,1):
        xx=x+s*(w/2-.008)
        mesh(m,[[V((xx+d,y+j,z+k)) for j,k in ((.009,0),(.113,0),(.119,.057),(.224,.188),(.23,.405),(.009,.405))]
                for d in (-.006,.006)],.002)
        cable('alloy',[(xx,y+h,z+t) for h,t in ((.113,0),(.119,.057),(.224,.188),(.23,.402))],.006,6)
    rod(m,(x-w/2,y+.114,z-.004),(x+w/2,y+.114,z-.004),.01,8)
    tag(x,y+.062,z-.008,w*.52)
    if index==0:
        cog(x-.044,y+.118,z+.143,.102,16,'alloy',16)
        cog(x+.055,y+.093,z+.275,.077,13,'nickel',-9)
    elif index==1:
        for j in range(3):
            q=V((x+.036*(j-1),y+.119,z+.097+j*.076))
            axis=V((-.35+j*.14,-.31,-1)).normalized()
            for k,f in enumerate((1,.65)):
                r=f*.102
                spin(('alloy','nickel')[k],q,axis,[(-.028,r),(.027,r),(.03,r-.005),(.03,r-.016),(-.028,r-.016)],20,True)
            # Bronze cage bridges both races, leaving the bore and bevel unobstructed.
            spin('brass',q,axis,[(-.013,.065),(-.013,.088),(.013,.088),(.013,.065)],20,True)
    elif index==2:
        for j in range(6):
            point=V((x+.065*(j%3-1),y+.044+(j//3)*.057,z+.05+(j%3)*.033))
            axis=V((.18*sin(j),.05+.115*(j//3),1)).normalized()
            spin('alloy',point,axis,[(0,.029),(.024,.029)],6)
            spin('nickel',point,axis,[(.023,.017),(.185,.017),(.19,.014)],10)

def handcase(x,y,z,m,w=.492,h=.291):
    # A closed supply case with a pressed rim, two draw latches & drop bail.
    box(m,(x,y+h/2,z+.24),(w,h,.48),.017,seg=2)
    box('rubber',(x,y+h,z+.24),(w-.004,.012,.476),.004)
    box(m,(x,y+h+.036,z+.24),(w+.009,.061,.49),.014,seg=2)
    for s in (-1,1):
        p=V((x+s*(w/2-.059),y+h,z-.01))
        box('cast',p,(.052,.095,.022),.005)
        box('alloy',p-Z*.015-Y*.009,(.038,.061,.014),.004)
        rod('nickel',p-X*.024-Z*.019,p+X*.024-Z*.019,.006,8)
    y0=y+h-.069
    for s in (-1,1):
        box('cast',(x+s*.086,y0,z-.012),(.047,.063,.018),.004)
    cable('alloy',[(x+u,y0+v,z+d) for u,v,d in ((-.086,0,0),(-.086,0,-.028),(-.084,-.052,-.04),(-.072,-.061,-.042),(.072,-.061,-.042),(.084,-.052,-.04),(.086,0,-.028),(.086,0,0))],.009)
    rod('rubber',(x-.061,y0-.061,z-.042),(x+.061,y0-.061,z-.042),.015,10)
    tag(x,y+.058,z-.002)

def books(x,y,z,n):
    for i in range(n):
        h=(.284,.315,.306,.277,.324)[i%5]
        xx=x+i*.073
        mat=('slate','cast','oxide','slate','iron')[i%5]
        box('linen',(xx,y+h*.5,z+.135),(.057,h-.01,.22),.002)
        for s in (-1,1):
            box(mat,(xx+s*.031,y+h*.5,z+.13),(.006,h,.251))
        box(mat,(xx,y+h*.5,z+.012),(.067,h,.025),.008)
        for v in (.037,h-.045,h-.055):
            box('brass',(xx,y+v,z),(.058,.004,.003))
        box('linen',(xx,y+h-.108,z),(.034,.073,.002))

def motor(x,y,z):
    # Stored reduction drive on its skid with fan shell and shaft key.
    box('cast',(x,y+.015,z),(.631,.03,.334),.005)
    for side in (-1,1):
        box('iron',(x+.19*side,y+.062,z),(.107,.071,.221),.006)
        for k in (-1,1):
            fastener((x+.19*side,y+.03,z+.14*k),Y,.013)
    p=V((x-.066,y+.179,z))
    spin('iron',p,X,[(-.236,.098),(-.219,.127),(-.164,.127),(-.158,.136),(-.135,.136),(-.132,.11),(.142,.11),(.151,.124),(.169,.124)],24)
    for k in range(22):
        a=k*tau/22
        box('alloy',p+V((0,.122*cos(a),.122*sin(a))),(.262,.029,.009),.0015,rot(360*k/22,'X'))
    box('cast',p+Y*.142,(.141,.05,.107),.007)
    box('alloy',p+Y*.17,(.134,.008,.102),.002)
    q=p+X*.22
    box('cast',q,(.137,.242,.248),.02,seg=2)
    box('iron',q-Z*.127,(.131,.181,.012),.004)
    for i in (-1,1):
        for j in (-1,1): fastener(q+X*i*.045+Y*j*.071-Z*.133,-Z,.009)
    spin('alloy',q,X,[(.06,.093),(.087,.093),(.092,.068),(.108,.068),(.11,.051)],22)
    spin('nickel',q,X,[(.11,.035),(.196,.035),(.199,.03)],16)
    box('cast',q+X*.16+Y*.036,(.052,.008,.011),.001)

def reel(x,y,z,r):
    q=V((x,y,z))
    for v in (0,.278):
        spin('cast',q,Y,[(v,.064),(v,r),(v+.019,r),(v+.019,.064)],28,True)
    # One wound profile rather than fifteen touching, internally capped rings.
    profile=[(.019,.079)]
    for i in range(15):
        h=.019+i*.0173
        profile.extend(((h,r-.035),(h+.008,r-.028)))
    spin('brass',q,Y,profile+[(.278,r-.035),(.278,.079)],20,True)
    spin('alloy',q,Y,[(.003,.07),(.317,.07),(.317,.048),(.003,.048)],18,True)

# Stock and Reserve share the scene's switch, light, four deck colliders and
# local datum. C-07 receives its second consignment after Mira's first job.
rack(0,2.482,2,-.907,-.234,(.18,.79,1.40,2.01,2.775),.07,2.841)
for x in (-1.15,1.15):
    box('iron',(x,2.601,-.674),(.048,.064,1.017),.005)
    beam('alloy',(x,2.613,-1.131),(x,2.778,-.263),.022,.023)
    box('iron',(x,2.593,-1.15),(.079,.116,.192),.009)
box('cast',(0,2.6,-1.15),(2.467,.091,.178),.012)
box('alloy',(0,2.564,-1.24),(2.375,.01,.009),.0015)
handcase(-.87,.215,-.781,'oxide',h=.275)
handcase(.381,.215,-.774,'cast',w=.56,h=.38)
handcase(.912,.215,-.742,'slate',w=.438,h=.33)
handcase(-.741,.825,-.756,'iron',w=.613)
bin_at(.274,.825,-.814,.361,'alloy',3)
books(.486,1.435,-.728,5)
bin_at(-.367,1.435,-.809,.385,'slate',3)
handcase(.532,2.045,-.797,'iron',w=.545,h=.31)
stamp(-.639,2.775,-.896)
finish('Stock')

handcase(-.33,.215,-.699,'iron',w=.471,h=.21)
bin_at(.657,.825,-.786,.343,'oxide',2)
bin_at(1.012,.825,-.797,.304,'cast',1)
handcase(-.856,1.435,-.788,'oxide',w=.467,h=.257)
books(.213,1.435,-.741,3)
reel(-.835,2.045,-.56,.223)
handcase(-.326,2.045,-.736,'slate',w=.432,h=.217)
finish('Reserve')

cx=-1.249
rack(cx,.826,1,-.83,-.241,(.11,.544,1.008,1.429,1.816,2.157),.047,2.196)
stamp(cx,2.157,-.821)
bin_at(cx+.18,.5675,-.767,.336,'alloy',3)
bin_at(cx-.18,1.4525,-.759,.345,'iron',3)
# Bake the narrow rack with the legs and top into the same Station finishes.
# Its removable contents are part of the equipped Fitout instead.
def supplies():
    # The shallow side trays are for sorted parts; keep each silhouette distinct.
    motor(cx,.1335,-.565)
    bin_at(cx-.18,.5675,-.771,.331,'oxide',2)
    bin_at(cx-.18,1.0315,-.776,.345,'alloy',0)
    bin_at(cx+.18,1.0315,-.769,.338,'iron',1)
    cog(cx-.221,1.555,-.613,.092,14,'alloy',12)
    books(cx+.046,1.4525,-.714,4)
    books(cx-.264,1.8395,-.699,3)
    # A split reduction unit, laid on the mat for inspection, and its cover.
    p=V((.764,.94,-.59))
    box('cast',p,(.248,.021,.169),.009,seg=2)
    for i in (-1,1):
        box('alloy',p+X*i*.119+Y*.036,(.012,.066,.169),.004)
        box('alloy',p+Z*i*.078+Y*.036,(.232,.066,.012),.004)
        for j in (-1,1):
            q=p+X*.104*i+Z*.065*j
            spin('alloy',q,Y,[(.008,.014),(.071,.014),(.071,.006),(.008,.006)],12,True)
    for u,v,r,n in ((-.044,.006,.057,20),(.048,-.009,.042,14)):
        q=p+X*u+Z*v+Y*.026
        cog(*q,r,n,'brass' if u>0 else 'nickel',90)
        rod('cast',q-Y*.019,q+Y*.034,.27*r,12)
    box('alloy',(.514,.936,-.59),(.213,.013,.146),.006,rot(11),2)
    box('cast',(.514,.944,-.59),(.191,.006,.124),.002,rot(11))
    for i in range(3):
        q=V((.93+.022*i,.935,-.622+.013*(i%2)))
        rod('nickel',q,q+Z*.031,.005,8)
        rod('alloy',q,q-Z*.007,.008,6)
