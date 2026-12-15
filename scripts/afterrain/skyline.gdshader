shader_type spatial;
uniform sampler2D masonry : source_color, repeat_enable, filter_linear_mipmap, hint_default_white;
varying vec2 p;
varying float cap;
varying flat float phase;
void vertex() {
    vec3 dim=vec3(length(MODEL_MATRIX[0].xyz),length(MODEL_MATRIX[1].xyz),length(MODEL_MATRIX[2].xyz));
    vec3 local=(VERTEX+.5)*dim;
    p=vec2(abs(NORMAL.z)>.5?local.x:local.z,local.y);
    cap=abs(NORMAL.y);
    phase=dot(MODEL_MATRIX[3].xyz,vec3(.332,.744,.123));
}
float rnd(vec2 v){
    vec3 h=fract(v.xyx*vec3(.1101,.1143,.1327));
    h+=dot(h,h.zxy+18.46);
    return fract((h.x+h.y)*h.z);
}
void fragment() {
    vec2 tile=p/vec2(3.48,3.25);
    vec2 uv=fract(tile);
    vec2 cell=floor(tile)+floor(phase*7.);
    float ruin=rnd(cell);
    float pane=rnd(cell+vec2(.5,floor(uv.x*3.)));
    float age=rnd(floor(p*vec2(6.27,.78))+floor(phase));
    float jag=rnd(floor(p*7.82));
    float ledge=rnd(floor(vec2(p.x*.41,phase)));
    float erosion=sin(p.y*1.7+phase)+sin(p.x*2.2)+age*.88+jag*.42;
    float broken=step(.766,ruin)*step(.91,erosion)*step(abs(uv.y-.55),.28+.05*jag);
    float margins=min(min(uv.x,1.-uv.x)-.054,min(uv.y-.26,.88-uv.y));
    float span=clamp(max(fwidth(tile.x),fwidth(tile.y)),.007,.38);
    float glass=smoothstep(-.45*span,.45*span,margins)*(1.-cap)*COLOR.a;
    float bars=min(abs(fract(uv.x*3.+.5)-.5)/3.,abs(.715-uv.y));
    float transom=1.-smoothstep(.012-span*.39,.026+span*.52,bars);
    glass*=1.-.57*transom*min(1.,.042/span);
    float drip=.065*cos(p.x*14.+phase)+.11*sin(p.x*.77+phase+sin(p.y*.82))+.033*sin(p.x*46.);
    vec3 wall=COLOR.rgb*(.7+.43*ruin+drip);
    wall*=1.-.33*smoothstep(.07,.28,uv.y)*(1.-glass)*(1.-cap);
    vec3 pane_col=mix(vec3(.024,.037,.042),vec3(.096,.124,.118),step(.33,ruin)*pane);
    float wear=smoothstep(.39,.75,age*.51+.26*jag+.23*ruin);
    wall*=mix(vec3(1.07,1.05,.94),vec3(.29,.26,.192),wear);
    float cement=texture(masonry,p*.22+vec2(.13*phase,.0)).g;
    wall*=.67+.52*smoothstep(.035,.59,cement);
    pane_col=mix(pane_col,vec3(.009,.013,.015),broken);
    // Recessed bays pick up the sky above the roofline, with deeper
    // shadow on the soffit and a lighter drip ledge below the aperture.
    vec3 reflected=mat3(INV_VIEW_MATRIX)*reflect(-VIEW,NORMAL);
    float sky=smoothstep(.02,.46,reflected.y+.1*(pane-.5));
    float intact=glass*(1.-broken);
    float soffit=smoothstep(.69,.86,uv.y);
    float drip_edge=1.-smoothstep(.006,.027+span*.4,abs(uv.y-.226));
    wall*=1.+.31*drip_edge*min(1.,.09/span)*COLOR.a*(1.-cap);
    pane_col=mix(pane_col,vec3(.068,.146,.201),(.13+.54*sky)*(1.-broken));
    pane_col*=1.-.64*soffit;
    vec3 c=mix(wall,pane_col,glass);
    float ivy=smoothstep(.72,.86,.61*ledge+.17*age+.11*jag+.11*sin(p.y*1.14+phase));
    c=mix(c,vec3(.092,.138,.05)*(.82+jag),ivy);
    ALBEDO=c;
    EMISSION=(vec3(.147,.189,.215)*smoothstep(.65,.97,pane)*step(ruin,.52)*(.5+.5*uv.y)+vec3(.088,.082,.075)*step(.8,age)*step(ruin,.084))*glass*(1.-broken);
    EMISSION+=intact*vec3(.037,.058,.074)*sky*(.51+.43*pane);
    ROUGHNESS=mix(.89,.18+.26*ruin,intact);
    SPECULAR=.24+.42*intact;
}
void light(){
    float lit=dot(NORMAL,LIGHT);
    float cast=smoothstep(.245,.684,ATTENUATION);
    float sun=.15*smoothstep(.01,.34,lit)+.85*max(0.,lit);
    vec3 tint=mix(vec3(1.,.84,.709),vec3(1.,.977,.976),smoothstep(.12,.87,lit));
    DIFFUSE_LIGHT+=LIGHT_COLOR*tint*(sun*cast/PI);
}
