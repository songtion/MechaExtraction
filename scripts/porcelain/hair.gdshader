shader_type spatial;
render_mode unshaded, cull_disabled;
#include "res://scripts/porcelain/color.gdshaderinc"

uniform sampler2D drawing : filter_linear_mipmap_anisotropic, repeat_disable;
uniform vec3 pigment;
uniform vec3 dark_ink;
uniform vec3 body;
uniform vec3 shade;
uniform vec3 spark;
uniform vec2 effects;
uniform vec4 glint; // centre, half width, bend and hue seed from sculptHair()
uniform vec3 response_scale;
varying vec3 dome;
varying vec3 response;
varying float band_axis;
varying vec3 head_normal;
varying float dark;

void vertex() {
    // GLB metres to Viewer coordinates. Rebuild the missing hair controls
    // on the curved scalp, keeping the highlight continuous across UV seams.
    vec3 p = VERTEX*vec3(1.,-1.,1.)/.00042+vec3(0.,1000.,0.);
    dome = p-vec3(0.,351.,-9.);
    head_normal = NORMAL*vec3(1.,-1.,1.);
    dark = 1.-step(.35,display_rgb(COLOR.rgb).g);
    float phi = atan(p.x,p.z+9.);
    float rise = -normalize(dome).y;
    float lobe = .5+.5*cos(6.*phi+glint.w+.55*rise);
    float stroke = .5+.5*cos(17.*phi+3.4*rise+.5*sin(5.*phi)+glint.w);
    float curve = .042*cos(2.*phi+.34)+.018*(lobe-.5)+.012*(stroke-.5);
    float reg = (1.-smoothstep(184.,324.,abs(p.x)))*smoothstep(-210.,12.,p.z);
    float y_band = glint.x+glint.z*min(1.23,p.x*p.x/(217.*217.));
    float middle = mix(351.-251.*(.39-curve),y_band,reg);
    band_axis = .39+(middle-p.y)*.075/mix(21.,glint.y,reg)+.006*(lobe-.5);
    float gloss = .49+.34*lobe+.17*stroke+reg*(.39-.27*lobe-.12*stroke);
    response = response_scale*vec3(gloss,1.,1.);
}

void fragment() {
    vec3 v = normalize(transpose(mat3(VIEW_MATRIX)*mat3(MODEL_MATRIX))*VIEW)*vec3(1.,-1.,1.);
    vec3 n = normalize(head_normal);
    if (dot(n,v)<0.) n = -n;
    vec3 l = normalize(vec3(-.49,-.51,.70));
    vec3 blend_n = normalize(mix(n,normalize(dome),.38));
    float broad = dot(blend_n,l);
    float tone = .47*smoothstep(.012,.099,broad)+.53*smoothstep(.304,.395,broad);
    vec3 mid = mix(body,vec3(.282,.271,.282),dark);
    vec3 low = mix(shade,vec3(.137,.122,.173),dark);
    vec3 high = pow(mix(spark,vec3(.451,.412,.439),dark),vec3(2.2));
    if (spark.r == 0.) {
        // Future catalog entries can use the exported GLB palette.
        mid = display_rgb(COLOR.rgb);
        low = mid*vec3(.78,.74,.85);
        high = pow(mix(mid,vec3(1.),.48),vec3(2.2));
    }
    vec3 c = mix(pow(low,vec3(2.2)),pow(mid,vec3(2.2)),tone)*response.z;
    float spec = dot(blend_n,normalize(l+v));
    float w = .56*smoothstep(.35,.63,spec)+.44*smoothstep(.76,.95,spec);
    float h = band_axis+.058*v.y;
    h += (h-.39)*(.47*(1.-response.x));
    float band = .17*smoothstep(.23,.305,h)+.83*smoothstep(.324,.346,h)
                -.78*smoothstep(.437,.461,h)-.22*smoothstep(.49,.548,h);
    float fade = 1.-smoothstep(.36,.78,abs(v.y));
    c = mix(c,high,min(1.,effects.x*band*w*response.x*fade));
    float view = clamp(dot(v,n),0.,1.);
    float rim = (.18+.82*smoothstep(.015,.07,view))*(1.-smoothstep(.116,.26,view));
    c += high*max(0.,broad)*rim*response.y*effects.y;
    float grazing = .30*(1.-smoothstep(.015,.08,view));
    float edge = smoothstep(.945,.998,abs(2.*UV2.x-1.))*smoothstep(.22,.57,UV2.y);
    c = pow(max(c,vec3(0.)),vec3(1./2.2));
    c *= mix(vec3(1.),mix(pigment,dark_ink,dark),grazing+edge*.082);
    // The importer promotes the GLB albedo channel (TEXCOORD_1) to UV.
    ALBEDO = scene_rgb(linear_rgb(c*texture(drawing,UV).rgb));
}
