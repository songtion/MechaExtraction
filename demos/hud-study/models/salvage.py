"""Small salvage icons for all other inventory materials."""
from math import sin, cos, pi

def populate(module, box, panel, disc, bolt, ring, stencil, W, B, N, S, O, Y, R, C, V, L, A, ICE, BLUE):
    module('scrap',-19)
    for j,m in enumerate([N,S,W]):
        z=.56-.43*j
        panel('Salvaged panel',[(-1.03,z+.29),(.92,z+.29),(1.03,z-.18),(.29,z-.54),(-.58,z-.46),(-1.07,z-.14)],.32-.25*j,.21,m,.036)
        bolt(-.78,.19-.25*j,z+.07,.106)
    for j in range(3):
        box('Caution',.16+.212*j,-.31,-.38,.12,.045,.42,O,.008,ang=25)
    box('Exposed rail',-.38,-.367,-.03,.272,.13,1.79,B,.025,ang=6)
    box('Edge',-.38,-.45,-.03,.133,.03,1.73,S,.012,ang=6)

    module('wire',14)
    for j in range(6):
        ring('Copper coil',.56,.85,-.39+j*.16,.148,O if j%2 else Y)
    for s in [-1,1]:
        box('Tie',s*.706,0,0,.437,1.02,.218,N,.018)
        box('Latch',s*.706,-.517,0,.262,.098,.189,S,.014)
    for j in range(2):
        z=.48-j*.27
        box('Connector',.67,-.57,z,.8,.27,.18,N,.027,ang=-10)
        box('Pin',1.13,-.57,z-.096,.4,.185,.127,Y,.021,ang=-10)
    module('rubber',-18)
    for y in [.28,.02,-.24]:
        ring('Gasket',.62,.964,y,.24,B)
        ring('Lip',.92,.96,y-.114,.028,N)
    for s in [-1,1]:
        box('Retainer',s*.797,0,0,.42,.866,.362,S,.028)
        box('ID',s*.797,-.45,0,.196,.04,.324,Y,.012)
    module('wasp',-22)
    box('Module',0,0,0,1.42,.85,1.59,N,.053,.14)
    for s in [-1,1]:
        box('Rail',s*.614,-.27,.11,.262,.53,1.55,Y,.03,.08)
        box('Clip',s*.614,-.55,.56,.18,.05,.45,W,.02)
    for j in range(5):
        box('Contact',-.48+.24*j,0,-.96,.117,.23,.51,Y,.02)
    disc('Amber',0,-.479,0,.516,.22,B,.018,6)
    disc('Emitter',0,-.61,0,.346,.11,A,.02,6)
    disc('Inset',0,-.68,0,.219,.09,Y,.012,6)

    module('joint',37)
    box('Link',0,0,0,.95,.69,1.62,R,.065,.115)
    for s in [-1,1]:
        disc('Pivot',0,0,.74*s,.55,.85,N,.042,12)
        disc('Inlay',0,-.433,.74*s,.433,.12,W,.02,12)
        disc('Socket',0,-.52,.74*s,.26,.145,B,.023,6)
        box('Hinge',.54*s,0,0,.188,.42,.844,S,.029)
    stencil(0,-.357,0,.61,W)

    module('bastion',-12)
    for j in range(3):
        x=(j-1)*.69
        box('Cell',x,0,0,.66,.87,1.688,N,.033,.11)
        box('Enamel',x,-.42,0,.52,.22,1.449,O,.045,.084)
        box('Level',x,-.546,.267,.184,.036,.611,A,.01)
        disc('Contact',x,0,.918,.22,.23,Y,.021,8,'Z')
    for z in [-.66,.66]:
        box('Bracket',0,-.516,z,2.211,.22,.195,S,.028)
        for s in [-1,1]:bolt(.86*s,-.63,z)

    for name,body,glow,n in [('rocket',R,A,3),('mother',W,V,6)]:
        module(name,13)
        disc('Chassis',0,0,0,1.02,.96,N,.072,12)
        ring('Rim',.617,1.04,-.41,.237,Y)
        for j in range(n):
            a=360*j/n
            ring('Vane',.639,1.13,-.27,.894,body,a+5,a+360/n-5)
            ring('Inset',.778,.963,-.735,.051,N,a+11,a+360/n-11)
            ring('Charge',.814,.915,-.773,.026,glow,a+13,a+360/n-13)
        disc('Reactor',0,-.501,0,.598,.421,B,.033,12)
        disc('Glass',0,-.707,0,.511,.242,glow,.045,12)
        disc('Iris',0,-.845,0,.321,.094,Y if n==3 else C,.02,6)
        disc('Glint',0,-.917,0,.165,.066,ICE,.015,6)
