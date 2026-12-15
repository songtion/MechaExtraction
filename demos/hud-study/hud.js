// 1600 × 900 is the game's design viewport. Percentages use one shared raid snapshot.
const $=s=>document.querySelector(s);
const shot=$('#shot'), hud=$('#hud'), back=$('#backdrop');
const skins=[
 ['#ffb440','01   전술 지휘  ·  탈출 마감과 탄창을 먼저 읽고, 하단에서 장비 여섯 칸을 확인합니다.'],
 ['#77ffdd','02   기체 계기  ·  방위와 이동 속도, 기체 상태를 조종석 계기처럼 표시합니다.'],
 ['#c4b4ff','03   파일럿 링크  ·  초상화 옆에서 내구도를 확인하고 오른쪽 원형 슬롯으로 기술을 구분합니다.'],
 ['#e3fa9d','04   경량 정찰  ·  가장 가까운 탈출구만 표시하고 전투 시야를 넓게 남깁니다.'],
 ['#97ebdc','P 메뉴　·　C 수색　·　↑ ↓ 장면 전환']
];
const items=['burst','blade','array','shield','pulse','repair','cell','drive'];
const keys=['LMB','F','E','Q','G','T'];
const labels=['연사','펄스 블레이드','4연장','펄스 방패','어설트 펄스','수리 키트','에너지 셀','데이터 드라이브'];
const stages=['district','focus','pad'];
const white='#f8f9f5', soft='#c6cdd0', ink='#11151a', coral='#ff634f', aqua='#8df6e1',amber='#ffb440';
const consoleSkin=4;
let skin=consoleSkin,state=0,accent,warn,extract,ap,en,sh,ammo,timer,cd,count,health,exits;
const r=(x,y,w,h,c,o=1,rx=0)=>`<rect x="${x}" y="${y}" width="${w}" height="${h}" rx="${rx}" fill="${c}" opacity="${o}"/>`;
const line=(x,y,u,v,c=white,d=1,o=1)=>`<path d="M${x},${y}L${u},${v}" stroke="${c}" stroke-width="${d}" opacity="${o}"/>`;
const path=(d,c='none',s='none',w=1,o=1)=>`<path d="${d}" fill="${c}" stroke="${s}" stroke-width="${w}" opacity="${o}"/>`;
const circ=(x,y,r,c='none',s='none',w=1,o=1)=>`<circle cx="${x}" cy="${y}" r="${r}" fill="${c}" stroke="${s}" stroke-width="${w}" opacity="${o}"/>`;
const g=(x,y,svg,attr='')=>`<g transform="translate(${x} ${y})" ${attr}>${svg}</g>`;
const txt=(x,y,t,size=16,c=white,b=600,a='start',space=0,attr='')=>`<text x="${x}" y="${y}" fill="${c}" font-weight="${b}" font-size="${size}" text-anchor="${a}" letter-spacing="${space}" ${attr}>${t}</text>`;
const mid=(x,y,t,size,c,b=600,sp=0)=>txt(x,y,t,size,c,b,'middle',sp);
const end=(x,y,t,size,c,b=600,sp=0)=>txt(x,y,t,size,c,b,'end',sp);
const times=(n,f)=>Array.from({length:n},(_,i)=>f(i)).join('');
const rot=(a,x,y,s)=>`<g transform="rotate(${a} ${x} ${y})">${s}</g>`;
const ic=(i,x,y,s,opacity=1)=>`<image class="item" x="${x-s/2}" y="${y-s/2}" width="${s}" height="${s}" opacity="${opacity}" href="assets/items/${items[i]}.png"/>`;
function arc(x,y,r,f,t,c,d=1,o=1){
 const p=a=>[x+r*Math.cos(a*Math.PI/180),y+r*Math.sin(a*Math.PI/180)];
 return path('M'+p(f)+' A'+r+' '+r+' 0 '+(t-f>180?1:0)+' 1 '+p(t),'none',c,d,o);
}
function bar(x,y,w,h,p,c,n=1,gap=2,bg='#ffffff36'){
 const seg=(w+gap)/n;
 return times(n,i=>r(x+seg*i,y,seg-gap,h,bg)+r(x+seg*i,y,(seg-gap)*Math.min(1,Math.max(0,p*n-i)),h,c));
}
function kbd(x,y,t,w=24,fill=white,col=ink,h=19){
 return g(x,y,r(0,0,w,h,fill,1,2)+mid(w/2,h*.76,t,t.length>1?12:14,col,750));
}
const glyphs={
 bag:'M5 8L7 5H17L19 8V21H5ZM9 5V3H15V5M8 18V13H16V18M10 9H14M2 12V18M22 12V18',
 pad:'M3 5L12 1L21 5V15L12 22L3 15ZM12 16V7M7 12L12 7L17 12',
 clock:'M12 6V12L16 14M12 2A10 10 0 1 1 11.99 2',
 map:'M2 5L9 2L15 5L22 2V19L15 22L9 19L2 22ZM9 2V19M15 5V22',
 danger:'M12 2L23 21H1ZM12 9V14M12 16V18',
 armor:'M12 2L21 5V14L12 22L3 14V5ZM12 5V18',
 pin:'M12 22L5 12A8 8 0 1 1 19 12ZM12 6A3 3 0 1 1 11.99 6',
 plus:'M12 2V22M2 12H22',
 bolt:'M14 1L4 14H11L9 23L20 10H13Z',
 cargo:'M12 1L22 6V18L12 23L2 18V6ZM2 6L12 11L22 6M12 11V23M7 3.5L17 8.5V13'
};
function glyph(k,x,y,size=21,c=white,sw=2){
 return g(x,y,`<g transform="scale(${size/24})">`+path(glyphs[k],'none',c,sw)+'</g>');
}
function portrait(x,y,w,h,skew){
 const clip=`M0 0H${w}L${w-skew} ${h}H0Z`;
 return g(x,y,`<clipPath id="face"><path d="${clip}"/></clipPath><image href="assets/pilot.png" width="${w}" height="${h}" preserveAspectRatio="xMidYMid slice" clip-path="url(#face)"/>`);
}
function defs(){
 const grad=(id,a,b,vertical=false)=>`<linearGradient id="${id}" x2="${vertical?0:1}" y2="${vertical?1:0}"><stop stop-color="${a}"/><stop offset="1" stop-color="${b}"/></linearGradient>`;
 return '<defs>'+grad('top','#060910ac','#070b0e00',true)+grad('base','#060b1000','#05090fd6',true)+grad('fade','#0b1016ec','#0b101600')+grad('rev','#0b101600','#0b1016ea')+grad('glass','#13191dec','#141a20b5')+grad('purple','#241e44f2','#271f47a6')+grad('ion','#8871ff','#c5bcff')+grad('mint','#28c6ba','#b3ffdc')+
 '<radialGradient id="stress" r="68%"><stop offset="53%" stop-color="#e2351900"/><stop offset="96%" stop-color="#a80a04ab"/></radialGradient></defs>'+
 (skin===consoleSkin ? r(0,0,1600,112,'url(#top)',.65)+r(0,651,1600,249,'url(#base)',.82) :
 r(0,0,1600,skin===3?121:168,'url(#top)')+r(0,653,1600,247,'url(#base)')+(warn?r(0,0,1600,900,'url(#stress)'):''));
}
function compass(y,w,col=white){
 const step=w/48;
 return g(800,y,times(49,i=>{
   let x=(i-24)*step,major=i%6===0,c=i===24?accent:col;
   let val=['30','NE','60','75','E','105','120','SE','150'][i/6];
   return g(x,0,line(0,0,0,major?9:i%3===0?6:3,c,major?1.7:1,.88)+(major?mid(0,-7,val,i===24?18:13,c,i===24?800:550):''),`opacity="${Math.min(1,.23+Math.min(i,48-i)*.13)}"`);
 })+path('M-5 17L0 10L5 17Z',accent)+(extract?'':path('M79 0h10l-5 7Z',accent)), 'class="dim"');
}
function aim(){
 const gap=warn?7:12;
 let ret='';
 if(skin===1){
   ret+=circ(0,0,36,'none',accent,1,.65)+circ(0,0,23,'none',accent,1,.38);
   ret+=times(4,i=>rot(i*90,0,0,arc(0,0,32,-26,26,accent,2.2)+line(24,0,41,0,accent,1.4)));
   ret+=arc(0,0,48,112,112+136*en,accent,3)+arc(0,0,48,-68,-68+136*ammo/30,amber,3);
 }else if(skin===2){
   ret+=times(4,i=>rot(90*i,0,0,path('M12 -4L18 0L12 4','none',white,2)))+arc(0,0,26,32,148,accent,3);
 }else{
   ret+=times(4,i=>rot(i*90,0,0,line(gap-1,0,gap+11,0,'#0c1014',3.6,.69)+line(gap,0,gap+10,0,white,2)));
   if(skin===0)ret+=arc(0,0,30,111,111+138*ammo/30,accent,2.5)+arc(0,0,30,-64,64,white,1.3,.8)+end(-38,5,ammo.toString().padStart(2,'0'),15,warn?coral:white);
 }
 ret+=circ(0,0,2.2,skin===1?accent:white,ink,.7);
 if(warn)ret+=path('M-28 -91L0 -84L28 -91L0 -101Z',coral)+
   r(-122,74,244,36,'#240b0af2')+r(-122,74,4,36,coral)+glyph('danger',-109,81,21,coral)+txt(-79,98,'AP 위험',17,white,780)+kbd(1,82,'T')+txt(33,98,'수리 키트',15);
 return g(800,450,ret,'class="dim"');
}
function locator(x,y){
 if(extract){
   let c=skin===1?aqua:accent;
   return g(800,152,r(-194,0,388,64,'#0c1117df')+r(-194,0,4,64,c)+glyph('pad',-178,11,25,c)+txt(-140,30,'캡슐 유도 중',20,white,750)+end(173,31,'28 / 45 s',22,c,700)+bar(-172,45,344,6,28/45,c,15)+mid(0,89,'패드 안에 머무르세요',16,white),'class="dim"');
 }
 return g(x,y,rot(45,0,0,r(-17,-17,34,34,ink,.85)+path('M-17 6V-17H6 M17 -6V17H-6','none',accent,2.4))+
   glyph('pad',-11,-12,23,accent,2.2)+path('M-5 29H5L0 34Z',accent)+
   r(24,-13,79,25,'#12161ae0')+txt(32,6,'A',16,accent,800)+end(96,6,'138 m',15,white)+line(0,40,0,70,white,1,.55)+circ(0,71,2,white),'class="dim"');
}
function pickup(x,y,compact=false){
 if(state!==0)return '';
 return g(x,y,[6,7].slice(0,compact?1:2).map((id,i)=>g(0,i*42,
  r(0,0,206,38,'url(#rev)')+r(204,0,2,38,i?accent:aqua)+ic(id,39,19,36)+txt(65,25,i?'데이터 드라이브':'에너지 셀',15,white,600)+end(192,25,i?'+1':'+2',16,i?accent:aqua,700)
 )).join(''),'class="dim"');
}
function cargo(x,y){
 return g(x,y,glyph('bag',0,0,22)+txt(29,18,'12 / 20',18)+kbd(99,1,'TAB',36)+line(148,3,148,19,white,1,.4)+glyph('cargo',161,2,18,soft)+txt(187,18,'57.2 / 60',16,soft),'class="dim"');
}
function hazard(x,y,col){
 return g(x,y,glyph('danger',0,0,17,col)+txt(24,14,'위협 02',14,col,700)+line(88,2,88,15,white,1,.4)+txt(100,14,'다음 추적대',14,soft)+txt(182,14,extract?'02:15':'02:48',16,white),'class="dim"');
}
function routeList(x,y,col,style=0){
 return g(x,y,r(0,0,296,30,style===2?'url(#purple)':'url(#glass)')+glyph('pad',9,5,19,col)+txt(36,21,'탈출 지점',15,white,750)+txt(150,20,'거리',12,soft)+txt(215,20,'호출 마감',12,soft)+kbd(266,6,'M',21,'#d8dce0',ink,18)+
 exits.map(([name,d,t],i)=>{
   const fg=i?white:col;
   return g(0,32+i*33,r(0,0,296,32,i?'#0c111895':'#090e13dd')+r(0,0,3,32,fg,i?.28:1)+mid(17,22,'ABC'[i],16,fg,800)+txt(36,22,name,15,fg,i?550:750)+end(186,22,d+' m',15,white)+end(280,22,t,17,fg,680));
 }).join(''));
}
function stripes(x,y,col,n=4){
 return g(x,y,times(n,i=>path('M'+(i*8)+' 0h5l-5 10h-5Z',col,'none',0,1-i*.14)));
}

// 01 — compact plates, diagonal cut-ins and high-contrast key tabs
function tactical(){
 const top=g(34,31,
  path('M0 0H308L292 58H0Z','url(#glass)')+
  path('M0 0H54L39 58H0Z',accent)+
  path('M7 16h10l7 12l7-12h11L24 46ZM18 13h12l-6 10Z',ink)+
  txt(60,42,timer,38,white,780,'start',-1)+line(165,12,165,46,soft,1,.4)+
  txt(181,21,'DISTRICT   /   00',11,accent,680,'start',1.2)+txt(180,43,extract?'아크 타워 앞':'외곽 골목 시가지',15,white,680)+
  r(0,61,299,29,'url(#fade)')+hazard(11,66,accent));
 const pilot=g(35,754,
  path('M0 0H423L406 111H0Z','url(#glass)')+
  portrait(0,0,144,111,19)+path('M144 0h5l-19 111h-5Z',accent)+
  path('M0 90H116L107 111H0Z',ink)+txt(9,105,'01   /   LYNX',14,white,750,'start',1.4)+
  txt(160,34,'AP',17,health,800)+txt(193,35,ap,35,white,780)+txt(278,34,'/ 3850',15,soft)+
  glyph('armor',343,15,19,aqua)+end(400,32,sh,18,aqua,700)+
  bar(156,45,242,5,sh/450,aqua,6)+bar(156,54,242,12,ap/3850,health,10,2)+
  txt(155,90,'EN',15,white,800)+bar(186,80,162,7,en,accent,1)+end(397,90,Math.round(en*100)+'%',16,accent)+
  r(155,100,235,3,white,.13)+r(155,100,warn?197:47,3,warn?coral:'#ffe0a0'));
 const rack=g(1060,781,
   times(6,i=>{
     const x=[0,105,183,261,354,432][i],w=i?74:101,c=i?white:accent;
     return g(x,0,
       path(`M12 0H${w}V82H0V12Z`,i?'#13181ce8':'#433318eb')+
       path(`M0 18V12L12 0H${w}`,'none',c,i?1:2,i?.46:1)+
       r(0,79,w,3,c,i?.48:1)+ic(i,w/2,37,i?59:81,cd[i]?.38:1)+
       (cd[i]?mid(w/2,47,cd[i],26,white,750):'')+
       kbd(0,61,keys[i],i?23:40,c,ink,18)+
       (i>=4?end(w-6,75,count[i],16):''));
   })+line(346,1,346,80,white,1,.31));
 const ammoInfo=g(1268,702,r(0,0,298,68,'url(#rev)')+stripes(38,11,accent)+txt(74,23,'RF 돌격 라이플',16,white,700)+
  kbd(74,33,'R',21,white)+txt(103,49,'장전',14,soft)+
  end(243,52,String(ammo).padStart(2,'0'),52,warn?coral:white,800,-2)+end(287,50,'/ 30',20,soft,550)+
  bar(35,60,252,4,ammo/30,accent,30,1.7));
 return top+compass(55,484)+routeList(1270,32,accent)+pilot+
   g(36,712,r(0,-5,339,32,'url(#fade)')+cargo(6,0))+rack+ammoInfo+pickup(1360,579)+
   g(799,843,line(-111,-4,-49,-4,white,1,.5)+line(49,-4,111,-4,white,1,.5)+mid(0,0,'20   km/h',15,white,600,1.4),'class="dim"')+
   aim()+locator(1005,337);
}
// 02 — instruments, concentric distance rings and corner-mounted equipment monitor
function cockpit(){
 const c=accent;
 const scope=g(1444,142,
   circ(0,0,101,'#031619c4',c,1.2)+circ(0,0,92,'none',c,.7,.6)+
   circ(0,0,61,'none',c,.8,.42)+circ(0,0,30,'none',c,.7,.45)+
   times(36,i=>rot(i*10,0,0,line(0,-92,0,i%3?-87:-81,c,i%3?1:2,.72)))+
   path('M-92 0H92M0-92V92M-62-62L0 0L62-62','none',c,1,.32)+
   path('M0 0L-53-73A90 90 0 0 1 53-73Z',c,'none',1,.099)+
   path('M0-12L8 8L0 5L-8 8Z',white)+mid(0,-107,'E',15,c)+end(-107,5,'N',15,c)+txt(107,5,'S',15,c)+
   [[16,-39],[-53,40],[73,46]].map(([x,y],i)=>extract&&!i?'':g(x,y,rot(45,0,0,r(-8,-8,16,16,i?c:amber))+mid(0,5,'ABC'[i],12,ink,850))).join('')+
   arc(0,0,105,-67,22,c,2.5)+arc(0,0,105,113,202,c,2.5)+
   r(-44,84,88,21,'#061718')+mid(0,99,'300 M',14,c,650,2),'class="dim"');
 const left=g(39,34,
  path('M0 0H296L279 17H194L184 27H0Z',c)+txt(12,19,'EXTRACTION   /   00',16,ink,800,'start',2)+
  glyph('clock',2,43,29,c)+txt(43,76,timer,49,white,650,'start',1)+
  txt(188,57,'RAID  TIME',12,c,600,'start',1.4)+txt(187,78,extract?'아크 타워 앞':'외곽 골목 시가지',15,white,670)+hazard(1,100,amber),'class="dim"');
 const rail=g(34,704,path('M0 0H296L320 24H411V158H0Z','#071315c9')+
   path('M0 44V0H296L320 24H404M395 158H0V133','none',c,1.5)+
   txt(17,25,'FRAME   /   01',15,c,600,'start',2)+stripes(247,13,c)+
   txt(15,81,'AP',22,health)+txt(60,82,ap,57,health,730,'start',1)+
   txt(225,52,'SHIELD',13,c,600,'start',1.7)+end(385,53,sh+' / 450',19)+bar(226,65,159,8,sh/450,c,9)+
   bar(17,93,368,14,ap/3850,health,25,3)+txt(17,138,'EN',16,c)+bar(53,126,270,11,en,c,1)+end(384,140,Math.round(en*100)+'%',20,c));
 const rack=g(1189,699,path('M0 30H90L117 3H375V164H0Z','#051113dc')+path('M0 66V30H90L117 3H375V161H18','none',c,1.3)+
   txt(129,24,'MODULES',15,c,650,'start',2)+end(365,23,'06   /   ONLINE',14,c,550,1)+
   times(6,i=>g(8+(i%3)*121,37+Math.floor(i/3)*61,
    r(0,0,117,58,'#a8ffe9',i?.07:.16)+ic(i,30,29,51,cd[i]?.33:1)+kbd(61,6,keys[i],i?22:36,i?c:amber,ink,17)+
    txt(61,48,cd[i]||[ammo+'/30','RDY','RDY','RDY',count[4],count[5]][i],i?16:18,!i||cd[i]?amber:white,700))));
 const dial=g(800,450,
   times(2,i=>g((i?1:-1)*(warn?136:174),0,
    times(21,j=>line(0,j*9-90,(i?1:-1)*(j%5?6:14),j*9-90,c,1.2,j===10?.95:.65))+
    path(i?'M-14 0L-6 -5V5Z':'M14 0L6 -5V5Z',c)+
    mid(0,-109,i?'EN %':'KM/H',13,c,600,1)+
    g(i?-44:44,0,r(-25,-14,50,28,'#04211ce0')+mid(0,7,i?Math.round(en*100):'20',21,c))))+
   times(2,i=>rot(i*180,0,0,path('M-110 -48H-76V-42M76-42V-48H110M-119 -95H-86V-90M86-90V-95H119','none',c,1.1,.64)))+
   mid(0,85,'RF  /  '+String(ammo).padStart(2,'0')+'   •   30',15,white,650,1.7),'class="dim"');
 return left+scope+compass(57,558,c)+
  g(1304,262,exits.map(([name,d,t],i)=>g(0,i*27,r(0,0,255,25,'url(#rev)')+txt(4,18,'ABC'[i],16,i?c:amber)+txt(25,18,name,14,white)+end(174,18,d+' m',14)+end(247,18,t,15,i?c:amber))).join(''),'class="dim"')+
  dial+aim()+locator(1033,310)+rail+rack+cargo(41,666)+pickup(1351,590,true)+
  g(800,844,path('M-279 -25H-217L-194 0H194L217-25H279','none',c,1.4,.75)+
    mid(0,-15,'STABILITY',12,c,550,3)+bar(-175,-4,350,6,warn?.84:.19,warn?coral:amber,32,4),'class="dim"');
}

// 03 — operator cut-in and orbital action cluster
function link(){
 const lime='#dcff78';
 const p=g(32,33,
   path('M0 0H474L447 60H203L179 103H0Z','url(#purple)')+
   path('M0 0H211L159 112H0Z',accent)+portrait(0,0,204,109,51)+
   path('M0 85H137L122 109H0Z','#191833ed')+txt(12,103,'LYNX',18,white,800,'start',2.5)+
   txt(222,26,'AP',16,health,750)+txt(255,27,ap,28,white,800)+end(448,26,'/ 3850',17,soft,550)+
   bar(218,34,219,10,ap/3850,warn?coral:lime)+bar(215,48,219,5,sh/450,aqua,5)+
   path('M205 64H433L422 86H193Z','#111224cd')+txt(211,81,'EN',14,accent)+bar(241,72,127,6,en,'url(#ion)',5)+end(416,81,Math.round(en*100)+'%',14,white)+
   glyph('armor',188,92,17,aqua)+txt(211,106,sh+' / 450',15,aqua)+
   g(322,101,path('M0 0H99','none',white,3,.32)+line(0,0,warn?81:19,0,amber,3)),'class="dim"');
 const t=g(1263,33,
  path('M19 0H304V66H0Z','url(#purple)')+path('M302 0H309V66H302Z',accent)+
  txt(31,25,extract?'아크 타워 앞':'외곽 골목 시가지',17,white,700)+txt(31,48,'RAID   /   00',13,accent,650,'start',2)+
  end(285,50,timer,47,white,790,-1)+hazard(42,80,lime));
 const cluster=g(1427,733,
   arc(0,0,117,116,318,accent,1,.5)+arc(0,0,123,170,260,white,1,.5)+
   [[0,0,65],[92,74,41],[-106,85,37],[-150,-4,37],[-113,-104,44],[-10,-135,36]].map(([x,y,radius],i)=>{
     const key=i?24:39,stroke=i===4?lime:i?accent:white;
     return g(x,y,circ(0,0,radius,'#1b1934df',stroke,i?1.3:2)+
       circ(0,0,radius-6,i?'#8d87ed25':'#8180db60')+
       arc(0,0,radius+4,120,120+(i===0?ammo/30:cd[i]?.46:.92)*305,i===0?lime:stroke,i?2.4:4)+
       ic(i,0,-2,radius*1.58,cd[i]?.3:1)+
       (cd[i]?mid(0,7,cd[i],23):'')+kbd(-key/2,radius-15,keys[i],key,stroke,'#181828')+
       (i>=4?g(radius*.68,radius*.48,circ(0,0,13,'#201d36')+mid(0,6,count[i],15,white)):''));
   }).join('')+
   g(-335,-42,end(78,23,ammo.toString().padStart(2,'0'),54,warn?coral:white,800,-2)+txt(84,17,'/30',20,soft)+
   end(112,50,'RF 돌격 라이플',15,white,650)+bar(0,64,111,4,ammo/30,lime,10)),'class="dim"');
 return p+t+cluster+compass(56,391)+routeList(1271,155,accent,2)+pickup(1359,421)+
   g(35,801,path('M0 0H301L279 66H0Z','url(#purple)')+path('M0 0H5V66H0Z',accent)+
    glyph('map',17,10,18,lime)+txt(43,25,'폐허 빌딩숲',15)+kbd(236,8,'M',24,accent)+cargo(14,35))+
   g(800,849,mid(0,-17,'20 km/h',14)+bar(-111,-5,222,5,en,'url(#ion)',2,8)+rot(45,0,-3,r(-4,-7,8,8,white)),'class="dim"')+
   aim()+locator(973,326);
}
// 04 — text on shaded edges, selected route only
function recon(){
 const c=accent;
 const top=g(49,44,
   glyph('clock',0,1,24,c)+txt(35,27,timer,34,white,680)+line(140,0,140,28,white,1,.6)+
   txt(156,22,extract?'아크 타워 앞':'외곽 골목 시가지',18,white)+hazard(0,50,c),'class="dim"');
 const route=g(1552,43,
   end(0,14,extract?'유도 중':'가까운 탈출 지점',14,c,650,1)+end(0,49,'타워 앞 교차로',25,white,700)+
   end(0,76,extract?'4 m    /    28 s':'138 m    /    마감  00:48',17,white)+
   kbd(-23,92,'M')+end(-34,107,'다른 지점  2',14,soft),'class="dim"');
 const info=g(49,757,
   txt(0,42,'AP',17,health,700)+txt(37,43,ap,47,health,710,'start',-1)+glyph('armor',202,23,22,aqua)+end(285,42,sh,24,aqua,670)+
   bar(0,59,285,7,ap/3850,health,1)+bar(0,53,285,3,sh/450,aqua,5)+
   txt(0,93,'EN',15,c)+bar(34,84,195,4,en,c,1)+end(285,95,Math.round(en*100)+'%',19,c)+
   g(0,-19,cargo(0,0)),'class="dim"');
 const rack=g(1220,751,
  end(239,34,'RF 돌격 라이플',17,white,650)+end(305,35,ammo.toString().padStart(2,'0'),44,warn?coral:white,760,-1)+end(343,33,'/30',18,soft)+
  line(0,49,341,49,white,1,.5)+line(0,49,341*ammo/30,49,c,3)+
  times(6,i=>g(29+i*57,78,ic(i,0,0,47,cd[i]?.28:1)+
     (cd[i]?mid(0,7,cd[i],20,white):'')+
     mid(0,38,keys[i]+(i>=4?' ×'+count[i]:'') ,14,i?white:c,670))),'class="dim"');
 return top+compass(57,433)+route+info+rack+pickup(1345,659,true)+aim()+locator(1010,340);
}
// 05 — single-stroke figures on a fixed pitch keep the readouts stable during changes.
const figures=[
 'M3 1H9L11 3V15L9 17H3L1 15V3Z',
 'M3 4L6 1H7V17',
 'M1 3L3 1H9L11 3V7L9 9H3L1 11V17H11',
 'M1 1H9L11 3V7L9 9H4M9 9L11 11V15L9 17H1',
 'M9 17V1H8L1 10V12H11',
 'M11 1H1V9H9L11 11V15L9 17H1',
 'M10 1H4L1 4V15L3 17H9L11 15V11L9 9H1',
 'M1 1H11V4L5 14V17',
 'M3 9L1 7V3L3 1H9L11 3V7L9 9H3L1 11V15L3 17H9L11 15V11L9 9',
 'M2 17H8L11 14V3L9 1H3L1 3V7L3 9H11'
];
function digits(x,y,value,h,color,weight=2.12){
 let pos=0;
 const segments=[...String(value)].map(n=>{
   const mark=n===':'?r(1,4,2.4,2.4,color)+r(1,12,2.4,2.4,color):
     n==='.'?r(1,14.6,2.5,2.5,color):path(figures[n],'none',color,weight);
   const out=g(pos,0,mark);
   pos+=n===':'||n==='.'?7:16;
   return out;
 }).join('');
 return g(x,y,'<g class="readout" transform="scale('+h/18+')">'+segments+'</g>');
}
// Filled 32-unit silhouettes remain legible when reduced to a controller prompt.
const marks={
 wings:'M0 2L10 7L16 21L22 7L32 2L21 24L16 29L11 24ZM3 12L10 25L5 22ZM29 12L22 25L27 22Z',
 shield:'M16 1L29 6L27 20L16 31L5 20L3 6ZM16 5L7 9L9 18L16 25L23 18L25 9ZM16 8L21 11L16 21L11 11Z',
 blade:'M31 1L27 12L15 22L11 18L21 6ZM6 14L18 26L16 28L11 24L5 31L1 27L8 21L4 16ZM15 17L24 8L20 14Z',
 burst:'M1 22L10 12L29 4L23 12L10 19ZM5 27L15 18L31 12L26 19L15 23ZM15 29L24 23L30 22L25 27Z',
 array:'M2 5L5 2H27L30 5V27L27 30H5L2 27ZM6 6V14H14V6ZM18 6V14H26V6ZM6 18V26H14V18ZM18 18V26H26V18Z',
 repair:'M12 2H20V11H30V20H20V30H12V20H2V11H12Z',
 pulse:'M16 1L20 11L30 16L20 20L16 31L12 20L2 16L12 11ZM16 12L12 16L16 20L20 16ZM4 3H13L10 6H7V10L4 13ZM28 29H19L22 26H25V22L28 19Z',
 bag:'M10 2H22V6H26L30 11V28L28 30H4L2 28V11L6 6H10ZM13 5V8H19V5ZM6 13V16H26V13ZM8 20V26H24V20Z',
 frame:'M2 4H11L16 10L21 4H30L26 23L16 30L6 23ZM16 12L10 16V21L16 25L22 21V16Z',
 lock:'M8 13V8L12 3H20L24 8V13H28V29H4V13ZM12 13H20V9L18 7H14L12 9ZM14 17V24H18V17Z',
 store:'M2 4H30V11L26 15L21 12L16 15L11 12L6 15L2 11ZM5 16L9 18V25H23V18L27 16V29H5Z',
 team:'M16 2L22 5V12L16 15L10 12V5ZM7 28V21L11 17H21L25 21V28ZM1 9H7V15H1ZM25 9H31V15H25ZM0 18H6L4 22V26H0ZM32 18H26L28 22V26H32Z',
 route:'M16 1L30 29L16 22L2 29ZM16 10L10 22L16 19L22 22Z',
 vault:'M2 5H30V12H2ZM4 14H28V28H4ZM11 17V20H21V17Z',
 map:'M1 7L11 3L21 7L31 3V25L21 29L11 25L1 29ZM10 7L5 9V24L10 22ZM22 10V25L27 23V8Z',
 check:'M1 16L6 11L13 18L26 5L31 10L13 28Z',
 exit:'M1 4H16V8H5V24H16V28H1ZM10 14H23L18 9L21 6L31 16L21 26L18 23L23 18H10Z'
};
function emblem(name,x,y,size,fill=white){
 return g(x,y,`<g transform="scale(${size/32})" fill-rule="evenodd">${path(marks[name],fill)}</g>`);
}
function consoleHud(){
 const w='#f5f7f2', ice='#8cf9e5', red='#ff796c', gold='#ffd190', dim='#bcc7c6';
 const hudData=ui.readings();
 const critical=hudData.ap<hudData.maxAP*.25;
 const hp=critical?red:w;
 const unit=(x,y,body)=>g(x,y,body,'class="instrument"');
 const key=(x,y,label)=>mid(x,y,label,14,dim,600);
 const info=unit(54,48,emblem('wings',0,1,32,ice)+digits(48,6,timer,21,w)+
   line(150,3,150,30,dim,1,.7)+glyph('danger',166,6,19,gold)+txt(193,22,'02',18,gold)+
   txt(239,22,'다음 추적대',14,dim)+digits(321,9,extract?'02:15':'02:48',14,w));
 const compass=unit(800,53,times(35,i=>{
    const x=(i-17)*9;
    return i===17?path('M-4 0H4L0 6Z',ice)+mid(0,-7,'E',15,ice):
      line(x,2,x,(i-17)%6===0?-5:-1,w,1.3,1-Math.abs(17-i)*.05);
 }));
 const cargo=unit(1544,52,emblem('bag',-99,0,21,w)+end(-38,18,hudData.cells,21,w)+end(0,18,'/ '+hudData.capacity,15,dim)+
   (hudData.weight>60?end(0,44,'과적',16,red):''));
 const way=ui.destination();
 const destination=extract?unit(800,127,
   mid(0,-16,way.id+'　탈출 패드 방어',17,w,650,2)+bar(-135,0,270,5,28/45,ice,15,3)+
   digits(-23,21,'17',19,ice)+txt(14,40,'s',15,ice)
 ):unit(1017,321,
   path('M-19 -7L0 3L19-7L8 8L0 13L-8 8Z',ice)+
   path('M-11 12L0 18L11 12L0 24Z',ice,'none',0,.74)+
   mid(0,-9,way.id,16,w,700)+txt(31,6,way.name,16,w,650)+
   txt(31,30,way.d+' m',17,ice)+line(92,18,92,30,w,1,.65)+txt(103,30,way.t,16,way.t==='00:48'?gold:w));
 const sight=unit(800,450,
   path('M-28 -6L-17 0H-9M28-6L17 0H9','none',w,2.15)+
   path('M-9 13L0 18L9 13','none',ice,2)+circ(0,0,2.2,w,ink,.9)+
   (critical?path('M-32-69L0-81L32-69L0-75Z',red)+
    g(0,88,emblem('repair',-94,-14,17,red)+mid(9,1,hudData.kits?'내구도 위험    [T] 수리':'내구도 위험    키트 없음',16,w,680)+line(-98,12,98,12,red,2)):'' ));
 // Two swept housings echo the thrusters, leaving the ground below the player clear.
 const supplies=(x,name,k,n)=>g(x,0,emblem(name,0,-16,20,w)+key(38,0,k)+
   times(3,i=>path('M'+(55+10*i)+' -10h7l-4 10h-7Z',i<n?ice:'#89929180'))+txt(92,0,n,16,w));
 const left=unit(52,749,
   path('M0 1L14 10L38 68L23 60ZM19 6L29 12L45 49L36 44Z',ice)+
   path('M0 19L23 68L12 61Z',gold)+
   txt(60,16,'AP',17,hp)+digits(96,-9,hudData.ap,28,hp,2.45)+
   glyph('armor',255,-2,20,ice)+digits(284,0,String(sh).padStart(3,'0'),17,ice)+
   g(56,29,bar(0,0,278,3,sh/450,ice,1)+bar(4,7,274,8,hudData.ap/hudData.maxAP,hp,10,2))+
   txt(70,68,'EN',14,ice)+bar(101,60,187,5,en,warn?gold:ice,1)+end(336,69,Math.round(en*100)+'%',16,ice)+
   g(74,99,supplies(0,'repair','T',hudData.kits)+line(127,-15,127,1,dim,1,.45)+supplies(150,'pulse','G',count[4])));
 const action=(x,y,i)=>g(x,y,
   path('M0 0H84L73 39H-11Z','#0a161bc2','none')+
   key(10,25,keys[i])+emblem(items[i],31,3,32,cd[i]?'#b9b9b0':w)+
   (cd[i]?g(52,0,r(-6,19,36,20,'#141713ed')+mid(12,34,cd[i],15,gold,750)):'')+
   bar(-11,40,84,3,cd[i]?1-Number(cd[i])/(i===2?4.5:6):1,cd[i]?gold:ice));
 const right=unit(1280,746,
   txt(-29,21,'20',20,w)+txt(1,21,'km/h',13,dim)+
   emblem('burst',92,-9,41,w)+digits(150,-6,String(ammo).padStart(2,'0'),32,warn?gold:w,2.4)+
   line(209,27,220,-3,dim,1.6)+digits(229,7,'30',18,dim)+
   bar(99,35,163,4,ammo/30,warn?gold:ice,15,2)+
   action(4,55,1)+action(96,55,3)+action(188,55,2));
 return info+compass+cargo+destination+sight+left+right;
}
function show(s=skin,t=state){

 if(t!==state)ui.changeScene();
 skin=s;state=t;
 accent=skins[skin][0];warn=state===1;extract=state===2;
 health=warn?coral:white;
 [ap,sh,en,ammo,timer]=[[3180,360,.72,24,'12:48'],[742,0,.16,4,'12:48'],[2590,225,.54,19,'12:15']][state];
 cd=['','',warn?'1.8':'3.2',warn?'4.6':'','',''];
 count=['','','','',2,3];
 exits=[['타워 앞 교차로',extract?4:138,extract?'유도 중':'00:48'],['옥상가 입구',216,extract?'06:15':'06:48'],['지하 수문',284,extract?'11:15':'11:48']];
 document.body.style.setProperty('--accent',accent);
 back.src='assets/'+stages[t]+'.png';
 document.body.classList.toggle('console',s===consoleSkin);
 $('#skin').value=String(s);
 hud.innerHTML=defs()+[tactical,cockpit,link,recon,consoleHud][s]();
 $('#caption').textContent=skins[s][1];

 for(const el of document.querySelectorAll('[data-state]'))el.setAttribute('aria-pressed',+el.dataset.state===state);
}
function visible(){
 const hidden=shot.classList.toggle('off');
 $('#hide').innerHTML='<span>H</span> HUD '+(hidden?'보이기':'숨기기');
}
$('#skin').onchange=e=>{show(Number(e.target.value));e.target.blur()};
for(const b of document.querySelectorAll('[data-state]'))b.onclick=()=>show(skin,+b.dataset.state);
$('#hide').onclick=visible;
$('#routes').onclick=()=>ui.open('map');
$('#bag').onclick=()=>ui.open('bag');
$('#full').onclick=()=>document.fullscreenElement?document.exitFullscreen():shot.requestFullscreen();
const kit=$('#kit');
let selected=0;
function inspect(i){
 selected=(i+items.length)%items.length;
 const n=selected;
 const slot=['오른손','왼손','오른쪽 어깨','왼쪽 어깨','확장 기능','소모품','강화 재료','귀중품'][n];
 const status=[ammo+' / 30','준비',cd[2]+'초',cd[3]?cd[3]+'초':'준비',count[4]+'회 남음',...items.slice(5).map(t=>ui.amount(t)+'개')][n];
 $('#hero').src='assets/items/'+items[n]+'.png';
 $('#hero').alt=labels[n];
 const row=(key,value)=>'<p>'+key+'<b>'+value+'</b></p>';
 $('#details').innerHTML='<small>0'+(n+1)+'　 /　 '+items[n].toUpperCase()+'</small><h1>'+labels[n]+'</h1>'+
  row('분류',slot)+row(n<6?'입력':'가방 크기',n<6?keys[n]:n===6?'1 × 2':'1 × 1')+row(n<4?'상태':'수량',status);
 for(const el of $('#choice').children)el.setAttribute('aria-pressed',+el.dataset.item===n);
}
items.forEach((id,i)=>{
 const b=document.createElement('button');
 b.dataset.item=i;
 b.innerHTML='<img src="assets/items/'+id+'.png" alt="">'+labels[i];
 b.onclick=()=>inspect(i);
 $('#choice').appendChild(b);
});
$('#zoom').onclick=()=>{inspect(selected);kit.showModal()};
$('#close').onclick=()=>kit.close();
addEventListener('keydown',e=>{
 if(e.altKey||e.metaKey||e.ctrlKey)return;
 const key=e.key.toLowerCase();
 if(kit.open){
   if(key==='i')kit.close();
   if(/^[1-8]$/.test(key))inspect(Number(key)-1);
   if(key==='arrowright'||key==='arrowleft')inspect(selected+(key==='arrowright'?1:-1));
   return;
 }
 if(ui.keyboard(e,key))return;
 if(key==='i')$('#zoom').click();
 if(/^[1-5]$/.test(key))show(Number(key)-1);
 else if(key==='arrowright'||key==='arrowleft')show((skin+(key==='arrowright'?1:-1)+skins.length)%skins.length);
 else if(key==='arrowup'||key==='arrowdown'){e.preventDefault();show(skin,(state+(key==='arrowdown'?1:2))%3)}
 else if(key==='h')visible();
 else if(key==='f')$('#full').click();
});
