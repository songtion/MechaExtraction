extends Control

var latin := SystemFont.new()
var hangul := SystemFont.new()
var white := Color("fff9e9")
var mint := Color("88ffe2")
var ink := Color(.04,.061,.087,.64)
var fine := Color(1,.99,.94,.77)
var seconds := 1194.0
var ap := 3710.0
var max_ap := 3710.0
var en := 1.0
var ammo := 28
var reserve := 112

func _ready():
    mouse_filter=MOUSE_FILTER_IGNORE
    latin.font_names=PackedStringArray(["Segoe UI","Arial"])
    latin.font_weight=600
    hangul.font_names=PackedStringArray(["Malgun Gothic","Noto Sans CJK KR"])
    hangul.font_weight=700

func _process(dt):
    var s=int(seconds)
    seconds=maxf(0,seconds-dt)
    if s!=int(seconds):
        queue_redraw()

func label(msg:String,x:float,y:float,px:int,col:Color=white,align:int=0,ko:bool=false):
    var face:Font=hangul if ko else latin
    var span=face.get_string_size(msg,HORIZONTAL_ALIGNMENT_LEFT,-1,px).x
    var at=Vector2(roundf(x-span*align*.5),roundf(y))
    draw_string_outline(face,at+Vector2.DOWN,msg,HORIZONTAL_ALIGNMENT_LEFT,-1,px,4,Color(.027,.043,.065,.37))
    draw_string(face,at,msg,HORIZONTAL_ALIGNMENT_LEFT,-1,px,col)

func ln(a:Vector2,b:Vector2,c:Color=fine,w:float=1.5):
    draw_line(a+Vector2.DOWN,b+Vector2.DOWN,Color(.023,.034,.04,.45),w+1.45,true)
    draw_line(a,b,c,w,true)

func shape(p:Vector2,coords:Array,c:Color=white):
    var points=PackedVector2Array()
    for q in range(0,coords.size(),2):
        points.append(p+Vector2(coords[q],coords[q+1]))
    draw_colored_polygon(points,c)

func compass():
    var cx=960.
    for i in range(-20,21):
        var x=cx+i*12.5
        var h=13. if i%8==0 else 8. if i%4==0 else 4.
        ln(Vector2(x,50),Vector2(x,50-h),mint if i==8 else fine,2 if i%8==0 else 1.1)
    ln(Vector2(710,50),Vector2(1210,50),fine,1.2)
    label("W",760,33,16,white,1)
    label("NW",860,33,16,white,1)
    label("N",1060,33,16,mint,1)
    label("NE",1160,33,16,white,1)
    shape(Vector2(cx,49),[-7,-15,0,-5,7,-15],white)
    var s=ceili(seconds)
    label("%02d:%02d"%[s/60,s%60],cx,91,30,white,1)

func objective():
    var p=Vector2(1715,60)
    ln(p+Vector2(-29,-29),p+Vector2(-29,29),mint,3.3)
    draw_arc(p+Vector2(0,-4),9,-PI*1.2,PI*.2,28,ink,6.,true)
    draw_arc(p+Vector2(0,-4),9,-PI*1.2,PI*.2,28,mint,3.3,true)
    ln(p+Vector2(-7.3,1.3),p+Vector2(0,13),mint,3.2)
    ln(p+Vector2(7.3,1.3),p+Vector2(0,13),mint,3.2)
    draw_circle(p+Vector2(0,-4),2.8,mint,true,-1,true)
    label("탈출 지점",1741,53,15,mint,0,true)
    label("옥상가 입구",1740,81,21,white,0,true)

func gauges():
    ln(Vector2(30,1032),Vector2(62,991),white,2.7)
    ln(Vector2(30,1054),Vector2(44,1036),white,2.7)
    label("AP",80,1009,20,mint)
    label(str(int(ap)),130,1009,21,white)
    label("EN",80,1053,19,Color("b6edff"))
    for i in 2:
        var y=1019 if i==0 else 1047
        var start=80 if i==0 else 131
        var span=453-start
        var progress=clampf(ap/max_ap if i==0 else en,0,1)
        draw_rect(Rect2(start-2,y-2,span+4,13),ink)
        draw_rect(Rect2(start,y,span*progress,9),mint if i==0 else Color("ace7ff"))
        draw_line(Vector2(start,y),Vector2(start+span*progress,y),fine,1.1,true)
        for j in [1,2,3]:
            var x=start+span*j/4.
            draw_line(Vector2(x,y),Vector2(x,y+8),Color(.09,.19,.22,.35),1)

func slots():
    var p=Vector2(1364,1025)
    shape(p,[0,-1,23,-1,23,-5,30,-5,30,-9,45,-9,49,-6,83,-6,83,-4,105,-4,111,6,106,9,83,3,78,3,74,17,67,17,67,5,56,5,52,16,40,12,45,5,24,5,21,3,0,3],white)
    shape(p,[50,-8,50,-13,66,-13,69,-11,85,-11,85,-8],white)
    ln(Vector2(1497,1000),Vector2(1497,1054),fine,1.25)
    label("%02d"%ammo,1515,1038,34)
    label("/",1569,1036,22,fine)
    label(str(reserve),1586,1036,22)
    for k in 3:
        var b=Vector2(1689+70*k,1024)
        var c=mint if k==2 else white
        if k==0:
            draw_arc(b,20,0,TAU,48,fine,1.9,true)
            draw_arc(b,11,0,TAU,32,white,2.6,true)
            for j in 4:
                var d=Vector2.RIGHT.rotated(PI*.5*j)
                ln(b+d*8,b+d*23,white,2.)
        if k==1:
            shape(b,[-19,16,-16,8,9,-16,18,-19,15,-11,-8,14,-13,10],white)
            ln(b+Vector2(-15,-1),b+Vector2(1,15),white,3)
        if k==2:
            for j in 6:
                var a=TAU*j/6.-PI*.5
                ln(b+Vector2.from_angle(a)*22,b+Vector2.from_angle(a+TAU/6.)*22,c,2.1)
            draw_rect(Rect2(b-Vector2(10,3),Vector2(20,6)),white)
            draw_rect(Rect2(b-Vector2(3,10),Vector2(6,20)),white)
        label(["Q","E","T"][k],b.x,989,15,white,1)
        for j in 3:
            var h=b+Vector2(11*(j-1),34)
            shape(h,[-3,-3,3,-3,3,3,-3,3],mint if j!=2 or k==0 else ink)

func _draw():
    draw_set_transform(Vector2.ZERO,0,size/Vector2(1920,1080))
    compass()
    objective()
    gauges()
    slots()
    var p=Vector2(960,540)
    for i in 4:
        var v=Vector2.RIGHT.rotated(i*.5*PI)
        ln(p+v*8,p+v*19,white,2.1)
    draw_circle(p,1.55,white,true,-1,true)
