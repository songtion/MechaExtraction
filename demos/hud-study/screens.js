// This viewer owns a disposable inventory. It never reads a save or opens a network connection.
const ui=(()=>{
 const layer=$('#screen'),names={hangar:'정비대',stash:'창고',shop:'상점',team:'협동',deploy:'출격',raid:'레이드',bag:'가방',loot:'수색',map:'지도',result:'정산'};
 const sprites={hangar:'frame',stash:'vault',shop:'store',team:'team',deploy:'route',raid:'wings',bag:'bag',loot:'pulse',map:'map',result:'check'};
 const keycap=k=>'<kbd>'+k+'</kbd>';
 const icon=(id,size=24)=>'<svg width="'+size+'" height="'+size+'" viewBox="0 0 32 32" aria-hidden="true">'+emblem(id,0,0,32,'currentColor')+'</svg>';
 const img=(id,cl='')=>'<img class="'+cl+'" draggable="false" src="assets/items/'+id+'.png" alt="">';
 const num=n=>n.toLocaleString('en-US');
 const pad=n=>String(n).padStart(2,'0');
 const btn=(action,title,cl='',disabled=false)=>'<button type="button" data-act="'+action+'" class="'+cl+'" '+(disabled?'disabled':'')+'>'+title+'</button>';
 const go=(page,caption,cl='')=>btn('open:'+page,caption,cl);
 const stat=(name,val,cl='')=>'<div class="pair"><span>'+name+'</span><strong class="'+cl+'">'+val+'</strong></div>';
 const heading=(label,en,n='')=>'<div class="heading"><b>'+label+'</b><small>'+en+'</small><strong>'+n+'</strong></div>';
 const levelNames=['일반','고급','희귀','영웅','전설'];
 // Korean name, family, rarity, footprint, mass, sell price, stack cap, information.
 const data={
  lens:['센서 렌즈','강화 재료',1,1,1,.3,50,10,'머리 부품의 정밀 센서를 강화하는 광학 렌즈.'],
  sentinel:['센티넬 코어','강화 재료',2,2,2,1,150,5,'센티넬에서 회수한 동력 코어. 펄스 방패의 판매 해금에 사용한다.'],
  motor:['구동 모터','강화 재료',1,1,1,.8,45,10,'팔과 다리의 구동계를 강화하는 고출력 모터.'],
  circuit:['회로 기판','강화 재료',1,1,1,.3,35,10,'기체 부품을 강화할 때 쓰는 제어 기판.'],
  cell:['에너지 셀','강화 재료',2,1,2,1,120,5,'코어 고급 강화에 쓰는 고밀도 전력 저장 장치.'],
  gold:['구시대 금괴','귀중품',3,2,1,2,800,1,'적재 중량이 높다. 귀환 후 창고에서 크레딧으로 교환할 수 있다.'],
  drive:['데이터 드라이브','귀중품',2,1,1,.2,300,5,'폐허에서 찾은 기록 장치. 가볍고 판매 가치가 높다.'],
  repair:['수리 키트','소모품',1,1,2,1,80,3,'2.5초 동안 기체를 수리해 최대 AP의 50%를 회복한다.'],
  shield:['펄스 방패','어깨 장비',2,2,3,6,750,1,'기체 전면을 보호하는 단시간 펄스 장막 모듈.'],
  blade:['펄스 블레이드','손 장비',0,2,3,3,120,1,'왼손에 장착한 근접 모듈. 기본 장비는 귀환 실패 시에도 보존된다.'],
  array:['4연장','어깨 장비',0,2,3,4,120,1,'오른쪽 어깨에 장착한 기본 장비.'],
  burst:['RF 연사','손 장비',0,2,3,3,120,1,'오른손에 장착한 기본 장비.'],
  pulse:['어설트 펄스','확장 장치',0,2,1,0,120,1,'주변으로 충격파를 방출하는 확장 장치. 출격당 3회 사용한다.'],
  frame:['기본 코어','코어',0,3,3,8,120,1,'균형 잡힌 전력 용량과 적재 공간을 갖춘 표준형 코어.'],
  light:['경량 고회복 코어','코어',2,3,3,6,650,1,'가방이 한 줄 작아지는 대신 EN 회복 속도와 기동성이 높아진다.'],
  heavy:['대용량 코어','코어',2,3,3,18,750,1,'내구도와 EN 용량, 가방 크기를 늘린다. 적재 한계에 주의한다.']
 };
 const size={bag:[5,4],safe:[2,2],stash:[10,14],loot:[4,4]};
 const areas={bag:'가방',safe:'안전 주머니',stash:'창고',loot:'보급 상자'};
 const maps=['폐허 빌딩숲','녹해 연구단지','심층 주조창','운해 기함'];
 const sectors=[
  ['타워 앞 교차로','옥상가 입구','지하 수문'],['연구동 헬기 패드','화물 모노레일 역','뿌리 수로 수문'],
  ['화물 엘리베이터','환기 수직갱','광차 레일'],['수송선 도킹 데크','구명정 갑판','투하 해치']
 ];
 const lore=['무너진 도시의 골목, 수몰 옥상과 지하 수로','거대 밀림에 잠긴 연구소와 고가 연결로','주조 시설의 캣워크와 냉각수 터널','운해 위를 항해하는 기함과 호위선'];
 let settled;
 let page='raid',all,selected,credit,serial,kitCount,insured,zone,route,coop,core,viewCore,offer,filter,damage,won,drag,feedback,timeout,stashed,socket;
 const wallet=()=>num(credit)+' <small>CR</small>';
 function seed(){
  settled=null;all=[];serial=0;credit=12480;zone=route=damage=0;kitCount=3;insured=false;coop='offline';core=viewCore='frame';offer='repair';filter='all';won=true;stashed=false;socket='왼어깨';
  const set=(place,rows)=>rows.forEach(([type,x,y,n=1])=>all.push({id:++serial,type,x,y,n,place,turn:false}));
  set('bag',[['sentinel',0,0],['cell',2,0],['repair',3,0,3],['drive',4,0],['lens',4,1,2],['circuit',0,2,2],['motor',1,2]]);
  set('safe',[['drive',0,0,2]]);
  set('loot',[['gold',0,0],['circuit',2,0,3],['lens',3,0,2],['cell',0,1,2],['sentinel',1,1],['drive',3,1]]);
  set('stash',[['light',0,0],['heavy',3,0],['shield',6,0],['blade',8,0],['sentinel',0,3,3],['repair',2,3,3],['repair',3,3,2],['cell',4,3,4],['motor',5,3,3],['gold',6,3],['drive',8,3,4],['circuit',9,3,8],['lens',5,4,3],['gold',6,4],['motor',8,4,5],['lens',9,4,4]]);
  selected=all[0].id;
 }
 seed();
 const by=p=>all.filter(a=>a.place===p);
 const carried=()=>[...by('bag'),...by('safe')];
 const amount=t=>carried().reduce((s,a)=>s+(a.type===t?a.n:0),0);
 const cells=p=>by(p).reduce((s,a)=>s+data[a.type][3]*data[a.type][4],0);
 const value=list=>list.reduce((s,a)=>s+data[a.type][6]*a.n,0);
 const profile={frame:[3850,2000,330,20,52],heavy:[4250,3000,300,25,62],light:[3550,1700,480,15,50]};
 const readings=()=>({
   cells:cells('bag'),capacity:size.bag[1]*5,kits:amount('repair'),
   ap:Math.min(profile[core][0],ap+damage),maxAP:profile[core][0],
   weight:profile[core][4]+carried().reduce((s,a)=>s+data[a.type][5]*a.n,0)
 });
 const destination=(i=route)=>({
   id:'ABC'[i],name:sectors[zone][i],
   d:extract&&i===route?4:[138,216,284][i],
   t:extract&&i===route?'유도 중':extract?['00:15','06:15','11:15'][i]:exits[i][2]
 });
 const dims=a=>a.turn?[data[a.type][4],data[a.type][3]]:data[a.type].slice(3,5);
 const active=()=>all.find(a=>a.id===selected);
 function fits(a,place,x,y){
  const [w,h]=dims(a),[cols,rows]=size[place];
  if(!areas[place]||x<0||y<0||x+w>cols||y+h>rows||place==='safe'&&data[a.type][2]>2)return false;
  return by(place).every(b=>{
    const [bw,bh]=dims(b);
    return b.id===a.id||b.x+bw<=x||x+w<=b.x||b.y+bh<=y||y+h<=b.y;
  });
 }
 function relocate(a,p,x,y){
  if(!fits(a,p,x,y))return false;
  Object.assign(a,{place:p,x,y});return true;
 }
 function auto(a,p){
  if(p==='safe'&&data[a.type][2]>2)return false;
  const merge=by(p).find(b=>b.id!==a.id&&b.type===a.type&&b.n+a.n<=data[a.type][7]);
  if(merge){merge.n+=a.n;all=all.filter(i=>i!==a);selected=merge.id;return true}
  for(let y=0;y<size[p][1];y++)for(let x=0;x<size[p][0];x++)if(relocate(a,p,x,y))return true;
  return false;
 }
 const feedbackMsg=msg=>{
  feedback=msg;clearTimeout(timeout);
  const note=$('#note');
  if(note)note.textContent=msg;
  timeout=setTimeout(()=>{feedback='';if($('#note'))$('#note').textContent=''},2100);
 };
 const transfer=a=>{if(!auto(a,a.place==='safe'?'bag':'safe'))feedbackMsg(data[a.type][2]>2?'희귀 이하만 보관할 수 있습니다.':'빈 공간이 부족합니다.')};
 function receive(a){
  if(auto(a,'bag')||auto(a,'safe'))return true;
  feedbackMsg('가방과 안전 주머니에 공간이 부족합니다.');return false;
 }
 function tiles(place,pitch){
   const [cols,rows]=size[place];
   return '<div class="tiles '+place+'" data-place="'+place+'" style="--pitch:'+pitch+'px;width:'+cols*pitch+'px;height:'+rows*pitch+'px">'+by(place).map(a=>{
     const [w,h]=dims(a),d=data[a.type],off=place==='stash'&&filter!=='all'&&d[1]!==filter;
     return '<button data-id="'+a.id+'" aria-label="'+d[0]+' '+a.n+'개" class="tile grade'+d[2]+(selected===a.id?' chosen':'')+(off?' filtered':'')+'" style="left:'+a.x*pitch+'px;top:'+a.y*pitch+'px;width:'+(w*pitch-4)+'px;height:'+(h*pitch-4)+'px">'+
     img(a.type,a.turn?'turned':'')+'<i></i>'+(a.n>1?'<span>×'+a.n+'</span>':'')+'</button>';
   }).join('')+'</div>';
 }
 function detail(a,store=false){
   if(!a)return '<div class="detail empty">'+icon('bag',68)+'<p>아이템을 선택하세요</p></div>';
   const d=data[a.type],[w,h]=dims(a);
   let controls='';
   if(store){
    const price=prices[a.type];
    controls=btn('buy',num(price)+' CR　 구매','prime',price>credit);
   }else if(a.place==='stash'){
    controls=btn('sell','1개 판매　+'+num(d[6])+' CR','prime')+(a.n>1?btn('sellAll','묶음 판매','lineBtn'):'');
   }else if(a.place==='loot'){
    controls=btn('take','가방에 담기','prime');
   }else{
    controls=btn('transfer',a.place==='safe'?'가방으로 이동':icon('lock',18)+'안전 주머니로','prime',d[2]>2)+
      (a.type==='repair'?btn('use','수리','lineBtn',readings().ap===profile[core][0]):btn('drop','내려놓기','lineBtn'));
   }
   return '<section class="detail grade'+d[2]+'"><div class="spec"><small>'+d[1]+'</small><b>'+levelNames[d[2]]+'</b></div>'+
    '<div class="product">'+img(a.type)+'<i>0'+(Object.keys(data).indexOf(a.type)+1).toString().padStart(2,'0')+'</i></div>'+
    '<h2>'+d[0]+'</h2><p>'+d[8]+'</p>'+
    stat('수량 · 크기',a.n+' 개　　 '+w+' × '+h)+stat('중량',(d[5]*a.n).toFixed(1))+
    stat(store?'창고 보유':'판매 가치',store?by('stash').filter(b=>b.type===a.type).reduce((v,b)=>v+b.n,0)+' 개':num(d[6]*a.n)+' CR','gold')+
    '<div class="actions">'+controls+'</div></section>';
 }
 const signal=(title,en,right='')=>'<div class="mast">'+icon('wings',41)+'<h1>'+title+'</h1><small>'+en+'</small><div class="flush">'+right+'</div></div>';
 const foot=(hints,actions)=>'<div class="foot"><div>'+hints+'</div><div>'+actions+'</div></div>';
 const hint=(k,title)=>'<span>'+keycap(k)+title+'</span>';
 const load=()=>{let kg=readings().weight;return '<div class="load">'+stat(kg>60?'과적 · 이동 성능 저하':'총 적재량',kg.toFixed(1)+' / 60',kg>60?'bad':'')+meter(kg/60,kg>60)+'</div>'};
 const meter=(f,over=false)=>'<div class="meter"><i style="width:'+Math.min(100,100*f)+'%;'+(over?'background:#ff865e':'')+'"></i></div>';
 function equipment(){
   return '<div class="pilot">'+imgPilot()+'<div><small>OPERATOR　01</small><h2>LYNX</h2></div></div>'+
      '<div class="vital">'+stat('AP',readings().ap+' / '+profile[core][0])+meter(readings().ap/profile[core][0])+stat('EN',Math.round(en*100)+'%')+meter(en)+'</div>'+
      heading('장착 장비','LOADOUT')+'<div class="equipped">'+[0,1,2,3,4,5].map(i=>btn('inspect:'+i,img(items[i])+keycap(keys[i])+data[items[i]][0])).join('')+'</div>';
 }
 function inventory(){
   const loot=page==='loot';
   const left=loot?heading('보급 상자','CACHE',pad(by('loot').length))+tiles('loot',95)+
     '<div class="lootInfo">'+stat('남은 가치',num(value(by('loot')))+' CR','gold')+btn('all',keycap('C')+' 모두 담기','prime',!by('loot').length)+'</div>':equipment();
   return signal(loot?'현장 수색':'인벤토리',loot?'SALVAGE':'FIELD INVENTORY','<small>RAID</small>　'+timer)+
     '<div class="inventory layout"><section>'+left+'</section><section>'+
     heading('기체 가방','CARGO',pad(cells('bag'))+' / '+size.bag[1]*5)+tiles('bag',96)+
     '<div class="safeLine"><div>'+tiles('safe',67)+'</div><div><b>'+icon('lock',19)+' 안전 주머니　'+cells('safe')+' / 4</b><p>희귀 등급 이하만 보관<br>귀환에 실패해도 유지</p>'+load()+'</div></div></section>'+
     detail(active())+'</div>'+foot(hint('드래그','이동')+hint('R','회전')+hint('우클릭','사용 / 내려놓기'),
      go(loot?'bag':'loot',loot?'장비 보기':'보급 상자','lineBtn')+go('raid',keycap('ESC')+' 복귀','lineBtn'));
 }
 function imgPilot(){return '<img src="assets/pilot.png" alt="링스">'}
 const hubPages=['hangar','stash','shop','team','deploy'];
 function hubBar(){
  return '<div class="hubBar">'+icon('wings',42)+hubPages.map(p=>go(p,names[p],p===page?'current':'')).join('')+'<div class="flush">'+wallet()+'</div></div>';
 }
 function hubFoot(help,buttons=''){
   return foot(help,buttons+go('deploy','출격 준비　'+icon('route',18),'prime'));
 }
 function stash(){
  return hubBar()+'<div class="layout warehouse"><section><small>STORAGE　 /　 01</small><h1>보관 창고</h1>'+
   stat('사용 중인 칸',cells('stash')+' / 140')+meter(cells('stash')/140)+
   '<div class="categories">'+['all','강화 재료','귀중품','소모품','코어','어깨 장비','손 장비'].map(t=>btn('filter:'+t,(t==='all'?'전체':t)+'<b>'+pad(by('stash').filter(a=>t==='all'||data[a.type][1]===t).length)+'</b>',filter===t?'current':'')).join('')+'</div>'+
   stat('총 판매 가치',num(value(by('stash')))+' CR','gold')+'</section><section>'+tiles('stash',44)+'</section>'+detail(active())+'</div>'+
   hubFoot(hint('드래그','이동')+hint('R','회전')+hint('클릭','아이템 선택'),go('shop','상점','lineBtn'));
 }
 const prices={repair:150,shield:1500,light:1300,heavy:1500};
 function shop(){
  const a={type:offer,n:1};
  return hubBar()+'<div class="layout market"><section>'+
    heading('보급 상점','SUPPLY',pad(Object.keys(prices).length)+' 종')+
    '<div class="goods">'+Object.entries(prices).map(([id,price])=>btn('offer:'+id,img(id)+
    '<div><small>'+data[id][1]+'</small><h3>'+data[id][0]+'</h3><span>'+num(price)+' CR</span></div>',offer===id?'current':'')).join('')+
    '</div></section>'+detail(a,true)+'</div>'+hubFoot('구매한 아이템은 창고에 보관됩니다.',go('stash','창고','lineBtn'));
 }
 function hangar(){
  const stats=profile[viewCore],orig=profile[core],fields=['최대 AP','EN 용량','초당 EN 회복','가방 칸','기체 중량'];
  const rows=fields.map((name,i)=>{
    const diff=stats[i]-orig[i],better=i===4?diff<0:diff>0;
    return stat(name,(diff?'<em class="'+(better?'good':'bad')+'">'+(diff>0?'+':'')+diff+'</em>':'')+num(stats[i])+(i===4?' / 60':''))+meter(stats[i]/[4500,3200,500,25,60][i],i===4&&stats[i]>60);
  }).join('');
  return hubBar()+'<div class="layout assembly"><section><small>FRAME　 /　 01</small><h1>기체 정비</h1>'+
  heading('코어 교체','CORE')+['frame','light','heavy'].map(id=>btn('core:'+id,img(id)+'<div><b>'+data[id][0]+'</b><small>'+(core===id?'장착 중':by('stash').some(a=>a.type===id)?'보유 중':'미보유')+'</small></div>', 'coreRow '+(viewCore===id?'current':''))).join('')+
  '<p>'+data[viewCore][8]+'</p>'+btn('equip',viewCore===core?'장착 중':stats[4]>60?'적재 한계 초과':'코어 장착','wide lineBtn',viewCore===core||stats[4]>60||!by('stash').some(a=>a.type===viewCore))+
  '</section><section class="compare">'+heading('기체 성능','STATUS')+rows+
  heading('장착 모듈','MODULES')+'<div class="moduleStrip">'+[0,1,2,3,4].map(i=>btn('inspect:'+i,img(items[i])+keycap(keys[i]))).join('')+'</div></section></div>'+
  hubFoot('<span class="call">'+icon('wings',20)+' LYNX　 /　 01</span>',go('stash','창고','lineBtn'));
 }
 function team(){
  const live=coop!=='offline';
  return hubBar()+'<div class="layout assembly"><section><small>LINK　 /　 04</small><h1>협동 출격</h1>'+
   heading('분대원','SQUAD',live?'02 / 04':'01 / 04')+
   ['LYNX',live?'IRIS':'','',''].slice(0,4).map((p,i)=>'<div class="member">'+(i===0?imgPilot():icon('team',26))+
    '<b>'+(p||'빈 슬롯')+'</b><small>'+(p?(coop==='join'?i===1:i===0)?'HOST':'READY':pad(i+1))+'</small></div>').join('')+
   '</section><section>'+heading('세션','SESSION')+stat('연결',live?'모의 연결':'오프라인','good')+
   (live?btn('coop:offline','나가기','lineBtn wide'):btn('coop:host','방 만들기','prime wide')+
   '<label>호스트 IP<input id="ip" value="127.0.0.1" maxlength="45" aria-label="호스트 IP"></label>'+btn('coop:join','참가','lineBtn wide'))+
   '<p>협동 화면 미리보기입니다.<br>네트워크 연결은 이루어지지 않습니다.</p></section></div>'+hubFoot('분대 최대 4명');
 }
 function cartography(focus=false){
  const c=['#91e5d8','#aae7ba','#e09b69','#adbafa'][zone];
  const points=[[[443,142],[142,311],[459,393]],[[151,118],[507,291],[191,392]],[[476,135],[84,272],[320,431]],[[288,80],[177,330],[442,322]]][zone];
  const [px,py]=points[route],bearing=Math.atan2(py-244,px-311)*180/Math.PI+90;
  const north=mid(594,28,'N',16,c)+path('M588 50L594 34L600 50Z',c);
  const grid=times(14,i=>line(0,i*48,626,i*48,c,.8,.1)+line(i*48,0,i*48,488,c,.8,.1));
  // Each district is a diagram for route selection, independent of the world renderer.
  let base='';
  const spine=['M-10 176H196L264 244H379L470 335H636 M184 -10V498 M482 -10V123L352 253V498',
    'M139 0V135L266 262H417L563 408 M495 0V68L208 355V488 M-10 283H624',
    'M-10 274H634 M316 0V496 M130 0V146L226 242 M476 0V146L382 240 M400 260L492 352V488',
    'M312 0V490 M201 23V259L245 303V462 M421 23V259L377 303V462'][zone];
  for(let y=0;y<10;y++)for(let x=0;x<13;x++){
    const k=(y*29+x*13+x*y*23+zone*17)%17,X=x*48,Y=y*48;
    if((x-6)**2+(y-4.6)**2<3||k===2||zone===3&&Math.abs(x-6)>4-Math.abs(y-5)*.5)continue;
    const block=zone===1&&k<10||zone===2&&k<5?
      circ(24,24,12+k*.7,c,c,2,.13)+circ(24,24,7,'none',c,2,.24):
      path('M6 6H'+(23+k)+'V23H41V'+(42-k*.4)+'H6Z',c,c,1,.11+k*.012)+
      r(9,9,7+k*.7,11,c,.12)+r(10,29,19,2,c,.21);
    base+=g(X,Y,rot(zone===3?0:90*(k%4),24,24,block));
  }
  const water='M-15 431L110 404L177 372L225 305L311 292L411 231L528 210L644 113';
  if(zone<2)base+=path(water,'none','#0b141c',zone?92:42)+path(water,'none','#305875',zone?81:36,.61)+path(water,'none','#639db5',1,.5);
  base+=path(spine,'none','#0d1920',28)+path(spine,'none',c,16,.18)+path(spine,'none',c,1,.34);
  const radar=circ(311,244,77,'#0b1717',c,1,.68)+circ(311,244,62,'none',c,1,.4)+
    rot(bearing,311,244,path('M311 244L274 178Q311 156 348 178Z',c,'none',0,.28)+
      emblem('route',296,229,30,wht));
  const id=destination();
  return '<div class="atlas"><svg viewBox="0 0 626 488" aria-label="작전 지역 도식">'+grid+base+
    line(311,244,px,py,c,2)+radar+
    points.map(([x,y],i)=>g(x,y,rot(45,0,0,r(-16,-16,32,32,route===i?c:'#16252b')+
     path('M-16 -16H16V16H-16Z','none',c,2))+mid(0,7,'ABC'[i],20,route===i?ink:wht,780))).join('')+
    (focus?g(px,py-48,r(-82,-16,164,32,'#07151a',.92)+mid(0,6,id.name,16,wht,650)):'')+
    mid(311,284,focus?'LYNX':maps[zone],15,c)+north+
    g(18,465,r(0,-20,104,29,'#0d161e',.94)+line(10,0,92,0,c,2)+line(10,-6,10,1,c,2)+line(92,-6,92,1,c,2)+mid(51,-6,'50 m',13,c))+'</svg></div>';
 }
 const wht='#f1f7f6';
 function mapView(){
  return signal('작전 지도','NAVIGATION','<small>RAID</small>　'+timer)+
   '<div class="layout mapLayout"><section>'+heading(maps[zone],'SECTOR　'+pad(zone))+cartography(true)+'</section><section>'+
    heading('탈출 지점','EXTRACTION')+times(3,i=>{
     const a=destination(i);
     return btn('route:'+i,'<i>'+a.id+'</i><div><strong>'+a.name+'</strong><small>'+a.d+' m</small></div><b>'+a.t+'</b>','routeRow '+(route===i?'current':''));
    })+stat('위협 단계','02')+stat('다음 추적대',extract?'02:15':'02:48')+stat('가방',cells('bag')+' / '+size.bag[1]*5)+load()+'</section></div>'+
    foot(hint('M','지도 닫기')+'지점을 선택하면 HUD 안내가 바뀝니다.',go('raid','경로 확인　'+icon('check',18),'prime'));
 }
 function deploy(){
  const have=by('stash').filter(a=>a.type==='repair').reduce((n,a)=>n+a.n,0);
  const cost=socket==='왼어깨'?150:450;
  return hubBar()+'<div class="layout deploy"><section><small>OPERATION　 /　 '+pad(zone)+'</small><h1>작전 지역</h1>'+
   maps.map((name,i)=>btn('zone:'+i,'<small>'+pad(i)+'</small>'+name,i===zone?'current':'')).join('')+
   '<p>'+lore[zone]+'</p>'+stat('제한 시간','20:00')+'</section>'+
   '<section>'+cartography()+heading(maps[zone],'SECTOR　'+pad(zone))+'</section>'+
   '<section>'+heading('출격 준비','PREFLIGHT')+stat('편성',coop==='offline'?'솔로':'분대 2명')+stat('코어',data[core][0])+
   '<label>안전 소켓<select id="safeSlot">'+['머리','코어','팔','다리','부스터','오른손','왼손','오른어깨','왼어깨','FCS','제너레이터','확장 기능'].map(s=>'<option '+(s===socket?'selected':'')+'>'+s+'</option>').join('')+'</select></label>'+
   stat('수리 키트','보유 '+have)+'<div class="kitOptions">'+times(4,i=>btn('kits:'+i,i,i===kitCount?'current':'',i>have))+'</div>'+
   btn('insure','출격 보험　'+cost+' CR <b>'+(insured?'ON':'OFF')+'</b>','insure '+(insured?'current':''),!insured&&credit<cost)+
   '<p>선택한 소켓은 귀환에 실패해도 보존됩니다.</p></section></div>'+
   foot('전투 장면은 폐허 빌딩숲 캡처로 재생됩니다.',go('hangar','정비대','lineBtn')+btn('launch','출격　'+icon('route',20),'prime',kitCount>have||insured&&credit<cost));
 }
 function summary(){
  const loot=settled?.items??(won?carried():by('safe'));
  return signal('작전 정산','DEBRIEF',maps[zone])+
   '<div class="layout debrief"><section><small>OPERATION　 /　 '+pad(zone)+'</small><h1 class="'+(won?'good':'bad')+'">'+(won?'탈출 성공':'귀환 실패')+'</h1>'+
   '<div class="switch">'+btn('outcome:1','성공',won?'current':'',stashed)+btn('outcome:0','실패',!won?'current':'',stashed)+'</div>'+
   stat('작전 시간','07:45')+stat('탈출 지점',won?destination().name:'—')+stat('안전 주머니',(settled?.safe??cells('safe'))+' / 4')+
   stat('회수 가치',num(value(loot))+' CR','gold')+
   '<p>'+(won?'가방과 안전 주머니의 물품을 회수했습니다.':'가방에 든 전리품을 잃었습니다. 안전 주머니는 보존됩니다.')+'</p></section>'+
   '<section>'+heading('회수 물품','RECOVERED',pad(loot.length))+'<div class="recovered">'+loot.map(a=>'<div>'+img(a.type)+'<span>'+data[a.type][0]+'</span><b>×'+a.n+'</b>'+(a.place==='safe'?icon('lock',18):'')+'</div>').join('')+'</div></section></div>'+
   foot('정산 결과 미리보기',go('hangar','정비대','lineBtn')+btn('deposit',stashed?'창고 확인':'창고로 회수','prime'));
 }
 function menu(){
   const resume=go('raid',icon('route')+'작전 계속'+keycap('P'),'prime');
   const options=['bag','map','loot','result','hangar'].map((p,i)=>
     go(p,icon(sprites[p])+['인벤토리','작전 지도','현장 수색','작전 정산','정비대'][i]+(i<3?keycap(['TAB','M','C'][i]):''))).join('');
   return '<section class="pauseMenu"><small>'+icon('wings',32)+' LYNX　 /　 01</small><h1>작전 메뉴</h1>'+
      '<p>'+maps[zone]+'　·　'+timer+'</p>'+resume+options+'</section>'+
      '<div class="pauseStatus">'+heading('탈출 지점　'+destination().id,'EXTRACTION')+
      stat(destination().name,destination().t)+stat('가방',cells('bag')+' / '+size.bag[1]*5)+load()+'</div>';
 }
 function render(){
  const raid=page==='raid';
  $('#variations').hidden=!raid;$('#tools').hidden=!raid;
  layer.hidden=raid;
  $('#views').innerHTML=Object.keys(names).map(p=>go(p,icon(sprites[p],16)+names[p],p===page?'active':'')).join('');
  $('#caption').textContent=raid?skins[skin][1]:'화면 시안　 /　 세이브와 네트워크에 연결되지 않습니다.';
  if(raid){layer.innerHTML='';show();return}
  layer.className=page+(hubPages.includes(page)?' base':' field');
  const screens={menu,bag:inventory,loot:inventory,hangar,stash,shop,team,deploy,map:mapView,result:summary};
  layer.innerHTML='<div class="glass"></div>'+screens[page]()+'<div id="note" role="status"></div>';
  if(feedback)$('#note').textContent=feedback;
  resize();
 }
 function open(next){
  page=next;feedback='';drag=null;
  if(shot.classList.contains('off'))visible();
  if(page==='loot')selected=(by('loot')[0]||carried()[0])?.id;
  if(page==='bag'&&!carried().includes(active()))selected=carried()[0]?.id;
  if(page==='stash'){filter='all';selected=by('stash')[0]?.id}
  if(page==='hangar')viewCore=core;
  render();
 }
 function resize(){
  const k=Math.min(shot.clientWidth/1600,shot.clientHeight/900);
  layer.style.transform='translate(-50%,-50%) scale('+k+')';
 }
 function consume(a,n=1){
  a.n-=n;
  if(a.n<=0){all=all.filter(b=>b!==a);selected=by(a.place)[0]?.id}
 }
 function rotate(a){
  if(!a)return;
  const proposed={...a,turn:!a.turn};
  if(fits(proposed,a.place,a.x,a.y))a.turn=proposed.turn;
  else feedbackMsg('회전할 공간이 부족합니다.');
 }
 function drop(a){
  if(!auto(a,'loot')){feedbackMsg('보급 상자가 가득 찼습니다.');return}
  selected=carried()[0]?.id;feedbackMsg('보급 상자에 내려놓았습니다.');
 }
 function use(a){
  if(readings().ap>=profile[core][0]){feedbackMsg('내구도가 가득 찼습니다.');return}
  damage+=Math.round(profile[core][0]*.5);consume(a);feedbackMsg('기체 수리 완료');
 }
 function perform(action){
  const [k,v]=action.split(':');
  const a=active();
  if(k==='open'){open(v);return}
  if(k==='inspect'){inspect(+v);kit.showModal();return}
  if(k==='take')receive(a);
  if(k==='all'){for(const item of by('loot'))receive(item);if(!by('loot').length)feedbackMsg('모두 담았습니다.')}
  if(k==='transfer')transfer(a);
  if(k==='drop')drop(a);
  if(k==='use')use(a);
  if(k==='filter'){filter=v;selected=by('stash').find(i=>v==='all'||data[i.type][1]===v)?.id}
  if(k==='sell'||k==='sellAll'){
    let n=k==='sell'?1:a.n;const gain=data[a.type][6]*n;
    consume(a,n);credit+=gain;feedbackMsg('판매 완료　+'+num(gain)+' CR');
  }
  if(k==='offer')offer=v;
  if(k==='buy'&&credit>=prices[offer]){
   const fresh={id:++serial,type:offer,x:0,y:0,n:1,place:'new',turn:false};
   all.push(fresh);
   if(auto(fresh,'stash')){credit-=prices[offer];feedbackMsg(data[offer][0]+' 구매 완료')}
   else{all.pop();feedbackMsg('창고 공간이 부족합니다.')}
  }
  if(k==='core')viewCore=v;
  if(k==='equip'){
    const old=by('stash').find(a=>a.type===viewCore);
    if(old&&profile[viewCore][4]<=60){
      const rows=profile[viewCore][3]/5;
      if(by('bag').some(a=>a.y+dims(a)[1]>rows)){feedbackMsg('가방의 마지막 줄을 먼저 비우세요.');return}
      old.type=core;core=viewCore;size.bag[1]=rows;feedbackMsg(data[core][0]+' 장착 완료');
    }
  }
  if(k==='route')route=+v;
  if(k==='zone')zone=+v;
  if(k==='coop')coop=v;
  if(k==='kits')kitCount=Number(v);
  if(k==='insure')insured=!insured;
  if(k==='launch'){
    const before=all.map(a=>({...a})),prior=selected;
    for(const item of by('bag').filter(b=>b.type==='repair'))consume(item,item.n);
    if(kitCount){
      const spare={id:++serial,type:'repair',n:kitCount,x:0,y:0,turn:false,place:'new'};
      all.push(spare);
      if(!auto(spare,'bag')){all=before;selected=prior;feedbackMsg('키트를 넣을 가방 자리가 부족합니다.');return}
      let remaining=kitCount;
      for(const b of by('stash').filter(b=>b.type==='repair')){const used=Math.min(remaining,b.n);consume(b,used);remaining-=used}
    }
    if(insured)credit-=socket==='왼어깨'?150:450;
    damage=0;stashed=false;settled=null;state=0;open('raid');return;
  }
  if(k==='outcome')won=v==='1';
  if(k==='deposit'){
   if(!stashed){
    settled={items:(won?carried():by('safe')).map(a=>({...a})),safe:cells('safe')};
    for(const b of won?carried():by('safe')){
     if(!auto(b,'stash')){credit+=value([b]);consume(b,b.n)}
    }
    if(!won)all=all.filter(a=>a.place!=='bag');
    stashed=true;
   }
   open('stash');feedbackMsg('정산한 물품을 창고로 옮겼습니다.');return;
  }
  render();
 }
 function keyboard(e,k){
  if(e.target.matches('input,select'))return true;
  if(k==='f')return false;
  if(page==='raid'){
   if(k==='tab'&&!e.repeat&&(!e.target.matches('button')||!e.target.matches(':focus-visible'))){e.preventDefault();open('bag');return true}
   if(k==='p'||k==='escape'){open('menu');return true}
   if(k==='m'){open('map');return true}
   if(k==='c'){open('loot');return true}
   if(k==='t'&&!e.repeat){
     const kit=carried().find(a=>a.type==='repair');
     if(kit){use(kit);render()}
     return true;
   }
   return false;
  }
  if(page==='menu'&&['p','tab','m','c'].includes(k)){
   e.preventDefault();open({p:'raid',tab:'bag',m:'map',c:'loot'}[k]);return true;
  }
  if(['bag','loot','stash'].includes(page)&&k==='r'){
   if(drag){drag.turn=!drag.turn;hover(drag.clientX,drag.clientY)}
   else{rotate(active());render()}
  }
  if(k==='c'&&page==='loot')by('loot').length?perform('all'):open('raid');
  if(k==='m'&&page==='map'||k==='escape')open(hubPages.includes(page)?'hangar':'raid');
  if(k==='tab'&&['bag','loot'].includes(page)&&!e.repeat&&!e.target.matches('button:focus-visible')){e.preventDefault();open('raid')}
  return true;
 }
 // The drag preview uses the same placement test as the final drop.
 function hover(clientX,clientY){
   const a=drag;
   if(!a)return;
   a.clientX=clientX;a.clientY=clientY;
   $('.placement')?.remove();a.target=null;
   for(const node of layer.querySelectorAll('.tiles')){
     const area=node.getBoundingClientRect(),place=node.dataset.place;
     if(clientX<area.left||clientX>=area.right||clientY<area.top||clientY>=area.bottom)continue;
     const pitch=node.offsetWidth/size[place][0];
     const x=Math.floor((clientX-area.left)*size[place][0]/area.width),y=Math.floor((clientY-area.top)*size[place][1]/area.height);
     const [w,h]=dims(a),ok=fits(a,place,x,y);
     const ghost=document.createElement('div');
     ghost.className='placement'+(ok?'':' invalid');
     ghost.style.cssText='left:'+x*pitch+'px;top:'+y*pitch+'px;width:'+w*pitch+'px;height:'+h*pitch+'px';
     node.append(ghost);if(ok)a.target={place,x,y};return;
   }
 }
 layer.addEventListener('pointerdown',e=>{
  const b=e.target.closest('[data-id]');if(!b||e.button!==0)return;
  drag={...all.find(a=>a.id===+b.dataset.id),origin:e.clientX,top:e.clientY,clientX:e.clientX,clientY:e.clientY};
 });
 window.addEventListener('pointermove',e=>{
   if(!drag)return;
   if(Math.hypot(e.clientX-drag.origin,e.clientY-drag.top)>5)drag.moved=true;
   if(drag.moved)hover(e.clientX,e.clientY);
 });
 window.addEventListener('pointerup',e=>{
  if(!drag)return;
  const a=all.find(a=>a.id===drag.id);
  if(drag.moved){
   hover(e.clientX,e.clientY);
   if(drag.target)Object.assign(a,drag.target,{turn:drag.turn});
   else feedbackMsg('빈칸과 등급을 확인하세요.');
  }
  selected=a.id;drag=null;render();
 });
 window.addEventListener('pointercancel',()=>{drag=null;$('.placement')?.remove()});
 layer.addEventListener('contextmenu',e=>{
  const tile=e.target.closest('[data-id]');if(!tile)return;
  e.preventDefault();selected=+tile.dataset.id;
  const a=active();
  if(a.place==='loot')receive(a);
  else if(a.place!=='stash'){if(a.type==='repair')use(a);else drop(a)}
  render();
 });
 layer.addEventListener('change',e=>{if(e.target.id==='safeSlot'){socket=e.target.value;render()}});
 document.addEventListener('click',e=>{
  const b=e.target.closest('[data-act]');
  if(b)perform(b.dataset.act);
  const tile=e.target.closest('[data-id]');
  if(tile&&e.detail===0){selected=+tile.dataset.id;render()}
 });
 new ResizeObserver(resize).observe(shot);
 $('#reset').onclick=()=>{seed();size.bag[1]=4;state=0;skin=consoleSkin;open('raid')};
 return {open,readings,destination,amount,keyboard,changeScene:()=>{damage=0}};
})();
ui.open('raid');
