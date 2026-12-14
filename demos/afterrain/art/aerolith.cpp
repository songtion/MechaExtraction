// Aerolith / the drowned rail district. Standalone deterministic C++17 mesh generator.
#include <stdio.h>
#include <stdint.h>
#include <math.h>
#include <stdlib.h>
#include <string.h>
using U=uint32_t;
constexpr float pi=3.14159265f;
static U seed=17209;
float r(float a=0,float b=1){ seed^=seed<<13;seed^=seed>>17;seed^=seed<<5;return a+(b-a)*(seed%100000)*.00001f; }
struct V{
 float x,y,z;
 V operator+(V q)const{return{x+q.x,y+q.y,z+q.z};}
 V operator-(V q)const{return{x-q.x,y-q.y,z-q.z};}
 V operator*(float k)const{return{x*k,y*k,z*k};}
 V cross(V q)const{return{y*q.z-z*q.y,z*q.x-x*q.z,x*q.y-y*q.x};}
 V unit()const{return *this*(1/sqrtf(x*x+y*y+z*z+1e-15f));}
};
V up{0,1,0},back{0,0,1},right{1,0,0};
V polar(float a,float h=0){return {sinf(a),h,cosf(a)};}
struct Vert{V p,n;U col;};
Vert vs[2000000]; int nv;
V lo{1e5,1e5,1e5},hi{-1e5,-1e5,-1e5};
U palette(U k,float l){
 U c=0xff000000;
 for(int i=0;i<3;i++){float channel=((k>>(16-i*8))&255)/255.f; c|=U(fminf(255,powf(channel,2.2f)*l*255+.5f))<<(8*i);}
 return c;
}
void v(V p,V n,U c){
 if(nv>=2000000) abort();
 lo={fminf(lo.x,p.x),fminf(lo.y,p.y),fminf(lo.z,p.z)};
 hi={fmaxf(hi.x,p.x),fmaxf(hi.y,p.y),fmaxf(hi.z,p.z)};
 vs[nv++]={p,n,c};
}
void quad(V a,V b,V c,V d,U k,float lv=1,float under=1){
 V n=(b-a).cross(d-a).unit();U top=palette(k,lv),base=palette(k,lv*under);
 v(a,n,base);v(b,n,base);v(c,n,top);v(c,n,top);v(d,n,top);v(a,n,base);
}
void solid(V p,V x,V y,V z,U k,float l=1){
 x=x*.5f;y=y*.5f;z=z*.5f;
 for(int i=0;i<3;i++){
   quad(p-x-y+z,p+x-y+z,p+x+y+z,p-x+y+z,k,l);
   quad(p+x-y-z,p-x-y-z,p-x+y-z,p+x+y-z,k,l);
   V t=x;x=y;y=z;z=t;
 }
}
void box(V p,float w,float h,float d,U k,float angle=0,float l=1){solid(p,polar(angle+pi/2)*w,up*h,polar(angle)*d,k,l);}
void link(V a,V b,float w,float thick,U k){
 V y=b-a,x=y.cross(fabsf(y.unit().z)>.95f?up:back).unit();
 // Thin rods use a double-sided strip across the view direction.
 if(w<=.17f && thick<=.27f){
   V e=(a.y<.013f && b.y<.013f) ? y.cross(up).unit()*(thick*.5f) : x*(w*.5f);
   quad(a-e,b-e,b+e,a+e,k);return;
 }
 solid((a+b)*.5f,x*w,y,x.cross(y).unit()*thick,k);
}
void drum(V p,float y,float z,float R,float R2,U k,int n=24,float l=1,float ao=1){
 for(int j=0;j<n;j++){
   V d=polar(j*2*pi/n),e=polar((j+1)*2*pi/n);
   quad(p+d*R+up*y,p+e*R+up*y,p+e*R2+up*z,p+d*R2+up*z,k,l,ao);
 }
}
const U old=0x898378, grey=0x948f84,light=0xc7c1ac, iron=0x574339,rust=0x7d4b33,olive=0x667039,deep=0x484647;
void rope(V a,V b,float sag,float R){
  V p=a;
  for(int j=1;j<=9;j++){
    float f=j/9.f;V q=a+(b-a)*f-up*(4*sag*f*(1-f));
    link(p,q,R,R,iron);p=q;
  }
}
void ivy(V a,float length,float scale){
  int n=2+int(length*4);V pos=a;
  for(int i=0;i<n;i++){
    pos=pos+V{r(-.054f,.054f),-length/n,r(-.04f,.04f)};
    for(int j=0;j<3;j++){
      V p=pos+V{r(-.13f,.13f),r(-.06f,.06f),r(-.12f,.12f)};
      V x=polar(r(0,3))*(r(.051f,.19f)*scale);
      V y=V{r(-.21f,.21f),r(.09f,.25f),r(-.18f,.18f)}*scale;
      quad(p-y,p+x,p+y,p-x,j%3?olive:0x9b9e4f,r(.53f,1.41f),.77f);
    }
  }
}
void skyline(){
 // Western platform of the interrupted aerial tramway.
 for(int i=0;i<2;i++){
  V b{-4.8f-14*i,0,-31.f+i*2.4f};
  box(b+up*.4f,3.4f,1,3.05f,deep);
  box(b+up*4.8f,2.45f,9.4f,2.35f,grey);
  for(int j=-1;j<2;j+=2){
    link(b+up*6.f,b+up*9.57f+right*(j*2.43f),1.04f,2.12f,old);
    box(b+V{.88f*j,4.81f,1.24f},.21f,7.1f,.21f,deep);
    box(b+V{.88f*j,4.81f,1.36f},.12f,7.1f,.21f,rust);
  }
  box(b+up*9.44f,6.1f,.79f,3.91f,grey);
  for(int j=0;j<6;j++)box(b+V{j*.93f-2.31f,9.93f,0},.73f,.67f,3.1f,iron);
 }
 auto lane=[](float x){return V{x,10.72f+.044f*x-(x>-3.8f?(x+3.8f)*.432f:0),-31-(x+4.8f)*.174f};};
 for(int i=0;i<21;i++){
   float x=-21.f+i;
   for(int row=-2;row<=2;row++){
     if(x>-2 && row<0)continue;
     V p=lane(x)+back*(row*1.15f),q=lane(x+1.05f)+back*(row*1.15f);
     if(x>-4){p.y+=r(-.14f,.15f);q.y+=r(-.21f,.19f);}
     if(row==2)link(p,q,.79f,1.22f,grey);
     else link(p,q,.64f,1.17f,old);
     link(p-up*.5f,q-up*.5f,.61f,.23f,iron);
     link(p-up*.81f,q-up*.81f,.115f,.52f,deep);
     
     if((row==1 || row==-1)&&x<-1)link(p+up*.36f,q+up*.36f,.14f,.16f,iron);
     if(row==2 && x<-2){
       V a=p+back*.54f;
       if(r()<.84f)link(a,a+up*1.46f,.061f,.092f,iron);
       for(int k=0;k<3;k++)link(a+up*(.62f+k*.41f),q+back*.54f+up*(.62f+k*.41f),.053f,.06f,rust);
       if(r()<.58f)for(int j=0;j<3;j++)ivy(a+V{r(-.4f,.4f),.47f,.16f},r(.4f,4.6f),r(.6f,1.6f));
     }
     if(x>=-3){
       for(int k=0;k<7;k++){
         V b=q+V{r(-.34f,.4f),r(-.34f,.33f),r(-.44f,.44f)};
         box(b,r(.09f,.69f),r(.16f,.57f),r(.05f,.65f),grey,r(-2,2),r(.4f,1.1f));
         if(x==-1)link(b,b+V{r(.1f,1.65f),r(-1.4f,.32f),r(-.28f,.31f)},.042f,.03f,rust);
       }
     }
   }
 }
 for(int j=0;j<7;j++){
   V a=lane(-1.25f)+back*(2.16f-j*.53f);
   rope(a,a+V{r(-6.9f,2.3f),r(-8.1f,-3.3f),r(-.4f,.54f)},r(.35f,2.7f),r(.026f,.05f));
 }
 for(int j=0;j<3;j++)rope(V{-13,13.f+j*.2f,-21},V{4.7f,4.67f+j*.5f,-19},2.06f+r(-.51f,.54f),.027f);
 link({4.7f,5.9f,-19},{5.55f,0,-19.64f},.139f,.12f,iron);
 // A collapsed deck at street level, the other half of the span.
 for(int j=0;j<4;j++){
   V a{4.f,0.18f,-27.f-j*1.02f},b{18,6.42f,-29.f-j*1.02f};
   link(a,b,r(.5f,1.1f),1.13f,grey);link(a+up*.58f,b+up*.58f,.18f,.36f,iron);
   for(int k=0;k<14;k++){
     V h=a+V{r(-2.f,2.f),r(-.23f,.44f),r(-.48f,.5f)};
     V t=polar(r(0,6),r(-.95f,.96f)).unit(),w=t.cross(up).unit();
     solid(h,t*r(.26f,1.01f),w.cross(t)*r(.13f,.66f),w*r(.27f,.77f),grey,r(.42f,1.24f));
   }
 }
}
// The lower faces of loose scree are buried in the ground.
void scree(V c,V a,V b,float height,U col,float value){
 V t=c+up*(height*.48f)+(a+b)*.35f;
 if(height>.043f){
   V edge[4]={c+a,c+b*.81f,c-a*.81f-b*.46f,c+a*.2f-b};
   V crown[4]={t+a*.53f,t+b*.43f,t-a*.51f-b*.3f,t-b*.64f};
   for(int j=0;j<4;j++)quad(edge[j],edge[(j+1)&3],crown[(j+1)&3],crown[j],col,value*.86f,.75f);
   quad(crown[3],crown[2],crown[1],crown[0],col,value);
   return;
 }
 V i=c+a, j=c+b, k=c-a-b;
 V n=(t-i).cross(j-i).unit();U base=palette(col,value*.6f),top=palette(col,value);
 for(int l=0;l<3;l++){
   n=(t-i).cross(j-i).unit();
   if(n.y<0)n=n*(-1);
   v(i,n,base);v(t,n,top);v(j,n,base);
   V temp=i;i=j;j=k;k=temp;
 }
}
void street(){
 box({0,-.167f,-46},98,.33f,146,0x898781);
 for(int s=-1;s<=1;s+=2){
  for(int i=0;i<65;i++){
    V p{4.25f*s,.07f,-1.f*i+3};
    box(p,.264f,r(.12f,.23f),.977f,grey,r(-.098f,.117f),r(.75f,1.11f));
  }
 }
 // Loose scree and deep seams following buckled sections of road.
 for(int i=0;i<40;i++){
   V p{r(-4.f,4.f),.003f,r(-35.f,4)};
   float a=r(-3.f,3.f),L=r(.012f,.043f);
   for(int j=0;j<11;j++){
     V q=p+polar(a+r(-.86f,.86f))*r(.068f,.31f);
     link(p,q,.0048f,L*(1-j/17.f),0x4c493a);
     for(int k=0;k<1;k++){
       float w=r(.013f,.089f)*(k?.42f:1.f);
       V b=p+polar(r(0,6))*r(.04f,.28f);
       scree(b,right*(w*.51f),back*(w*.33f),r(.006f,.018f),light,r(.31f,.8f));
     }
     p=q;
   }
 }
 for(int j=0;j<38;j++){
   V p{(j%2?-1:1)*r(1.69f,4.71f),-.007f,r(-42.f,1.f)};
   for(int i=0;i<6;i++){
      V c=p+polar(r(0,6.28f))*r(0,.92f);
      float s=r(.02f,.24f);V x=polar(r(0,6)),z=x.cross(up);
      V t=up*cosf(.32f)+x*sinf(.32f);
      scree(c,x*(s*.62f),z*(s*.51f),s*.48f,i%4?grey:light,r(.75f,1.49f));
   }
 }
}
void save(const char *f){
 char h[4096]; int bytes=nv*sizeof(Vert);
 int len=snprintf(h,sizeof h,R"({"asset":{"version":"2.0","generator":"Skyway C++"},"scene":0,"scenes":[{"nodes":[0]}],"nodes":[{"name":"Aerolith","mesh":0}],"meshes":[{"primitives":[{"attributes":{"POSITION":0,"NORMAL":1,"COLOR_0":2},"material":0}]}],"materials":[{"name":"Pigment","doubleSided":true,"pbrMetallicRoughness":{"metallicFactor":0,"roughnessFactor":0.82}}],"buffers":[{"byteLength":%d}],"bufferViews":[{"buffer":0,"byteLength":%d,"byteStride":28,"target":34962}],"accessors":[{"bufferView":0,"byteOffset":0,"componentType":5126,"count":%d,"type":"VEC3","min":[%f,%f,%f],"max":[%f,%f,%f]},{"bufferView":0,"byteOffset":12,"componentType":5126,"count":%d,"type":"VEC3"},{"bufferView":0,"byteOffset":24,"componentType":5121,"normalized":true,"count":%d,"type":"VEC4"}]})",bytes,bytes,nv,lo.x,lo.y,lo.z,hi.x,hi.y,hi.z,nv,nv);
 while(len%4) h[len++]=' ';
 U header[]={0x46546c67,2,U(28+len+bytes),U(len),0x4e4f534a},bh[]={U(bytes),0x004e4942};
 FILE *out=fopen(f,"wb");if(!out) abort();
 fwrite(header,4,5,out);fwrite(h,1,len,out);fwrite(bh,4,2,out);fwrite(vs,1,bytes,out);fclose(out);
 printf("%d triangles. %d bytes.\n",nv/3,bytes);
}
// Fractured tram deck. The brackets and cable conduits run down its outside edge.
void works(){
 auto edge=[](float x){return V{x,10.72f+.044f*x-(x>-3.8f?(x+3.8f)*.432f:0),-28.02f-(x+4.8f)*.174f};};
 for(int i=0;i<18;i++){
    float x=-21.f+i;
    V p=edge(x),q=edge(x+1.02f);
    link(p-up*.12f,q-up*.12f,.32f,.11f,0x776045);
    link(p+up*.31f,q+up*.31f,.11f,.17f,light);
    if(i%2==0){
      link(p-up*.84f-back*.23f,p-up*.45f+back*.52f,.11f,.12f,iron);
      link(p-up*.81f-back*.26f,p+up*.23f,.145f,.19f,deep);
    }
    for(int j=0;j<3;j++){
      V offset=back*(.13f+j*.115f)-up*.37f;
      link(p+offset,q+offset,.099f,.095f,j?0x71584e:0xa78e67);
    }
    for(int k=0;k<10;k++){
       V b=p+V{r(-.6f,.6f),.34f,r(-1.4f,-.14f)};
       float size=r(.11f,.44f);
       V t=up*size+right*.12f;
       quad(b-right*.06f,b+right*.06f,b+t+right*.01f,b+t,olive,r(.72f,1.88f),.35f);
    }
    if(x<-5 && i%4==1){
      V a=p-back*4.91f;
      link(a,a+up*3.86f,.105f,.109f,iron);
      link(a+up*3.11f,a+V{0,3.76f,2.51f},.055f,.059f,rust);
      link(a+up*3.81f,a+V{0,3.78f,2.81f},.096f,.113f,deep);
      if(x<-10)rope(a+V{0,3.8f,2.4f},edge(x+4)+V{0,3.8f,-2.51f},.21f,.021f);
    }
 }
 V top=edge(-4.8f);
 for(int j=0;j<9;j++){
   V a=edge(-7.1f+j*.25f);
   link(a-up*.51f,a+V{.22f,-1.31f,-.13f},.076f,.088f,iron);
 }
 rope(top+up*.27f,edge(-1)+up*.24f,2.33f,.065f);
 rope(top+up*.27f,edge(-1)+up*.12f,1.99f,.041f);
 for(int i=0;i<2;i++){
   V a=edge(-4.1f)+V{.27f*i,-.38f,.1f};
   V b=a+V{.11f+.2f*i,-3.1f,.4f};
   link(a,b,.066f,.076f,iron);
   link(b,b+V{.75f,-.28f,-.11f},.067f,.075f,rust);
 }
 // Pier maintenance ladder, utility boxes, collapsed barrier.
 V foot{-4.32f,0,-29.4f};
 for(int j=0;j<23;j++)link(foot+up*(.55f+.37f*j),foot+V{.6f,.55f+.37f*j,0},.044f,.076f,iron);
 for(int j=0;j<2;j++)box(foot+V{.6f*j,4.78f,0},.057f,8.81f,.068f,rust);
 for(int j=0;j<3;j++){
   V base=foot+V{-1.18f,.85f+j*2.33f,-.15f};
   box(base,.63f,.99f,.25f,old);
   for(int i=0;i<6;i++)box(base+V{0,.05f+i*.052f,.16f},.42f,.026f,.06f,deep);
 }
 for(int i=0;i<8;i++){
   V a{4.12f+1.43f*i,.52f+.638f*i,-26.19f};
   V b=a+V{-.13f,r(.39f,1.33f),r(.04f,.55f)};
   link(a,b,.079f,.08f,rust);
   if(i>1)link(b,b+V{1.41f,.65f,.0f},.068f,.078f,rust);
   if(i>1)ivy(a+up*.21f,r(.43f,2.7f),1.25f);
 }
}
const U gold=0xbd9254, bone=0xe1d5bc, bronze=0x655140, ash=0x363840;
V face(float t){return V{sinf(t),cosf(t),0};}
void arc(V org,float rad,float from,float to,float w,float d,U k,int n){
 for(int i=0;i<n;i++){
   V a=org+face(from+(to-from)*i/n)*rad,b=org+face(from+(to-from)*(i+1)/n)*rad;
   link(a,b,w,d,k);
 }
}
// An interrupted astrolabe held by the back of the colossus, in its local space.
void relic(){
 V halo{0,47,-3.71f};
 for(int j=0;j<24;j++){
   float a=j*pi/12.f;
   V u=face(a),v=face(a+pi*.5f);
   if(j!=4 && j!=16 && j!=17){
     arc(halo,9.03f,a-.122f,a+.122f,.31f,.53f,bronze,2);
     arc(halo+back*.32f,9.08f,a-.116f,a+.116f,.092f,.14f,gold,2);
     if(j%3==0)arc(halo,9.61f,a-.25f,a+.25f,.14f,.19f,bone,3);
   }
   if(j%3==0 || j==7 || j==19){
     float h=j==0?15.8f:(j%6==0?13.1f:11.11f);
     V p=halo+u*8.1f,b=halo+u*9.61f,t=halo+u*h;
     for(int s=-1;s<2;s+=2){
       V l=b+v*(s*.63f);
       quad(p,l,t,b+back*.46f,s==1?bone:gold);
       link(l,t,.087f,.133f,bronze);
     }
   }else link(halo+u*7.5f,halo+u*9.49f,.13f,.18f,bronze);
 }
 V c{0,37,5.96f};
 for(int j=0;j<18;j++){
    float a=j*pi/9.f;
    arc(c,2.25f,a-.149f,a+.149f,.32f,.58f,j%3?bronze:gold,2);
    if(j%3==0)link(c+face(a)*2.23f,c+face(a)*3.49f-back*.68f,.22f,.29f,bronze);
 }
 arc(c+back*.21f,1.52f,0,pi*2,.124f,.105f,0xffc06a,24);
 for(int s=-1;s<2;s+=2){
   for(int j=0;j<7;j++){
     V p{s*(6.61f+j*3.48f),44.5f,-3.1f};
     V q=p+V{s*1.78f,1.74f,-.32f},z=p+V{s*3.48f,0,0};
     link(p,q,.31f,.31f,bronze);link(q,z,.27f,.32f,ash);
     link(q,q+right*(3.48f*s),.14f,.29f,bronze);
     if(j%2)ivy(p+back*1.74f,r(2.9f,6.2f),1.8f);
   }
   for(int j=0;j<3;j++){
      V a{s*(7.f+j*2.28f),40.15f+j*.37f,.63f};
      V b{s*(19.f+j*3.62f),42.6f,-1.91f};
      rope(a,b,r(4.4f,9.f),.11f+j*.04f);
      rope(b,V{5.f*s,29.41f,2},r(3.7f,11.1f),.14f);
   }
   for(int j=0;j<7;j++){
      V a{s*(1.47f+j*.29f),34-j*1.01f,4.72f};
      V b{s*4.95f,35.15f-j*.65f,2.55f};
      link(a,b,.69f,.32f,j%2?gold:bronze);
      link(b,b-back*2.93f,.69f,.42f,bronze);
   }
 }
 for(int j=0;j<20;j++){
   V u=polar(j*.314159f),v=polar(j*.314159f+.14f);
   V a=u*5.24f+up*29.f,b=v*5.24f+up*29.f;
   V x=u*5.87f+up*r(13.7f,23.f);
   quad(x,x+(b-a)*.65f,b,a,j%4?bone:bronze,.94f,.49f);
 }
}
int main(){
 street();skyline();works();save("Aerolith.glb");
 nv=0;lo={1e5,1e5,1e5};hi={-1e5,-1e5,-1e5};
 relic();save("Reliquary.glb");
 return 0;
}
