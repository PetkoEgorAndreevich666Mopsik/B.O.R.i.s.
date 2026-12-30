"""A1 west branch. Local +Z points towards the shop. Shared metre UVs from sector.py."""

def pilot(c, normal, warm=True, detail=True):
    # Cast foot light, porcelain base with beaded glass and roll cage.
    a=V(c)
    n=V(normal)
    u=y.cross(n)
    R=Matrix([u,y,n]).transposed()
    def hull(m,dims,h,depth,e=0):
        box(m,a+n*depth+y*h,dims,e,R)
    hull(iron,(.176,.308,.045),0,.019,.012 if detail else 0)
    hull(honey if warm else light,(.116,.223,.067),0,.065,.022 if detail else 0)
    if not detail: return
    for s in (-1,1):
        hull(steel,(.15,.036,.088),s*.115,.057,.01)
        for j in (-1,1):
            cap(a+u*(j*.066)+n*.043+y*(.132*s),n,.008)
        rod(iron,a+u*(s*.033)+n*.104-y*.11,a+u*(s*.033)+n*.104+y*.11,.0045,7)
    for h in (-.058,.012,.075):
        mid=a+n*.108+y*h
        rod(iron,mid-u*.06,mid+u*.06,.0045,7)
        for s in (-1,1):
            rod(iron,mid+u*(.06*s),mid+u*(.067*s)-n*.069,.0045,7)

def west_branch():
    # A side aisle to C-06 replaces one panel bay. Its turn is visible
    # through the screen but cannot bypass the closed gate.
    begin('WestGallery')
    step=3.4
    end=WEST-step*11
    branch=WEST-2.5*step
    box(lining,(end-.072,1.727,AXIS),(.092,3.48,4.19))
    box(stone,(branch,1.72,.475),(3.4,3.44,.22))
    box(lining,(branch,3.515,-1.18),(3.4,.156,3.168))
    box(lining,(branch+.54,1.68,-2.22),(.13,3.36,1.377))
    for s in (-1,1):
        box(steel,(branch+1.58*s,1.69,-1.224),(.16,3.4,3.21))
    lamp((branch,3.18,-1.48),length=.79)
    for i in range(11):
        cx=WEST-(i+.5)*step
        near=i<3
        bevel=.009 if near else 0
        for sign in (-1,1):
            face=AXIS-sign*2.036
            c=cx-step*.5
            if i==2 and sign<0:
                box(lining,(cx,3.049,face+.09),(step-.008,.79,.18))
                box(iron,(cx,2.704,face-.037),(step,.156,.19),.01)
            else:
                # Concrete piers carry continuous steel bumper channels.
                box(stone,(cx,1.72,face-sign*.093),(step-.006,3.45,.186))
                for h in (.258,.694):
                    box(iron,(cx,h,face+sign*.042),(step-.163,.13,.091),bevel)
                    box(steel,(cx,h+.039,face+sign*.09),(step-.166,.026,.014))
                    if i<4:
                        for k in range(-3,4):cap((cx+k*.454,h-.013,face+sign*.09),sign*z,.016)
                box(steel,(cx,.051,face+sign*.025),(step,.1,.051))
                box(iron,(cx,1.691,face+sign*.025),(1.002,1.398,.075),bevel)
                box(dark,(cx,1.691,face+sign*.066),(.917,1.313,.019),bevel)
                box(steel,(cx,1.691,face+sign*.079),(.881,1.28,.022),bevel)
                if i<5:
                    box(edge,(cx+.342,1.525,face+sign*.093),(.082,.162,.021),.005)
                    box(void,(cx+.342,1.525,face+sign*.104),(.052,.116,.01))
                    for k in (-1,1):
                        rod(iron,(cx-.43,1.69+.466*k-.063,face+sign*.093),
                                (cx-.43,1.69+.466*k+.063,face+sign*.093),.025)
            box(iron,(c,1.859,face+sign*.095),(.155,3.179,.196),bevel)
            box(steel,(c,1.886,face+sign*.196),(.186,3.118,.036),bevel)
            box(iron,(c,3.381,face+sign*.245),(.186,.11,.53),bevel)
            beam(iron,(c,3.038,face+sign*.198),(c,3.333,face+sign*.468),.104,.065,bevel)
            box(steel,(c,.229,face+sign*.141),(.256,.468,.285),bevel)
            if i<4:
                for h in (.599,1.382,2.21,2.957,3.241):
                    cap((c,h,face+sign*.216),sign*z,.014)
            pilot((c,.264,face+sign*.284),sign*z,True,i<2)
    finish()

def upper_gallery(side,back,top):
    # Thin rubber kick boards stay clear of the turn at the top of the
    # steps. A yellow return marks the deck edge over the moving belt.
    box(iron,(4.627,DECK+.104,back+.032),(3.043,.204,.065),.007)
    for a,b in ((3.147,side-.031),(side+.114,6.098)):
        zz=top-.048 if a<side else -6.238
        box(yellow,((a+b)/2,DECK+.001,zz),(b-a,.002,.048))
    for zz in (-7.563,-8.42,-9.277,-10.134,-10.973):
        box(steel,(6.148,DECK+.112,zz),(.059,.214,.725),.006)
    box(steel,(6.137,DECK+1.238,-7.095),(.08,2.476,.117),.008)
    for h in (.264,1.169,2.172):
        cap((6.097,DECK+h,-7.095),-x,.016)

    # Carry the low gallery's steelwork, road paint and periodic service
    # bays on above the tunnel. The first bay opens into the landing.
    for sign in (-1,1):
        zz=AXIS+sign*1.043
        box(yellow,(15.773,DECK+.001,zz),(18.002,.002,.099))
        wall=AXIS+sign*2.03
        for h in (.252,.638):
            box(iron,(15.674,DECK+h,wall-sign*.041),(18.21,.124,.084))
            box(steel,(15.674,DECK+h+.031,wall-sign*.087),(18.207,.026,.015))
        for i in range(5):
            cx=6.734+4.4*i
            box(iron,(cx,DECK+1.241,wall-sign*.093),(.171,2.49,.195))
            box(steel,(cx,DECK+1.286,wall-sign*.197),(.182,2.373,.033))
            box(steel,(cx,DECK+.212,wall-sign*.127),(.244,.424,.261))
            beam(iron,(cx,4.909,wall-sign*.187),(cx,5.258,wall-sign*.512),.113,.083)
            pilot((cx,DECK+.246,wall-sign*.257),-sign*z,True,False)
            if i==4:
                continue
            box(iron,(cx+2.108,DECK+1.341,wall-sign*.015),(1.021,1.213,.067))
            box(steel,(cx+2.108,DECK+1.341,wall-sign*.066),(.941,1.137,.051))
            box(dark,(cx+2.43,DECK+1.264,wall-sign*.109),(.098,.178,.038))
            box(edge,(cx+2.43,DECK+1.264,wall-sign*.131),(.033,.107,.009))


def threshold_pier(cx,cz):
    # Reinforced jamb for the grille. Its brass inspection lamp is recessed
    # in the steel shoe, not attached to the moving screen.
    box(lining,(cx,1.707,cz),(.314,3.442,.326),.015)
    box(steel,(cx,.306,cz),(.352,.62,.356),.014)
    for h in (.052,.615,3.18,3.334):
        box(iron,(cx,h,cz),(.366,.033,.374),.005)
    for sign in (-1,1):
        for h in (.127,.541,3.318):
            cap((cx+.14*sign,h,cz-(.186 if h>3 else .177)),-z)
        box(iron,(cx+.145*sign,1.906,cz-.167),(.019,2.542,.021),.003)
    pilot((cx,.332,cz-.18),-z,False)

def inspection_door():
    # Pivot is the original centre of the cover. The entire assembly shivers together.
    begin('TrunkCover')
    box(iron,(0,0,0),(.044,1.405,.791),.009)
    box(steel,(-.023,0,0),(.011,1.374,.753),.004)
    for s in (-1,1):
        for j in (-1,1):
            cap((-.029,.643*s,.336*j),-x,.012)
        box(iron,(-.031,s*.475,.375),(.043,.161,.037),.006)
        for j in (-1,0,1):
            h=s*.475+.058*j
            rod(steel,(-.04,h-.027,.39),(-.04,h+.027,.39),.023,16,.002)
        for j in (-1,1):cap((-.03,s*.475+j*.046,.33),-x,.009)
    box(edge,(-.031,.008,-.296),(.016,.197,.093),.007)
    box(void,(-.04,.008,-.296),(.012,.17,.073),.004)
    for h in (-.062,.078):
        cap((-.046,h,-.296),-x,.007)
    rod(steel,(-.044,.01,-.296),(-.068,.01,-.296),.031,20,.003)
    rod(bolt,(-.067,.01,-.296),(-.072,.01,-.296),.024,24)
    box(void,(-.072,.01,-.296),(.003,.007,.034))
    # Stamped rib around the bottom return.
    for h in range(4):
        box(dark,(-.03,-.51+h*.045,.021),(.006,.024,.431),.002)
        box(steel,(-.039,-.5+h*.045,.021),(.021,.016,.442),.003,rot('Z',-.27))
    finish()

def passage_edges():
    # Rolled steel plinth under the observation post. Leave the independent
    # side door and all of its swing clear. The bevel follows the serving hatch.
    returns=[(WEST+.181,-2.779),(-2.959,-2.779),(-2.34,-2.16),(-2.34,-1.944)]
    mitres=[(0,-1),(.414214,-1),(1,-.414214),(1,0)]
    def toe(m,depth,lo,hi,bevel):
        section=[(ax+depth*dx,az+depth*dz) for (ax,az),(dx,dz) in zip(returns,mitres)]
        section.extend([(ax-depth*dx,az-depth*dz) for (ax,az),(dx,dz) in zip(returns,mitres)][::-1])
        loft(*[[(a,h,b) for a,b in section] for h in (lo,hi)],m,bevel)
    toe(iron,.031,-.009,.037,.003)
    toe(steel,.04,.035,.048,.002)
    box(iron,(-2.34,.016,-.373),(.062,.049,.242),.004)
    for s in (-1,1):
        # A run of guards protects the cabinets from the wheels of a cart.
        h=.37+.178*s
        box(iron,(3.442,h,-1.528),(.108,.114,2.18),.009)
        box(dark,(3.379,h,-1.528),(.031,.082,2.114),.007)
        for i in range(5):cap((3.363,h,-.54-.49*i),-x,.013)
    # Guard at the C-07 end of the aisle and a small pool of light.
    box(steel,(3.317,1.72,-.246),(.211,3.44,.22),.009)
    box(iron,(3.291,.351,-.305),(.337,.714,.25),.016)
    pilot((3.291,.342,-.43),-z,False)
    for cx in (-1.62,2.261):
        box(steel,(cx,1.701,-.156),(.118,3.42,.079),.006)
        box(iron,(cx,.24,-.175),(.168,.482,.103),.008)
        for h in (.106,.368,1.324,2.281,3.222):cap((cx,h,-.229 if h<.48 else -.196),-z,.013)
    for cx,w in ((-1.563,1.177),(2.133,2.272)):
        box(iron,(cx,.096,-.153),(w,.186,.067),.005)
        box(steel,(cx,.173,-.19),(w,.025,.017),.004)
