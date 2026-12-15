"""Salvage, electronic components and interchangeable frame cores for the UI."""
from math import sin, cos, pi, radians

def populate(module, box, panel, disc, bolt, ring, stencil, W, B, N, S, O, Y, R, C, V, L, A, ICE, BLUE):
    module('lens', -12)
    for radius, y, depth, color in [(.84,.32,.6,N),(.91,.52,.1,S),(.97,-.06,.31,W),
                                   (.98,-.16,.08,Y),(.9,-.3,.28,B),(.82,-.44,.17,S),
                                   (.71,-.52,.08,B),(.58,-.57,.06,BLUE),(.46,-.608,.05,V),
                                   (.31,-.641,.027,C),(.248,-.656,.023,BLUE)]:
        disc('Optic',0,y,0,radius,depth,color,.018,56)
    for j in range(12):
        ring('Focusing ring',.744,.794,-.532,.026,N,j*30,j*30+19)
    ring('Lens highlight',.476,.529,-.624,.012,C,76,151)
    disc('Reflection',-.164,-.674,.184,.096,.021,ICE)
    disc('Glint',.158,-.67,-.084,.044,.017,C)
    for i in range(4):
        a=radians(i*90+45)
        bolt(.638*cos(a),-.566,.638*sin(a))

    module('circuit', -21)
    box('Substrate',0,0,0,2.03,.156,1.69,BLUE,.021,.115)
    box('PCB',0,-.081,0,1.958,.041,1.63,V,.016,.101)
    for j in range(12):
        x=-.797+j*.145
        box('Pad',x,-.113,-.697,.088,.035,.237,Y,.01)
        box('Trace',x,-.112,-.42,.026,.024,.313,S,.004)
    for s in [-1,1]:
        for j in range(6):
            box('Pin',s*.495,-.151,.432-j*.135,.343,.072,.062,Y,.011)
            box('Trace',s*.703,-.117,.432-j*.135,.182,.03,.026,S,.005)
        for k in [-1,1]:
            bolt(s*.86,-.111,k*.628,.078)
            box('Relay',s*.807,-.174,k*.21,.174,.156,.337,B,.017)
            box('Reflector',s*.807,-.263,k*.21,.094,.044,.198,W,.007)
    box('Package',0,-.182,.074,.97,.18,.958,B,.032,.088)
    box('Die',0,-.278,.074,.734,.06,.711,S,.018,.062)
    box('Seal',0,-.314,.074,.588,.034,.594,N,.01,.048)
    stencil(0,-.334,.12,.453,W)
    box('Diagnostics',0,-.332,-.043,.364,.01,.034,L,.002)
    for i in range(7):
        box('Resistor',-.53+.172*i,-.159,.67,.109,.099,.128,W,.009)

    module('motor', 19)
    for j in range(8):
        a=pi*j*.25
        disc('Copper winding',.653*cos(a),0,.653*sin(a),.181,1.22,O,.025,24)
        for y in [-.3,0,.3]:
            disc('Rib',.653*cos(a),y,.653*sin(a),.192,.05,Y,.014,24)
    for s in [-1,1]:
        disc('End cap',0,s*.632,0,.922,.183,N,.035,12)
        disc('Collar',0,s*.758,0,.826,.107,W,.02,12)
        disc('Bearing',0,s*.86,0,.563,.18,B,.021)
    disc('Axle',0,-1.04,0,.32,.357,S,.025,8)
    disc('Keyway',0,-1.225,0,.155,.03,N,.009,6)
    for j in range(6):
        a=radians(60*j)
        bolt(.676*cos(a),-.817,.676*sin(a),.072)
        ring('Signal band',.369,.447,-.956,.022,C,60*j,60*j+45)

    module('gold', 9)
    box('Bullion',0,.11,0,2.68,.72,1.062,Y,.074,.17)
    box('Ingot',0,-.259,0,2.55,.082,.94,Y,.035,.159)
    for f in [-1,1]:
        box('Strap',f*.871,.069,0,.209,.876,1.12,N,.022,.049)
        box('Thread',f*.87,-.37,0,.112,.033,1.06,S,.01)
    panel('Mint mark',[(-.313,.096),(-.006,.343),(.314,.096),(0,-.12)],-.306,.026,N,.006)
    stencil(0,-.309,-.252,.637,N)

    module('sentinel', -12)
    disc('Core frame',0,.058,0,1.094,.721,N,.085,8)
    disc('Dish',0,-.344,0,.864,.206,B,.04,40)
    ring('Metal rim',.61,.79,-.437,.122,S)
    disc('Casing',0,-.513,0,.628,.224,R,.059,12)
    disc('Lens',0,-.634,0,.454,.153,O,.037,24)
    disc('Signal',0,-.712,0,.297,.056,A,.02,8)
    disc('Charge',0,-.749,0,.172,.031,ICE,.008,8)
    for j in range(4):
        a=j*90
        ring('Shell',.77,1.065,-.32,.434,W,a+6,a+84)
        ring('Groove',.838,.951,-.539,.028,N,a+14,a+47)
        ring('Marker',.865,.923,-.562,.028,A,a+18,a+41)
        b=radians(64+a)
        bolt(.921*cos(b),-.536,.921*sin(b),.082)

    for name,material,light,length in [('frame',W,C,1.02),('heavy',O,A,1.24),('light',BLUE,L,.873)]:
        module(name,-4)
        box('Mount',0,.08,0,length*1.74,.987,1.8,N,.054,.32)
        box('Spine',0,-.408,.037,.928,.392,1.864,B,.049,.193)
        for k in [-1,1]:
            disc('Coupling',.45*k,-.012,.781,.282,.61,S,.033,16,'Z')
            disc('Insulator',.45*k,-.012,1.061,.243,.108,B,.022,16,'Z')
            disc('Contact',.45*k,-.012,1.122,.181,.075,Y,.016,16,'Z')
            points=[(length*k*x,z) for x,z in [(.284,1.01),(.814,.945),(1.077,.696),(.967,-.431),(.553,-1.034),(.256,-.853),(.471,-.127),(.432,.512)]]
            panel('Shell',points,-.273,.767,material,.054)
            box('Cover',.725*k,-.661,.272,.261,.149,.963,N,.033,.095,ang=-k*6)
            box('Bar',.725*k,-.754,.287,.099,.045,.632,light,.012,.027,ang=-k*6)
            bolt(.666*k,-.673,-.484,.066)
            if name=='heavy':
                box('Power bank',1.17*k,.004,-.094,.403,.819,1.426,S,.066,.139)
                for i in range(4):
                    box('Guard',1.174*k,-.439,i*.223-.409,.328,.117,.138,B,.023)
            if name=='light':
                panel('Fin',[(k*.568,.482),(k*1.08,1.3),(k*.871,.141)],.097,.26,W,.027)
        for i in range(5):
            box('Cooling',0,-.63,-.77+i*.118,.617,.092,.061,S,.01)
        disc('Well',0,-.598,.194,.476,.199,S,.025,8)
        disc('Socket',0,-.706,.194,.392,.084,B,.018,8)
        disc('Indicator',0,-.756,.194,.29,.046,light,.013,8)
        disc('Plug',0,-.779,.194,.167,.04,N,.009,8)
        stencil(0,-.61,.784,.427,W)
