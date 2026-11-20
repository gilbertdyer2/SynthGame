const HEX={
 tw0:'#120e1c',tw1:'#1e1830',tw2:'#2d2442',tw3:'#433457',tw4:'#5e4a6e',tw5:'#7d6585',tw6:'#a08aa0',tw7:'#c7b3bd',
 br0:'#2a1d16',br1:'#4a3222',br2:'#6e4c2c',br3:'#94683a',br4:'#b98c4c',br5:'#d6b26a',br6:'#ecd79a',
 mo0:'#0f1a16',mo1:'#1a2b22',mo2:'#2a3f2e',mo3:'#3e5638',mo4:'#5a6f45',mo5:'#7f8a58',
 co0:'#24222a',co1:'#3a3740',co2:'#55505a',co3:'#726b72',co4:'#958c8e',co5:'#bbb0ab',
 ru0:'#3b1f1f',ru1:'#6a3428',ru2:'#9a5236',
 le0:'#3f6b4a',le1:'#5e8a55',le2:'#86ab68',le3:'#b6cf88',le4:'#e0e8b4',
 bl0:'#9b5a7a',bl1:'#c7809a',bl2:'#e6a9b7',bl3:'#f6d0d0',bl4:'#fdeee6',
 pa0:'#6f78a8',pa1:'#94a3c8',pa2:'#bccde0',pa3:'#e2e4ec',
 pe0:'#c0786a',pe1:'#e09f80',pe2:'#f2c39b',pe3:'#fbe0c0',
 ne0:'#c4708f',ne1:'#6aa79b'};
const RAMP_INFO=[
 {name:'Twilight',note:'shadows, sky, fog',keys:['tw0','tw1','tw2','tw3','tw4','tw5','tw6','tw7']},
 {name:'Brass',note:'lamps, timber, rails',keys:['br0','br1','br2','br3','br4','br5','br6']},
 {name:'Moss',note:'overgrowth, river',keys:['mo0','mo1','mo2','mo3','mo4','mo5']},
 {name:'Concrete',note:'walls, tile, stairs',keys:['co0','co1','co2','co3','co4','co5']},
 {name:'Rust',note:'metal, brick, lanterns',keys:['ru0','ru1','ru2']},
 {name:'Leaf',note:'upper-tier gardens',keys:['le0','le1','le2','le3','le4']},
 {name:'Blossom',note:'flowers, upper light',keys:['bl0','bl1','bl2','bl3','bl4']},
 {name:'Pastel',note:'high sky, glass, water',keys:['pa0','pa1','pa2','pa3']},
 {name:'Peach',note:'warm high facades',keys:['pe0','pe1','pe2','pe3']},
 {name:'Neon',note:'signs, the synth',keys:['ne0','ne1']}];
const KEYS=Object.keys(HEX),ID={};KEYS.forEach((k,i)=>ID[k]=i);
const NONE=255;
const RGBA=new Uint32Array(256);
KEYS.forEach((k,i)=>{const n=parseInt(HEX[k].slice(1),16);RGBA[i]=(0xff000000|((n&0xff)<<16)|(n&0xff00)|((n>>16)&0xff))>>>0;});
const SH=new Uint8Array(256),LT=new Uint8Array(256),EMI=new Uint8Array(256);
for(let i=0;i<256;i++){SH[i]=i;LT[i]=i;}
RAMP_INFO.filter(r=>r.name!=='Neon').forEach(r=>r.keys.forEach((k,i)=>{SH[ID[k]]=ID[r.keys[Math.max(0,i-1)]];LT[ID[k]]=ID[r.keys[Math.min(r.keys.length-1,i+1)]];}));
SH[ID.br0]=ID.tw0;SH[ID.mo0]=ID.tw0;SH[ID.co0]=ID.tw0;SH[ID.ru0]=ID.tw1;SH[ID.ne0]=ID.tw4;SH[ID.ne1]=ID.mo3;
LT[ID.ne0]=ID.tw7;LT[ID.ne1]=ID.mo5;LT[ID.ru2]=ID.br4;LT[ID.co5]=ID.tw7;LT[ID.mo5]=ID.br6;LT[ID.tw7]=ID.bl4;LT[ID.co0]=ID.co1;SH[ID.le0]=ID.mo3;SH[ID.bl0]=ID.tw4;SH[ID.pa0]=ID.tw4;SH[ID.pe0]=ID.ru2;LT[ID.le4]=ID.pe3;LT[ID.pe3]=ID.bl4;
['ne0','ne1','br5','br6'].forEach(k=>EMI[ID[k]]=1);
const BAY=[0,8,2,10,12,4,14,6,3,11,1,9,15,7,13,5].map(v=>(v+.5)/16);
const bay=(x,y)=>BAY[((y&3)<<2)|(x&3)];
function h3(a,b,c){let h=Math.imul(a|0,374761393)^Math.imul(b|0,668265263)^Math.imul((c|0)+1,1274126177);h=Math.imul(h^(h>>>13),1103515245);h^=h>>>16;return (h>>>0)/4294967296;}
function vn(x,y,s){const xi=Math.floor(x),yi=Math.floor(y),xf=x-xi,yf=y-yi,a=h3(xi,yi,s),b=h3(xi+1,yi,s),c=h3(xi,yi+1,s),d=h3(xi+1,yi+1,s),u=xf*xf*(3-2*xf),v=yf*yf*(3-2*yf);return a+(b-a)*u+(c-a)*v+(a-b-c+d)*u*v;}
const clamp=(v,a,b)=>v<a?a:v>b?b:v;

// ---------- tiles ----------
function mk(fn,n=4){const out=[];for(let s=0;s<n;s++){const t=new Uint8Array(256).fill(NONE);const T={
  s,set(x,y,k){if(x>=0&&x<16&&y>=0&&y<16)t[y*16+x]=typeof k==='string'?ID[k]:k;},get(x,y){return t[y*16+x];},
  fill(k){t.fill(ID[k]);},rect(x,y,w,h,k){for(let j=y;j<y+h;j++)for(let i=x;i<x+w;i++)this.set(i,j,k);},
  r(x,y){return h3(x,y,s*977+13);},each(f){for(let y=0;y<16;y++)for(let x=0;x<16;x++)f(x,y);}};fn(T,s);out.push(t);}return out;}
function concreteFn(t,s){t.fill('co3');t.each((x,y)=>{const r=t.r(x,y);if(r<.14)t.set(x,y,'co2');else if(r>.95)t.set(x,y,'co4');});
  if(s%2===0){let x=3+(t.r(1,1)*10|0);for(let y=0;y<16;y++){t.set(x,y,'co1');if(t.r(x,y+40)<.35)x+=t.r(y,x)<.5?-1:1;}}}
function ceramicFn(base,line,alt){return (t,s)=>{t.each((x,y)=>{const cx=x>>2,cy=y>>2;const miss=h3(cx,cy,s+91)<.09;
  let k=(x%4===3||y%4===3)?line:(h3(cx,cy,s+7)<.22?alt:base);if(miss)k=t.r(x,y)<.5?'co2':'co3';t.set(x,y,k);});
  if(s===1||s===3){const dx=2+(t.r(5,5)*12|0),L=5+(t.r(6,6)*10|0);for(let y=0;y<L;y++)t.set(dx,y,y<2?'ru2':'ru1');}};}
function windowFn(cer,lit){return (t,s)=>{cer(t,s);t.rect(1,1,14,13,'co1');t.rect(2,2,12,11,lit?'br4':'tw1');
  if(lit){t.each((x,y)=>{if(x>2&&x<13&&y>2&&y<12&&t.r(x,y)<.25)t.set(x,y,'br5');});t.rect(2,9,12,3,'br3');}
  else{for(let i=0;i<6;i++)t.set(4+i,10-i,'tw3');for(let i=0;i<3;i++)t.set(9+i,10-i,'tw2');}
  for(let x=2;x<14;x+=3)t.rect(x,1,1,13,'co2');t.rect(1,1,14,1,'co2');t.rect(0,13,16,1,'co2');t.rect(0,14,16,1,'co0');
  if(s%2){t.set(3,12,'mo4');t.set(4,12,'mo3');t.set(4,11,'mo4');t.set(5,12,'mo3');}
  if(s===2){t.set(12,15,'ru1');}}};
function acFn(cer){return (t,s)=>{cer(t,s);t.rect(2,4,12,8,'co2');t.rect(3,5,10,6,'co4');for(let y=5;y<11;y+=2)t.rect(3,y,5,1,'co3');
  for(let a=0;a<12;a++){t.set(10+Math.round(Math.cos(a/2)*2),8+Math.round(Math.sin(a/2)*2),'co2');}t.set(10,8,'co1');
  t.rect(2,12,12,1,'co0');for(let y=13;y<16;y++)t.set(12,y,'ru1');}};
const cerW=ceramicFn('co5','co4','tw7'),cerP=ceramicFn('tw6','tw5','tw7');
const TILES={
 concrete:mk(concreteFn),
 concreteMoss:mk((t,s)=>{concreteFn(t,s);t.each((x,y)=>{const n=vn(x/5+s*3,y/5,s+4);if(n>.56)t.set(x,y,n>.7?'mo4':'mo3');});}),
 mossTop:mk((t,s)=>{t.fill('mo2');t.each((x,y)=>{const r=t.r(x,y);if(r<.22)t.set(x,y,'mo1');else if(r>.84)t.set(x,y,'mo3');if(r>.975)t.set(x,y,'mo4');});}),
 stairs:mk((t,s)=>{t.each((x,y)=>{const m=y%4;let k=m===0?'co4':m===3?'co1':'co3';if(m===1&&t.r(x,y)<.15)k='co2';if((x<2||x>13)&&t.r(x,y+3)<.55)k=m===0?'mo4':'mo3';t.set(x,y,k);});}),
 silt:mk((t,s)=>{t.fill('br1');t.each((x,y)=>{if(((y+Math.sin(x*.5+s)*1.5)|0)%5===0)t.set(x,y,'br2');if(vn(x/4,y/4,s)>.8)t.set(x,y,'br0');if(t.r(x,y)<.03)t.set(x,y,'co2');});}),
 rock:mk((t,s)=>{t.each((x,y)=>{const band=((y+Math.round(Math.sin(x*.3+s)*1.2))>>2)&3;let k=['tw2','tw3','tw2','ru0'][band];if(t.r(x,y)<.1)k=SH[ID[k]];if(t.r(x,y)>.95)k='tw4';t.set(x,y,k);});
   let x=t.r(2,2)*16|0;for(let y=0;y<16;y++){t.set(x,y,'tw1');if(t.r(y,9)<.4)x++;}}),
 brick:mk((t,s)=>{t.each((x,y)=>{const row=y>>2,off=row%2?4:0;const mort=y%4===3||((x+off)%8)===7;
   let k=mort?'co2':(h3((x+off)>>3,row,s)<.25?'ru2':'ru1');if(!mort&&t.r(x,y)<.1)k='ru0';t.set(x,y,k);});}),
 timber:mk((t,s)=>{t.each((x,y)=>{let k=x%4===0?'br1':'br2';if(x%4===1&&t.r(x,y)<.4)k='br3';if(x%4!==0&&t.r(x,y)<.12)k='br1';t.set(x,y,k);});t.set(1,3,'co3');t.set(5,12,'co3');t.set(9,3,'co3');t.set(13,12,'co3');}),
 timberWin:mk((t,s)=>{t.each((x,y)=>t.set(x,y,x%4===0?'br1':(t.r(x,y)<.15?'br1':'br2')));const lit=s===1;t.rect(2,3,12,9,'br1');t.rect(3,4,10,7,lit?'br5':'tw1');
   for(let x=3;x<13;x++)for(let y=4;y<11;y++)if((x+y)%3===0||x===7||x===8&&y===7)t.set(x,y,lit?'br3':'br2');t.rect(2,12,12,1,'br3');}),
 roofTile:mk((t,s)=>{t.each((x,y)=>{const m=y%4,c=(x+(y>>2)*2)%4;let k=m===0?'tw3':m===3?'co0':'co1';if(c===0&&m!==0)k='co0';if(t.r(x,y)<.06)k='mo3';t.set(x,y,k);});}),
 roofTar:mk((t,s)=>{t.fill('co1');t.each((x,y)=>{const r=t.r(x,y);if(r<.2)t.set(x,y,'co2');else if(r>.96)t.set(x,y,'co3');if(vn(x/4,y/4,s+2)>.68)t.set(x,y,'mo2');});t.rect(0,15,16,1,'co0');}),
 rust:mk((t,s)=>{t.each((x,y)=>{let k=['ru1','ru2','ru1','ru0'][x%4];if(vn(x/5,y/5,s)>.62)k='br2';if(t.r(x,y)<.015)k='tw0';if(y===15)k='ru0';t.set(x,y,k);});}),
 ceramic:mk(cerW),pinkCer:mk(cerP),
 win:mk(windowFn(cerW,false)),winLit:mk(windowFn(cerW,true),2),ac:mk(acFn(cerW)),
 pwin:mk(windowFn(cerP,false)),pwinLit:mk(windowFn(cerP,true),2),pac:mk(acFn(cerP)),
 railBeam:mk((t,s)=>{concreteFn(t,s);t.rect(0,0,16,1,'br5');t.rect(0,1,16,1,'br4');t.rect(0,2,16,1,'br2');for(let x=3;x<16;x+=8)t.set(x,5,'co1');for(let y=6;y<16;y++)if(t.r(1,y)<.7)t.set(11,y,'co2');}),
 court:mk((t,s)=>{t.fill('mo3');t.each((x,y)=>{if(t.r(x,y)<.18)t.set(x,y,'mo2');if(vn(x/4,y/4,s+8)>.66)t.set(x,y,'co2');});if(s===0)t.rect(0,7,16,1,'tw6');if(s===2)t.rect(7,0,1,16,'tw6');}),
};
const TILE_DOC=[
 ['concrete','Concrete','all tiers'],['concreteMoss','Concrete, mossed','embankments, ledges'],['mossTop','Moss (top)','roofs, banks'],
 ['stairs','Stair treads (top)','Hotpot Stairs'],['silt','River silt (top)','The Silt'],['rock','Purple sandstone','cliffs, Stilt Row'],
 ['brick','Red brick','warehouses'],['timber','Timber plank','stilt houses, decks'],['timberWin','Lattice window','Stilt Row'],
 ['roofTile','Clay roof tile (top)','Stilt Row'],['roofTar','Tar roof (top)','flat roofs'],['rust','Corrugated rust','sheds, barges'],
 ['ceramic','White ceramic tile','tenement facades'],['pinkCer','Pink ceramic tile','90s facades'],['win','Window cage','facades'],
 ['winLit','Window cage, lit','facades'],['ac','AC unit + drip','facades'],['pwin','Window cage, pink','facades'],
 ['railBeam','Monorail beam','Line 2'],['court','Rooftop court (top)','Fog Crown']];

// ---------- buffer helpers ----------
// ---------- buffer helpers ----------
function buf(w,h){return {w,h,d:new Uint8Array(w*h)};}
function put(b,x,y,k){x|=0;y|=0;if(x<0||y<0||x>=b.w||y>=b.h)return;b.d[y*b.w+x]=typeof k==='string'?ID[k]:k;}
function get(b,x,y){x|=0;y|=0;if(x<0||y<0||x>=b.w||y>=b.h)return 0;return b.d[y*b.w+x];}
function rect(b,x,y,w,h,k){for(let j=y|0;j<(y+h|0);j++)for(let i=x|0;i<(x+w|0);i++)put(b,i,j,k);}
function line(b,x0,y0,x1,y1,k){x0|=0;y0|=0;x1|=0;y1|=0;const dx=Math.abs(x1-x0),dy=-Math.abs(y1-y0),sx=x0<x1?1:-1,sy=y0<y1?1:-1;let e=dx+dy;for(;;){put(b,x0,y0,k);if(x0===x1&&y0===y1)break;const e2=2*e;if(e2>=dy){e+=dy;x0+=sx;}if(e2<=dx){e+=dx;y0+=sy;}}}
function glow(b,cx,cy,r,amt=.8){for(let y=-r;y<=r;y++)for(let x=-r;x<=r;x++){const d=Math.sqrt(x*x+y*y)/r;if(d<1&&bay(cx+x,cy+y)<(1-d)*amt){const i=get(b,cx+x,cy+y);put(b,cx+x,cy+y,LT[i]);}}}
function spr(b,rows,map,x,y){rows.forEach((row,j)=>{for(let i=0;i<row.length;i++){const k=map[row[i]];if(k)put(b,x+i,y+j,k);}});}

// ---------- scene ----------
function sx(S,x){return Math.round(S.ox+x*S.T);}
function sy(S,y,z){return Math.round(S.oy-(y+z)*S.T);}
function fog(S,id,px,py,wy,wz){const F=S.fog;if(!F||EMI[id])return id;const f=clamp(F.a+(F.z-wz)*F.kz+wy*F.ky,0,F.max||.85);return f>bay(px,py)?ID[F.c]:id;}
function water(S,px,py,t){const seam=S.W*.55+Math.sin(py*.15+t*.6)*10+(vn(py/5,t*.4,3)-.5)*24;const green=px+(bay(px,py)-.5)*14>seam;
  const p=green?['mo1','mo2','mo3','tw4']:['br1','br2','br3','co4'];const w=Math.sin(px*.31+t*2+Math.sin(py*.9)*2)+Math.sin(py*1.4-t*1.6);
  return ID[w>1.62?p[3]:w>1.0?p[2]:(py%3===0&&w<-1.25)?p[0]:p[1]];}
function aptCell(name,cx,cy,seed){const p=name==='pinkapt';const r=h3(cx,cy,seed+3);return r<.38?(p?'pwin':'win'):r<.47?(p?'pwinLit':'winLit'):r<.57?(p?'pac':'ac'):(p?'pinkCer':'ceramic');}
function block(b,S,B,t){
  const T=S.T,x0=sx(S,B.x),x1=sx(S,B.x+B.w),zt=B.z+B.h,tTop=sy(S,B.y+B.d,zt),tBot=sy(S,B.y,zt),fBot=sy(S,B.y,B.z);
  const seed=B.seed||((B.x*31+B.y*17+B.z*7)|0);
  if(B.top)for(let py=Math.max(0,tTop);py<Math.min(b.h,tBot);py++)for(let px=Math.max(0,x0);px<Math.min(b.w,x1);px++){
    let id;if(B.top==='WATER')id=water(S,px,py,t);
    else{const v=(S.oy-py)-Math.round(zt*T),tv=15-(((v%16)+16)%16),cy=Math.floor(v/16),set=TILES[B.top];id=LT[set[(h3(px>>4,cy,seed)*set.length)|0][tv*16+(px&15)]];if(py===tBot-1)id=LT[id];}
    b.d[py*b.w+px]=fog(S,id,px,py,(S.oy-py)/T-zt,zt);}
  if(B.front){const fh=fBot-tBot;for(let py=Math.max(0,tBot);py<Math.min(b.h,fBot);py++)for(let px=Math.max(0,x0);px<Math.min(b.w,x1);px++){
    const v=py-tBot,tv=v&15,cy=v>>4;let name=B.front;if(name==='apt'||name==='pinkapt')name=aptCell(name,px>>4,cy,seed);
    const set=TILES[name];let id=set[(h3(px>>4,cy,seed+1)*set.length)|0][tv*16+(px&15)];const wz=zt-v/T;
    if(B.vines){const c=vn(px/3,seed,9);if(c<B.vines){const L=(h3(px,seed,6)*.6+.4)*fh*(1-c/B.vines)*.95;if(v<L)id=ID[v>=L-1?'mo4':(h3(px,v,7)<.3?'mo4':((px+v)%3?'mo2':'mo3'))];}}
    if(B.flood!==undefined){const d=wz-(B.z+B.flood);if(Math.abs(d)<.09)id=ID.mo1;else if(d<0){id=SH[id];if(h3(px,py,4)<.08)id=ID.mo3;}}
    if(v>=fh-2)id=SH[id];if(px===x0||px===x1-1)id=SH[id];
    b.d[py*b.w+px]=fog(S,id,px,py,B.y,wz);}}
}
function sky(b,S,t){const bands=S.sky.map(k=>ID[k]),n=bands.length,H=b.h*(S.skyH||1);
  for(let py=0;py<b.h;py++){const f=clamp(py/H,0,.999)*(n-1),i=Math.floor(f),fr=clamp((f-i-.25)/.5,0,1);
    for(let px=0;px<b.w;px++){let id=fr>bay(px,py)?bands[Math.min(n-1,i+1)]:bands[i];if(S.stars&&i===0&&h3(px,py,9)<S.stars)id=ID[h3(px,py,8)<.3?'tw7':'tw5'];b.d[py*b.w+px]=id;}}
  if(S.sun){const s=S.sun;for(let y=-s.r;y<=s.r;y++)for(let x=-s.r;x<=s.r;x++){if(x*x+y*y<=s.r*s.r){if(y>0&&(y%4===0||(y>s.r*.5&&y%3===0)))continue;put(b,s.x+x,s.y+y,y<-s.r*.3?s.k2||s.k:s.k);}}glow(b,s.x,s.y,s.r+10,.6);}}
function skyline(b,S){(S.skyline||[]).forEach((L,li)=>{let x=-4+(h3(li,1,L.seed)*8|0);while(x<b.w){const w=L.wmin+(h3(x,li,L.seed)*(L.wmax-L.wmin)|0),h=L.hmin+(h3(x,li+5,L.seed)*(L.hmax-L.hmin)|0),top=L.base-h;
  rect(b,x,top,w,b.h-top,L.c);if(L.win)for(let yy=top+2;yy<L.base;yy+=3)for(let xx=x+1;xx<x+w-1;xx+=2)if(h3(xx,yy,L.seed)<L.wd)put(b,xx,yy,L.win);
  if(h3(x,9,L.seed)<.25)line(b,x+(w>>1),top,x+(w>>1),top-3-(h3(x,3,L.seed)*6|0),L.c);if(L.roof&&h3(x,4,L.seed)<.3)rect(b,x+1,top-2,w-2,2,L.roof);x+=w+(h3(x,li+7,L.seed)*L.gap|0);}});}
function particles(b,S,t){const P=S.parts;for(let i=0;i<P.n;i++){const r1=h3(i,1,P.seed),r2=h3(i,2,P.seed),sp=.3+h3(i,3,P.seed)*.7;
  let x,y;if(P.dir<0){y=(r2*b.h-t*12*sp)%b.h;if(y<0)y+=b.h;}else{y=(r2*b.h+t*14*sp)%b.h;}x=(r1*b.w+Math.sin(t*sp+i)*6+(P.drift||0)*t)%b.w;if(x<0)x+=b.w;
  if(P.ymin!==undefined&&(y<P.ymin||y>P.ymax))continue;const on=P.blink?Math.sin(t*3*sp+i*2)>.2:true;if(!on)continue;const k=P.c[i%P.c.length];put(b,x,y,k);if(P.glow)glow(b,x|0,y|0,3,.7);}}

// ---------- props ----------
// ---------- extra tiles for the iso scenes ----------
function signFn(col){return (t,s)=>{t.fill('tw0');t.rect(0,0,16,1,'co1');t.rect(0,15,16,1,'co1');t.rect(0,0,1,16,'co1');t.rect(15,0,1,16,'co1');
  const g=(i,j)=>h3(i,j,s*13+5);let any=0;
  for(let j=0;j<3;j++)for(let i=0;i<3;i++){if(i<2&&g(i,j)<.5){t.rect(3+i*4,3+j*4,6,2,col);any++;}if(j<2&&g(i+5,j+5)<.5){t.rect(3+i*4,3+j*4,2,6,col);any++;}}
  if(any<3){t.rect(3,7,10,2,col);t.rect(7,3,2,10,col);}};}
TILES.signRose=mk(signFn('ne0'));TILES.signJade=mk(signFn('ne1'));TILES.signSodium=mk(signFn('br5'));TILES.signDead=mk(signFn('tw3'));
TILES.waterY=mk((t,s)=>{t.fill('br2');t.each((x,y)=>{if(Math.sin(x*.7+y*1.9+s*2)>.86)t.set(x,y,'br3');else if(t.r(x,y)<.06)t.set(x,y,'br1');});});
TILES.waterG=mk((t,s)=>{t.fill('mo2');t.each((x,y)=>{if(Math.sin(x*.7+y*1.9+s*2)>.86)t.set(x,y,t.r(x,y)<.2?'tw4':'mo3');else if(t.r(x,y)<.06)t.set(x,y,'mo1');});});
TILES.dark=mk((t,s)=>{t.fill('tw0');t.each((x,y)=>{if(t.r(x,y)<.08)t.set(x,y,'co0');});},1);
TILES.trainSide=mk((t,s)=>{t.fill('co5');t.rect(0,0,16,1,'tw7');t.rect(0,3,16,7,'co3');for(let x=1;x<16;x+=8)t.rect(x,4,6,5,'ne1');t.rect(0,11,16,2,'br4');t.rect(0,13,16,3,'co3');t.rect(15,1,1,15,'co4');},1);
TILES.railBeam=mk((t,s)=>{concreteFn(t,s);t.rect(0,0,16,1,'br4');t.rect(0,1,16,1,'br3');t.rect(0,2,16,1,'br2');for(let x=3;x<16;x+=8)t.set(x,5,'co1');for(let y=6;y<16;y++)if(t.r(1,y)<.7)t.set(11,y,'co2');});

// ---------- iso projection (Hades-style 3/4 view: walls on the diagonals) ----------
// screen X = ox + (x - y)·a, screen Y = oy + (x + y)·b - z·c ; closer = larger x + y + z·2b/c
let TPM=16,SPX=4,WPX=2;
const RGBF=[];KEYS.forEach((k,i)=>{const n=parseInt(HEX[k].slice(1),16);RGBF[i]=[(n>>16)/255,((n>>8)&255)/255,(n&255)/255];});
const FN=[null,[0,0,1],[1,0,0],[0,1,0],[.56,.56,.61]];
function proj(S,x,y,z){return [S.ox+(x-y)*S.a,S.oy+(x+y)*S.b-z*S.c];}
function frame(S){const n=S.W*S.H;return {alb:new Uint8Array(n).fill(NONE),dep:new Float32Array(n).fill(-1e9),wx:new Float32Array(n),wy:new Float32Array(n),wz:new Float32Array(n),nrm:new Uint8Array(n),own:new Int16Array(n).fill(-1)};}
function wr(F,i,id,d,x,y,z,n,own){if(id===NONE||d<=F.dep[i])return;F.dep[i]=d;F.alb[i]=id;F.wx[i]=x;F.wy[i]=y;F.wz[i]=z;F.nrm[i]=n;F.own[i]=own;}
function tex(name,u,v,seed,B){const tu=Math.floor(u*TPM),tv=Math.floor(v*TPM);
  if(name==='water'){const seam=B.seam+(vn(v*.7,1,3)-.5)*2.4,g=u+(bay(tu,tv)-.5)*.6>seam,set=TILES[g?'waterG':'waterY'];return set[(h3(Math.floor(u),Math.floor(v),seed)*set.length)|0][(tv&15)*16+(tu&15)];}
  const cu=Math.floor(u*TPM/16),cv=Math.floor(v*TPM/16);if(name==='apt'||name==='pinkapt')name=aptCell(name,cu,cv,seed);
  const set=TILES[name];return set[(h3(cu,cv,seed+1)*set.length)|0][(tv&15)*16+(tu&15)];}
function bbox(S,pts){let a=1e9,b=1e9,c=-1e9,d=-1e9;for(const p of pts){const q=proj(S,p[0],p[1],p[2]);a=Math.min(a,q[0]);c=Math.max(c,q[0]);b=Math.min(b,q[1]);d=Math.max(d,q[1]);}
  return [Math.max(0,Math.floor(a)),Math.max(0,Math.floor(b)),Math.min(S.W-1,Math.ceil(c)),Math.min(S.H-1,Math.ceil(d))];}
function sideMods(B,id,u,v,z,seed){
  if(B.vines){const col=Math.floor(u*TPM),c=vn(col/3,seed,9);if(c<B.vines){const L=(h3(col,seed,6)*.6+.4)*(B.z1-B.z0)*(1-c/B.vines)*.95,tv=Math.floor(v*TPM);
    if(v<L)id=ID[v>=L-1/TPM?'mo4':(h3(col,tv,7)<.3?'mo4':((col+tv)%3?'mo2':'mo3'))];}}
  if(B.flood!==undefined){const d=z-(B.z0+B.flood);if(Math.abs(d)<.06)id=ID.mo1;else if(d<0){id=SH[id];if(h3(Math.floor(u*TPM),Math.floor(v*TPM),4)<.08)id=ID.mo3;}}
  if(z-B.z0<2/TPM)id=SH[id];if(B.dark)id=SH[id];return id;}
function rasterBox(F,S,B,bi){const {x0,y0,z0,x1,y1,z1}=B,seed=B.seed!==undefined?B.seed:bi*7+3,W=S.W,a=S.a,b=S.b,c=S.c,k=2*b/c;
  if(B.top){const [ax,ay,bx,by]=bbox(S,[[x0,y0,z1],[x1,y0,z1],[x1,y1,z1],[x0,y1,z1]]);
    for(let py=ay;py<=by;py++){const q=(py+.5-S.oy+z1*c)/b;for(let px=ax;px<=bx;px++){const r=(px+.5-S.ox)/a,x=(q+r)/2,y=(q-r)/2;if(x<x0||x>x1||y<y0||y>y1)continue;
      const i=py*W+px,d=x+y+z1*k;if(d<=F.dep[i])continue;let id=LT[tex(B.top,x,y,seed,B)];if(x1-x<1.1/TPM||y1-y<1.1/TPM)id=LT[id];wr(F,i,id,d,x,y,z1,1,bi);}}}
  if(B.sx){const [ax,ay,bx,by]=bbox(S,[[x1,y0,z0],[x1,y1,z0],[x1,y1,z1],[x1,y0,z1]]);
    for(let py=ay;py<=by;py++)for(let px=ax;px<=bx;px++){const y=x1-(px+.5-S.ox)/a;if(y<y0||y>y1)continue;const z=((x1+y)*b-(py+.5-S.oy))/c;if(z<z0||z>z1)continue;
      const i=py*W+px,d=x1+y+z*k;if(d<=F.dep[i])continue;wr(F,i,sideMods(B,tex(B.sx,y,z1-z,seed,B),y,z1-z,z,seed),d,x1,y,z,2,bi);}}
  if(B.sy){const [ax,ay,bx,by]=bbox(S,[[x0,y1,z0],[x1,y1,z0],[x1,y1,z1],[x0,y1,z1]]);
    for(let py=ay;py<=by;py++)for(let px=ax;px<=bx;px++){const x=(px+.5-S.ox)/a+y1;if(x<x0||x>x1)continue;const z=((x+y1)*b-(py+.5-S.oy))/c;if(z<z0||z>z1)continue;
      const i=py*W+px,d=x+y1+z*k;if(d<=F.dep[i])continue;wr(F,i,sideMods(B,tex(B.sy,x,z1-z,seed+11,B),x,z1-z,z,seed+11),d,x,y1,z,3,bi);}}}
// billboard sprite: pixel art at P screen px per sprite pixel, standing at (x,y,z)
function rasterSprite(F,S,sp){const P=sp.p||SPX,rows=sp.rows,h=rows.length,w=rows[0].length;if(sp.hang){sp.z-=h*P/S.c;sp.hang=false;}const [ax,ay]=proj(S,sp.x,sp.y,sp.z),k=2*S.b/S.c,d=sp.x+sp.y+sp.z*k+(sp.dz||.3);
  const left=Math.round(ax-w*P/2),top=Math.round(ay-h*P);
  for(let j=0;j<h;j++){const row=rows[j];for(let i=0;i<w;i++){const key=sp.map[row[i]];if(!key)continue;const id=ID[key],zz=sp.z+(h-j)*P/S.c;
    for(let yy=0;yy<P;yy++)for(let xx=0;xx<P;xx++){const px=left+i*P+xx,py=top+j*P+yy;if(px<0||py<0||px>=S.W||py>=S.H)continue;wr(F,py*S.W+px,id,d,sp.x,sp.y,zz,4,-2);}}}}
function rasterWire(F,S,w){const n=600,k=2*S.b/S.c,[p,q]=w.pts;for(let i=0;i<=n;i++){const s=i/n,x=p[0]+(q[0]-p[0])*s,y=p[1]+(q[1]-p[1])*s,z=p[2]+(q[2]-p[2])*s-w.sag*4*s*(1-s),[X,Y]=proj(S,x,y,z);
  for(let yy=0;yy<WPX;yy++)for(let xx=0;xx<WPX;xx++){const px=Math.round(X)+xx,py=Math.round(Y)+yy;if(px<0||py<0||px>=S.W||py>=S.H)continue;wr(F,py*S.W+px,ID[w.c||'tw0'],x+y+z*k+.05,x,y,z,4,-3);}}}
function wirePoint(w,s){const [p,q]=w.pts;return [p[0]+(q[0]-p[0])*s,p[1]+(q[1]-p[1])*s,p[2]+(q[2]-p[2])*s-w.sag*4*s*(1-s)];}

// ---------- sprite makers ----------
const SPR={
 player:{rows:['..aaa..','.aaaaa.','.abbba.','.abcba.','..ddd..','.ddddd.','ddeeedd','.deeed.','.ddddd.','..d.d..','..d.d..','.ff.ff.'],map:{a:'tw4',b:'tw7',c:'tw0',d:'tw3',e:'br5',f:'tw1'}},
 grunt:{rows:['..aaaaa..','.abbbbba.','abcbbbcba','abbbbbbba','abbdddbba','abbbbbbba','.abbbbba.','..a...a..','.aa...aa.'],map:{a:'ru0',b:'ru1',c:'ne0',d:'tw0'}},
 flyer:{rows:['a.......a','aa.bbb.aa','.abbcbba.','..bbbbb..','...bdb...','....b....'],map:{a:'tw2',b:'tw4',c:'ne0',d:'tw1'}},
 lanternLit:{rows:['..e..','.ccc.','aaaaa','abaaa','abaaa','aaaaa','.ccc.','..d..'],map:{a:'ru2',b:'br5',c:'br3',d:'br4',e:'co1'}},
 lanternDead:{rows:['..e..','.ccc.','aaaaa','abaaa','abaaa','aaaaa','.ccc.','..d..'],map:{a:'ru1',b:'ru2',c:'ru0',d:'br2',e:'co1'}},
 dish:{rows:['..aaa.','.abbba','abbbba','abbba.','.aaa..','..c...','.ccc..'],map:{a:'co2',b:'co4',c:'co1'}},
 table:{rows:['.aaaaaaaa.','abbbbbbbba','abbcccbbba','abbbbbbbba','.dddddddd.','.e......e.','.e......e.'],map:{a:'ru1',b:'mo2',c:'ru2',d:'ru0',e:'co1'}},
 stool:{rows:['.aa.','abba','abba','.cc.'],map:{a:'co2',b:'tw3',c:'co1'}},
 cablecar:{rows:['.....e......','.....e......','..bbbbbbbb..','.bccccccccb.','bcdfdfdfdfcb','bcdfdfdfdfcb','bccccccccccb','.bbbbbbbbbb.'],map:{b:'ru0',c:'ru1',d:'tw1',f:'br5',e:'co0'}},
 scooter:{rows:['......aa..','.....a....','..bbbba...','.bbbbbbb..','cbbbbbbbc.','cdc...cdc.','.c.....c..'],map:{a:'co2',b:'ru1',c:'tw0',d:'co3'}},
 banner:{rows:['aaaaaa','.bbbb.','.bccb.','.bbbb.','.bccb.','.bbbb.','.bccb.','.bbbb.','.bccb.','.bbbb.','..bb..'],map:{a:'br2',b:'ru1',c:'br4'}},
};
const FOL={moss:['mo2','mo3','mo4','mo5'],leaf:['le0','le1','le2','le3'],ginkgo:['br2','br3','br4','br5'],blossom:['bl0','bl1','bl2','bl3'],wisteria:['le0','le1','le2','le3'],willow:['le0','le1','le2','le3'],maple:['ru0','ru1','ru2','pe1']};
const STRAND={wisteria:['pa0','bl1','pa1'],willow:['le1','le2','le1']};
function treeSpr(seed,w=26,h=30,style='moss'){const f=FOL[style]||FOL.moss,rows=[],cw=w/2,ch=h*.36,droop=STRAND[style];const grid=[];
  for(let j=0;j<h;j++){const row=[];for(let i=0;i<w;i++){const dx=(i-cw+.5)/cw,dy=(j-ch)/ch,n=vn(i/3.5,j/3.5,seed),inC=dx*dx+dy*dy<.7+n*.5&&j<h*.7;
    let c='.';if(inC){const v=n-dy*.35;c=v>.85?'d':v>.6?'c':v>.35?'b':'a';}else if(j>=h*.45&&(i===Math.floor(cw)||i===Math.floor(cw)-1))c=i===Math.floor(cw)?'u':'t';
    else if(!droop&&j>=h*.5&&j<h*.85&&h3(i,7,seed)<.12&&Math.abs(i-cw)<cw*.8)c='t';row.push(c);}grid.push(row);}
  if(droop)for(let i=0;i<w;i++){let last=-1;for(let j=0;j<h;j++)if('abcd'.includes(grid[j][i]))last=j;if(last<0||h3(i,3,seed)<.25)continue;const L=Math.floor(h*(.15+h3(i,4,seed)*.4));
    for(let j=last+1;j<Math.min(h,last+1+L);j++)if(grid[j][i]==='.'||grid[j][i]==='t')grid[j][i]=j===last+L?'g':(j%3?'e':'f');}
  for(const r of grid)rows.push(r.join(''));const map={a:f[0],b:f[1],c:f[2],d:f[3],t:style==='blossom'?'tw2':'br1',u:style==='blossom'?'tw1':'br0'};if(droop){map.e=droop[0];map.f=droop[1];map.g=droop[2];}return {rows,map};}
const BUSH={moss:['mo2','mo3','mo4'],leaf:['le0','le1','le2'],blossom:['le1','bl1','bl2'],hydrangea:['le0','pa1','pa2'],flowers:['le1','le2','bl3'],ginkgo:['br2','br3','br4'],reeds:['mo3','br3','mo4']};
function bushSpr(seed,w=12,h=6,style='moss'){const f=BUSH[style]||BUSH.moss,rows=[];for(let j=0;j<h;j++){let r='';for(let i=0;i<w;i++){const dx=(i-w/2+.5)/(w/2),dy=(j-h+.5)/h,n=h3(i,j,seed);
  if(style==='reeds'){r+=(h3(i,0,seed)<.45&&j>h*h3(i,1,seed)*.8)?(n>.7?'c':n>.3?'b':'a'):'.';continue;}r+=(dx*dx+dy*dy<.85+n*.3)?(n>.7?'c':n>.35?'b':'a'):'.';}rows.push(r);}return {rows,map:{a:f[0],b:f[1],c:f[2]}};}
function antennaSpr(h=40){const rows=[];for(let j=0;j<h;j++){let r='....a....';if(j===0)r='....l....';else if(j===4||j===10)r='.aaaaaaa.';else if(j===16)r='..aaaaa..';rows.push(r);}return {rows,map:{a:'co1',l:'ne0'}};}
function lampSpr(h=36){const rows=['.llll.','aaaaaa','...a..'];for(let j=0;j<h;j++)rows.push(j>h-3?'..aaa.':'...a..');return {rows,map:{a:'co1',l:'br5'}};}
function hoopSpr(){const rows=['aaaaaaaaaaaa','abbbbbbbbbba','abbccccccbba','abbcbbbbcbba','abbbbbbbbbba','aaaaaaaaaaaa','...dddddd...','....e.e.e...','.....e.e....','.....aa.....'];for(let j=0;j<20;j++)rows.push('.....aa.....');return {rows,map:{a:'co2',b:'co5',c:'tw5',d:'ru2',e:'co4'}};}
function clothSpr(seed){const w=3+(h3(1,1,seed)*3|0),h=4+(h3(2,2,seed)*4|0),k='abcdef'[(h3(3,3,seed)*6)|0],rows=[];for(let j=0;j<h;j++)rows.push((j===h-1?'z':k).repeat(w));
  return {rows,map:{a:'tw5',b:'co4',c:'ru1',d:'br3',e:'mo4',f:'tw6',z:'tw2'}};}

// ---------- light pass ----------
function rayHits(S,ox,oy,oz,dx,dy,dz){for(const B of S.boxes){if(B.noShadow)continue;let t0=.001,t1=1e9;
  if(Math.abs(dx)<1e-9){if(ox<B.x0||ox>B.x1)continue;}else{let ta=(B.x0-ox)/dx,tb=(B.x1-ox)/dx;if(ta>tb){const q=ta;ta=tb;tb=q;}if(ta>t0)t0=ta;if(tb<t1)t1=tb;if(t0>t1)continue;}
  if(Math.abs(dy)<1e-9){if(oy<B.y0||oy>B.y1)continue;}else{let ta=(B.y0-oy)/dy,tb=(B.y1-oy)/dy;if(ta>tb){const q=ta;ta=tb;tb=q;}if(ta>t0)t0=ta;if(tb<t1)t1=tb;if(t0>t1)continue;}
  {let ta=(B.z0-oz)/dz,tb=(B.z1-oz)/dz;if(ta>tb){const q=ta;ta=tb;tb=q;}if(ta>t0)t0=ta;if(tb<t1)t1=tb;if(t0>t1)continue;}return true;}return false;}
function boxGrid(S,pad){const cs=2;let x0=1e9,y0=1e9,x1=-1e9,y1=-1e9,zmax=-1e9;for(const B of S.boxes){x0=Math.min(x0,B.x0-pad);y0=Math.min(y0,B.y0-pad);x1=Math.max(x1,B.x1+pad);y1=Math.max(y1,B.y1+pad);zmax=Math.max(zmax,B.z1);}
  const nx=Math.ceil((x1-x0)/cs)+1,ny=Math.ceil((y1-y0)/cs)+1,cells=Array.from({length:nx*ny},()=>[]);
  S.boxes.forEach((B,i)=>{const a=Math.floor((B.x0-pad-x0)/cs),b=Math.floor((B.x1+pad-x0)/cs),c=Math.floor((B.y0-pad-y0)/cs),d=Math.floor((B.y1+pad-y0)/cs);for(let gy=c;gy<=d;gy++)for(let gx=a;gx<=b;gx++)cells[gy*nx+gx].push(i);});
  return {cs,x0,y0,nx,ny,cells,zmax,seen:new Int32Array(S.boxes.length),stamp:0};}
function cellOf(G,x,y){const gx=Math.floor((x-G.x0)/G.cs),gy=Math.floor((y-G.y0)/G.cs);return gx<0||gy<0||gx>=G.nx||gy>=G.ny?null:G.cells[gy*G.nx+gx];}
function slab(B,ox,oy,oz,dx,dy,dz){let t0=.001,t1=1e9;
  if(Math.abs(dx)<1e-9){if(ox<B.x0||ox>B.x1)return false;}else{let ta=(B.x0-ox)/dx,tb=(B.x1-ox)/dx;if(ta>tb){const q=ta;ta=tb;tb=q;}if(ta>t0)t0=ta;if(tb<t1)t1=tb;if(t0>t1)return false;}
  if(Math.abs(dy)<1e-9){if(oy<B.y0||oy>B.y1)return false;}else{let ta=(B.y0-oy)/dy,tb=(B.y1-oy)/dy;if(ta>tb){const q=ta;ta=tb;tb=q;}if(ta>t0)t0=ta;if(tb<t1)t1=tb;if(t0>t1)return false;}
  let ta=(B.z0-oz)/dz,tb=(B.z1-oz)/dz;if(ta>tb){const q=ta;ta=tb;tb=q;}if(ta>t0)t0=ta;if(tb<t1)t1=tb;return t0<=t1;}
function rayGrid(S,G,ox,oy,oz,dx,dy,dz){const st=++G.stamp,hxy=Math.hypot(dx,dy),L=dz>0?Math.min(80,(G.zmax-oz)/dz*hxy):80,step=G.cs*.5,n=Math.ceil(L/step)+1,ux=hxy>1e-6?dx/hxy:0,uy=hxy>1e-6?dy/hxy:0;
  for(let k=0;k<=n;k++){const c=cellOf(G,ox+ux*k*step,oy+uy*k*step);if(!c)continue;for(const i of c){if(G.seen[i]===st)continue;G.seen[i]=st;const B=S.boxes[i];if(B.noShadow||B.z1<oz)continue;if(slab(B,ox,oy,oz,dx,dy,dz))return true;}}return false;}
function blurF(a,W,H,r,mask){const tmp=new Float32Array(a.length);for(let pass=0;pass<2;pass++){
  for(let y=0;y<H;y++){let acc=0,cnt=0;const row=y*W;for(let x=-r;x<W;x++){const xa=x+r,xs=x-r-1;if(xa<W&&mask[row+xa]){acc+=a[row+xa];cnt++;}if(xs>=0&&mask[row+xs]){acc-=a[row+xs];cnt--;}if(x>=0)tmp[row+x]=cnt?acc/cnt:a[row+x];}}
  for(let x=0;x<W;x++){let acc=0,cnt=0;for(let y=-r;y<H;y++){const ya=y+r,ys=y-r-1;if(ya<H&&mask[ya*W+x]){acc+=tmp[ya*W+x];cnt++;}if(ys>=0&&mask[ys*W+x]){acc-=tmp[ys*W+x];cnt--;}if(y>=0)a[y*W+x]=cnt?acc/cnt:tmp[y*W+x];}}}}
function renderIso(S){TPM=S.tpm||16;SPX=S.spx||4;WPX=S.wpx||2;const F=frame(S),W=S.W,H=S.H,n=W*H;S.boxes.forEach((B,i)=>rasterBox(F,S,B,i));
  const sprites=S.sprites.map(s=>{const base=SPR[s.k]||(s.k==='tree'?treeSpr(s.seed||3,s.w,s.h,s.style):s.k==='bush'?bushSpr(s.seed||2,s.w,s.h,s.style):s.k==='antenna'?antennaSpr(s.h):s.k==='lamp'?lampSpr(s.h):s.k==='hoop'?hoopSpr():s.k==='cloth'?clothSpr(s.seed||1):null);return Object.assign({},base,s);});
  (S.wires||[]).forEach(w=>{rasterWire(F,S,w);(w.hang||[]).forEach((hg,j)=>{const [x,y,z]=wirePoint(w,hg.s);sprites.push(Object.assign({},hg.k==='cloth'?clothSpr(j*7+(w.seed||1)):SPR[hg.k],{x,y,z,hang:true,dz:.1}));});});
  sprites.forEach(sp=>rasterSprite(F,S,sp));
  const L=S.sun.dir,ll=Math.hypot(L[0],L[1],L[2]),lx=L[0]/ll,ly=L[1]/ll,lz=L[2]/ll;
  const sh=new Float32Array(n),mask=new Uint8Array(n),GS=boxGrid(S,0),GA=boxGrid(S,2.2);
  for(let i=0;i<n;i++){if(F.alb[i]===NONE)continue;mask[i]=1;const N=FN[F.nrm[i]],nd=N[0]*lx+N[1]*ly+N[2]*lz;if(nd<=0&&F.nrm[i]!==4){sh[i]=0;continue;}
    sh[i]=rayGrid(S,GS,F.wx[i]+N[0]*.03,F.wy[i]+N[1]*.03,F.wz[i]+N[2]*.03+.01,lx,ly,lz)?0:1;}
  blurF(sh,W,H,S.soft||4,mask);
  const blobs=sprites.filter(s=>s.shadow).map(s=>({x:s.x-lx/lz*s.shadow*.6,y:s.y-ly/lz*s.shadow*.6,z:s.z,r:s.shadow}));
  const out=new Uint32Array(n),emi=new Uint32Array(n),amb=S.amb,sc=S.sun.col,fg=S.fog;
  for(let i=0;i<n;i++){const id=F.alb[i];if(id===NONE)continue;const x=F.wx[i],y=F.wy[i],z=F.wz[i],nr=F.nrm[i],N=FN[nr],al=RGBF[id];let r,g,b;
    if(EMI[id]){r=al[0]*1.12;g=al[1]*1.12;b=al[2]*1.12;emi[i]=RGBA[id];}
    else{let ao=1;if(nr!==4){let occ=0;const cand=cellOf(GA,x,y)||[];for(let ci=0;ci<cand.length;ci++){const bi=cand[ci];if(bi===F.own[i])continue;const B=S.boxes[bi];
        const qx=x<B.x0?B.x0:x>B.x1?B.x1:x,qy=y<B.y0?B.y0:y>B.y1?B.y1:y,qz=z<B.z0?B.z0:z>B.z1?B.z1:z,vx=qx-x,vy=qy-y,vz=qz-z;if(vx*N[0]+vy*N[1]+vz*N[2]<-.02)continue;
        const d=Math.sqrt(vx*vx+vy*vy+vz*vz);if(d<2.2)occ+=(S.aoK||.42)*Math.exp(-d*2.4);}
      if(nr===1)for(const bl of blobs){if(Math.abs(z-bl.z)>.4)continue;const d=Math.hypot(x-bl.x,y-bl.y)/bl.r;if(d<1)occ+=.5*(1-d*d);}
      ao=Math.max(S.aoMin||.28,1-occ);}
      let nd=N[0]*lx+N[1]*ly+N[2]*lz;if(nr===4)nd=.55+.3*nd;nd=Math.max(0,nd)*sh[i];
      let lr=amb[0]*ao+sc[0]*nd,lg=amb[1]*ao+sc[1]*nd,lb=amb[2]*ao+sc[2]*nd;
      for(const P of S.lights){const vx=P.x-x,vy=P.y-y,vz=P.z-z,d2=vx*vx+vy*vy+vz*vz,d=Math.sqrt(d2)+1e-6;if(d>P.r*2.6)continue;
        let pd=(vx*N[0]+vy*N[1]+vz*N[2])/d;pd=nr===4?.6+.4*pd:pd;if(pd<=0)continue;const f=P.i*pd/(1+d2/(P.r*P.r)*3)*(1-d/(P.r*2.6))*Math.sqrt(ao);
        lr+=P.c[0]*f;lg+=P.c[1]*f;lb+=P.c[2]*f;}
      if(S.retro){const R=S.retro,px=i%W,py=(i/W)|0,lum=Math.max(.04,lr*.3+lg*.5+lb*.2);let st=Math.floor(Math.log2(lum)*R.k+R.bias+bay(px,py));st=Math.max(-5,Math.min(2,st));let id2=id;
        while(st<0){id2=SH[id2];st++;}while(st>0){id2=LT[id2];st--;}const c2=RGBF[id2],tm=R.tint;r=c2[0]*(1-tm+tm*lr/lum);g=c2[1]*(1-tm+tm*lg/lum);b=c2[2]*(1-tm+tm*lb/lum);}
      else{r=al[0]*lr;g=al[1]*lg;b=al[2]*lb;}}
    if(fg){let f=Math.min(fg.max,Math.max(0,fg.a+(fg.z-z)*fg.kz+(fg.d0-(x+y))*fg.kd));if(S.retro)f=Math.floor(f*4+bay(i%W,(i/W)|0))/4;r+=(fg.c[0]-r)*f;g+=(fg.c[1]-g)*f;b+=(fg.c[2]-b)*f;}
    if(!S.retro){r=r/(1+r*.22)*1.22;g=g/(1+g*.22)*1.22;b=b/(1+b*.22)*1.22;}
    out[i]=(0xff000000|(Math.min(255,b*255)<<16)|(Math.min(255,g*255)<<8)|Math.min(255,r*255))>>>0;}
  return {out,emi,W,H};}

// ---------- tier scenes: 960x540, 1 m = 96 px across the diagonal ----------
const rgb=h=>{const n=parseInt(h.slice(1),16);return [(n>>16)/255,((n>>8)&255)/255,(n&255)/255];};
const WARM=rgb('#ffc27a'),ROSE=rgb('#e07aa0'),JADE=rgb('#74d1bd'),SODIUM=rgb('#ffb45c');
const base={W:960,H:540,a:48,b:24,c:44,ox:480};
const stairsBoxes=Array.from({length:10},(_,k)=>({x0:0,y0:k*.9,x1:6.5,y1:(k+1)*.9,z0:-1,z1:(9-k)*.36,top:'stairs',sx:'concrete',sy:'concrete',seed:40+k}));
const ISO=[
{...base,id:'silt',oy:120,
 bg:{stops:[[0,'#1e1830'],[.5,'#2d2442'],[1,'#2a3f2e']],skyline:[{c:'tw2',base:60,hmin:14,hmax:44,wmin:8,wmax:18,gap:5,win:'br3',wd:.06,seed:3}]},
 sun:{dir:[-.35,-.45,.82],col:[.34,.42,.4]},amb:[.46,.46,.56],soft:5,
 fog:{c:rgb('#33503e'),a:.04,z:.6,kz:.16,d0:4,kd:.03,max:.62},
 boxes:[
  {x0:-2,y0:-2,x1:0,y1:14,z0:-1,z1:4.4,top:'concreteMoss',sx:'concrete',sy:'concrete',vines:.32,flood:2.1},
  {x0:0,y0:-2,x1:5,y1:0,z0:-1,z1:3.4,top:'mossTop',sx:'brick',sy:'brick',vines:.45,flood:1.3},
  {x0:5,y0:-3,x1:12,y1:0,z0:-1,z1:6.5,top:'roofTar',sx:'pinkapt',sy:'pinkapt',vines:.2,flood:1.3},
  {x0:0,y0:0,x1:13,y1:4,z0:-1,z1:.25,top:'silt',sx:'concreteMoss',sy:'concreteMoss'},
  {x0:0,y0:4,x1:15,y1:15,z0:-2,z1:-.35,top:'water',seam:6,noShadow:true},
  {x0:1.2,y0:5.6,x1:6.2,y1:7.8,z0:-.9,z1:.45,top:'timber',sx:'rust',sy:'rust',flood:.7},
  {x0:1.9,y0:6,x1:3.9,y1:7.4,z0:.45,z1:1.6,top:'roofTar',sx:'rust',sy:'rust'},
  {x0:8,y0:3.4,x1:8.45,y1:3.85,z0:.25,z1:.8,top:'rust',sx:'rust',sy:'rust'},{x0:5.5,y0:3.4,x1:5.95,y1:3.85,z0:.25,z1:.8,top:'rust',sx:'rust',sy:'rust'},
  {x0:9.2,y0:1,x1:10.2,y1:2,z0:.25,z1:1.1,top:'timber',sx:'timber',sy:'timber'},{x0:10.3,y0:1.3,x1:11,y1:2,z0:.25,z1:.8,top:'timber',sx:'timber',sy:'timber'},
  {x0:6.3,y0:0,x1:7.3,y1:.22,z0:2.5,z1:5.5,top:'concrete',sx:'concrete',sy:'signJade'}],
 sprites:[{k:'tree',x:-1,y:4,z:4.4,seed:7,shadow:1.3},{k:'bush',x:2,y:-1,z:3.4,seed:4},{k:'bush',x:-1,y:9,z:4.4,seed:8},
  {k:'lanternLit',x:2.9,y:7.5,z:1.6,hang:true},{k:'lanternDead',x:5.2,y:0.3,z:2.4},
  {k:'player',x:4.6,y:2,z:.25,shadow:.4},{k:'grunt',x:9.2,y:2.6,z:.25,shadow:.5},{k:'bush',x:12,y:3.3,z:.25,seed:9}],
 wires:[{pts:[[8,0,6.3],[-.2,9,4.3]],sag:.9,c:'tw0'}],
 lights:[{x:2.9,y:7.8,z:1.2,c:WARM,i:2,r:2.8,flick:true},{x:6.8,y:.7,z:4,c:JADE,i:1.3,r:2.8},{x:4.8,y:2.3,z:1,c:JADE,i:.6,r:1.4}],
 fx:{mist:{c:'90,130,105',a:.22},parts:[{kind:'firefly',n:26,box:[0,0,12,9,.3,3],c:'170,220,160'}],sparkle:{box:[0,4,13,13,-.35],c:'200,210,170'},trace:{from:[4.9,2,.85],to:[9.2,2.6,.75]},grade:{c:'40,70,60',a:.12}}},
{...base,id:'stilt',oy:190,
 bg:{stops:[[0,'#433457'],[.45,'#94683a'],[.62,'#d6b26a'],[1,'#5e4a6e']],sun:{x:800,y:120,r:38,col:'#ecd79a'},skyline:[{c:'tw3',base:118,hmin:6,hmax:26,wmin:8,wmax:16,gap:3,win:'br4',wd:.06,seed:8,roof:'tw4'}]},
 sun:{dir:[.72,-.42,.48],col:[1.0,.72,.45]},amb:[.42,.34,.5],soft:4,
 fog:{c:rgb('#5e4a6e'),a:-.05,z:-.5,kz:.16,d0:3,kd:.015,max:.85},
 boxes:[
  {x0:-3,y0:-3,x1:0,y1:14,z0:-6,z1:5,top:'mossTop',sx:'rock',sy:'rock',vines:.35},
  {x0:-2.6,y0:2,x1:-.3,y1:4.6,z0:5,z1:7.2,top:'roofTile',sx:'timberWin',sy:'timberWin'},
  {x0:-2.6,y0:6,x1:-.4,y1:8,z0:5,z1:6.6,top:'roofTile',sx:'timber',sy:'timberWin'},
  {x0:0,y0:-2.5,x1:3,y1:1.2,z0:0,z1:3,top:'roofTile',sx:'timber',sy:'timberWin'},
  {x0:3.4,y0:-2.5,x1:6.6,y1:1,z0:0,z1:3.8,top:'roofTile',sx:'timber',sy:'timberWin',vines:.12},
  {x0:3.8,y0:-2.5,x1:6.2,y1:0,z0:3.8,z1:5.4,top:'roofTile',sx:'timberWin',sy:'timberWin'},
  {x0:7,y0:-2.5,x1:10.5,y1:1.3,z0:0,z1:2.8,top:'roofTile',sx:'timber',sy:'timberWin'},
  {x0:10.9,y0:-2.5,x1:13,y1:.8,z0:0,z1:3.4,top:'roofTile',sx:'timber',sy:'timberWin'},
  {x0:0,y0:0,x1:13,y1:7,z0:-.25,z1:0,top:'timber',sx:'timber',sy:'timber'},
  ...[0.4,2.6,4.8,7,9.2,11.4].map(x=>({x0:x,y0:6.7,x1:x+.25,y1:6.95,z0:-7,z1:-.25,sx:'timber',sy:'timber'})),
  {x0:9,y0:2.2,x1:9.7,y1:2.9,z0:0,z1:.8,top:'rust',sx:'rust',sy:'rust'},{x0:9.9,y0:2.5,x1:10.5,y1:3.1,z0:0,z1:.7,top:'rust',sx:'rust',sy:'rust'}],
 sprites:[{k:'tree',x:-1.5,y:10,z:5,seed:2,w:30,h:34,shadow:1.5},{k:'bush',x:-1,y:12,z:5,seed:5},
  {k:'lanternDead',x:1,y:1.45,z:2.1},{k:'lanternLit',x:2.4,y:1.45,z:2.1},{k:'lanternLit',x:4.5,y:1.25,z:2.9},{k:'lanternDead',x:6,y:1.25,z:2.9},
  {k:'lanternLit',x:8.2,y:1.55,z:1.9},{k:'lanternDead',x:9.8,y:1.55,z:1.9},{k:'lanternLit',x:-.2,y:3,z:6.3},
  {k:'banner',x:7.2,y:1.45,z:.9},{k:'banner',x:11.2,y:1,z:1.4},{k:'bush',x:12,y:5.8,z:0,seed:6},
  {k:'player',x:5,y:4,z:0,shadow:.35},{k:'flyer',x:9,y:5,z:1.1,shadow:.4}],
 wires:[{pts:[[14,-6,10],[-3,4,9]],sag:1.4,c:'tw1',hang:[{k:'cablecar',s:.38}]}],
 lights:[{x:2.4,y:1.7,z:2.4,c:WARM,i:1.9,r:2.6,flick:true},{x:4.5,y:1.5,z:3.2,c:WARM,i:1.9,r:2.6},{x:8.2,y:1.8,z:2.2,c:WARM,i:1.9,r:2.6,flick:true},{x:0,y:3,z:6.6,c:WARM,i:1.2,r:2},{x:5.2,y:4.3,z:.7,c:JADE,i:.5,r:1.3}],
 fx:{rays:{c:'255,205,140',from:[860,40],n:6,a:.16},mist:{c:'150,120,160',a:.16,low:true},parts:[{kind:'leaf',n:16,box:[-2,-2,12,8,1,6],c:'160,150,90'}],trace:{from:[5.25,4,.5],to:[9,5,1.5]},grade:{c:'240,180,110',a:.1}}},
{...base,id:'stairs',oy:175,
 bg:{stops:[[0,'#120e1c'],[1,'#2d2442']],stars:true},
 sun:{dir:[-.4,-.25,.88],col:[.24,.26,.4]},amb:[.3,.27,.44],soft:4,
 fog:{c:rgb('#2d2442'),a:-.1,z:0,kz:.05,d0:2,kd:.035,max:.5},
 boxes:[
  {x0:-3,y0:-3,x1:0,y1:15,z0:-1,z1:9,top:'roofTar',sx:'pinkapt',sy:'pinkapt',vines:.25,seed:11},
  {x0:0,y0:-3,x1:13,y1:0,z0:-1,z1:9.5,top:'roofTar',sx:'apt',sy:'apt',vines:.18,seed:61},
  ...stairsBoxes,
  {x0:6.5,y0:0,x1:13,y1:14,z0:-1,z1:2,top:'roofTar',sx:'apt',sy:'apt',seed:23},
  {x0:6.5,y0:0,x1:6.8,y1:14,z0:2,z1:2.45,top:'concrete',sx:'concrete',sy:'concrete'},
  {x0:0,y0:1.5,x1:.25,y1:2.5,z0:3.6,z1:7.6,top:'concrete',sx:'signRose',sy:'concrete'},
  {x0:0,y0:5.6,x1:.25,y1:6.6,z0:2.4,z1:5.4,top:'concrete',sx:'signJade',sy:'concrete'},
  {x0:1.6,y0:0,x1:5.6,y1:.25,z0:4.6,z1:5.6,top:'concrete',sx:'concrete',sy:'signSodium'},
  {x0:8,y0:0,x1:11,y1:.25,z0:3.2,z1:4.2,top:'concrete',sx:'concrete',sy:'signDead'},
  {x0:10.5,y0:6,x1:12,y1:7.5,z0:2,z1:2.5,top:'mossTop',sx:'brick',sy:'brick'}],
 sprites:[{k:'table',x:9,y:3.6,z:2,shadow:.6},{k:'stool',x:8.2,y:4,z:2},{k:'stool',x:9.8,y:3.4,z:2},
  {k:'bush',x:11.2,y:6.8,z:2.5,seed:3,w:16,h:8},{k:'tree',x:11.3,y:7,z:2.5,seed:12,w:22,h:26,shadow:1},{k:'bush',x:7.5,y:10,z:2.45,seed:4},
  {k:'lanternLit',x:3.4,y:3.2,z:4.4},{k:'player',x:3.5,y:5.8,z:1.08,shadow:.35},{k:'grunt',x:3,y:1.3,z:2.88,shadow:.45},{k:'grunt',x:4.8,y:2.2,z:2.52,shadow:.45}],
 wires:[{pts:[[0,4,6.6],[6.8,4.4,4.6]],sag:.5,c:'co1',seed:3,hang:[{k:'cloth',s:.18},{k:'cloth',s:.34},{k:'cloth',s:.5},{k:'cloth',s:.66},{k:'cloth',s:.82}]},
  {pts:[[0,3,8],[6.8,2,5]],sag:.9},{pts:[[0,3.3,7.6],[6.8,2.6,5.4]],sag:1.3},{pts:[[0,8,6],[6.8,7,4.2]],sag:.7}],
 lights:[{x:.5,y:2,z:5.6,c:ROSE,i:1.7,r:3,flick:true},{x:.5,y:6.1,z:3.9,c:JADE,i:1.5,r:2.8},{x:3.6,y:2.4,z:5.2,c:SODIUM,i:.8,r:2.2,flick:true},{x:3.4,y:3.5,z:4.1,c:WARM,i:1.2,r:2},{x:9,y:3.8,z:2.5,c:rgb('#ff8a5c'),i:1.1,r:1.6},{x:3.7,y:6,z:1.6,c:JADE,i:.5,r:1.3}],
 fx:{steam:[[9,3.6,2.4]],mist:{c:'70,55,100',a:.18},parts:[{kind:'dust',n:30,box:[0,0,7,9,1,6],c:'230,160,190'}],trace:{from:[3.75,5.8,1.55],to:[3,1.3,3.3]},grade:{c:'120,60,140',a:.1}}},
{...base,id:'line2',oy:210,
 bg:{stops:[[0,'#1e1830'],[.5,'#5e4a6e'],[1,'#a08aa0']],skyline:[{c:'tw3',base:120,hmin:30,hmax:90,wmin:10,wmax:20,gap:5,win:'br4',wd:.05,seed:12},{c:'tw4',base:140,hmin:14,hmax:40,wmin:12,wmax:26,gap:3,win:'br5',wd:.03,seed:13}]},
 sun:{dir:[.78,-.3,.42],col:[.62,.5,.52]},amb:[.44,.4,.56],soft:4,
 fog:{c:rgb('#7d6585'),a:-.1,z:0,kz:.04,d0:2,kd:.05,max:.6},
 boxes:[
  {x0:-4,y0:-4,x1:0,y1:15,z0:-1,z1:11,top:'roofTar',sx:'apt',sy:'apt',vines:.15,seed:71},
  {x0:5,y0:-3,x1:12,y1:-.5,z0:-1,z1:4,top:'roofTar',sx:'concrete',sy:'pinkapt',seed:72},
  {x0:0,y0:-.5,x1:14,y1:14,z0:-1,z1:0,top:'concreteMoss',sx:'concrete',sy:'concrete'},
  {x0:-4,y0:3.9,x1:14,y1:4.9,z0:4,z1:4.8,top:'concrete',sx:'railBeam',sy:'railBeam',seed:5},
  {x0:0,y0:3.6,x1:.1,y1:5.2,z0:3.7,z1:6.3,sx:'dark',noShadow:true},
  {x0:-3,y0:4.05,x1:3.6,y1:4.75,z0:4.8,z1:5.9,top:'concrete',sx:'trainSide',sy:'trainSide'},
  {x0:5,y0:4.1,x1:5.6,y1:4.7,z0:0,z1:4,sx:'concrete',sy:'concrete'},{x0:10,y0:4.1,x1:10.6,y1:4.7,z0:0,z1:4,sx:'concrete',sy:'concrete'},
  {x0:0,y0:-7,x1:15,y1:-6.2,z0:6,z1:6.8,top:'concrete',sx:'railBeam',sy:'railBeam'},{x0:7,y0:-6.9,x1:7.6,y1:-6.3,z0:-1,z1:6,sx:'concrete',sy:'concrete'},
  {x0:8,y0:7,x1:10,y1:8,z0:0,z1:.6,top:'mossTop',sx:'brick',sy:'brick'},{x0:1,y0:9,x1:2,y1:11,z0:0,z1:.6,top:'mossTop',sx:'brick',sy:'brick'}],
 sprites:[{k:'tree',x:9,y:7.5,z:.6,seed:4,shadow:1.2},{k:'bush',x:1.5,y:10,z:.6,seed:7},{k:'lamp',x:3,y:8,z:0},{k:'dish',x:8,y:-1.5,z:4},{k:'antenna',x:10.8,y:-2,z:4,h:30},
  {k:'player',x:6,y:6,z:0,shadow:.4},{k:'grunt',x:3,y:2.5,z:0,shadow:.45},{k:'grunt',x:8.5,y:2,z:0,shadow:.45},{k:'bush',x:12,y:1,z:0,seed:3}],
 wires:[{pts:[[3,8,3.3],[-.1,12,6]],sag:.5}],
 lights:[{x:3.1,y:8,z:3.2,c:SODIUM,i:1.6,r:3},{x:1.5,y:5.1,z:5.3,c:JADE,i:1.1,r:2.6},{x:6.2,y:6.3,z:1,c:JADE,i:.6,r:1.4}],
 fx:{mist:{c:'150,130,170',a:.14},parts:[{kind:'dust',n:20,box:[0,0,12,12,.5,5],c:'220,210,230'}],trace:{from:[6.3,6,.9],to:[3,2.5,.7]},grade:{c:'110,90,150',a:.1}}},
{...base,id:'crown',oy:240,
 bg:{stops:[[0,'#5e4a6e'],[.35,'#a08aa0'],[.55,'#d6b26a'],[.7,'#c7b3bd'],[1,'#a08aa0']],sun:{x:760,y:150,r:46,col:'#ecd79a'},clouds:true,skyline:[{c:'tw5',base:128,hmin:16,hmax:56,wmin:8,wmax:16,gap:24,win:'br5',wd:.03,seed:21}]},
 sun:{dir:[.6,-.62,.42],col:[1.1,.85,.58]},amb:[.52,.48,.62],soft:5,
 fog:{c:rgb('#c7b3bd'),a:-.1,z:-.4,kz:.22,d0:-2,kd:.01,max:.92},
 boxes:[
  {x0:0,y0:0,x1:10,y1:9,z0:-8,z1:0,top:'court',sx:'pinkCer',sy:'pinkCer',vines:.25,seed:2},
  {x0:0,y0:-.4,x1:10,y1:0,z0:0,z1:.7,top:'concrete',sx:'concrete',sy:'concrete'},{x0:-.4,y0:-.4,x1:0,y1:9,z0:0,z1:.7,top:'concrete',sx:'concrete',sy:'concrete'},
  {x0:0,y0:0,x1:2.5,y1:2.5,z0:0,z1:2.6,top:'roofTar',sx:'ceramic',sy:'ceramic'},
  {x0:7.1,y0:.3,x1:8.5,y1:1.7,z0:0,z1:.8,sx:'concrete',sy:'concrete',top:'concrete'},{x0:6.9,y0:.1,x1:8.7,y1:1.9,z0:.8,z1:2.4,top:'rust',sx:'rust',sy:'rust'},
  {x0:3,y0:.1,x1:6,y1:1.1,z0:0,z1:.6,top:'mossTop',sx:'brick',sy:'brick'},
  {x0:11.5,y0:-5,x1:16,y1:0,z0:-9,z1:-1.2,top:'mossTop',sx:'apt',sy:'apt'},
  {x0:-8,y0:5,x1:-3.5,y1:9.5,z0:-9,z1:1.2,top:'roofTar',sx:'pinkapt',sy:'pinkapt',vines:.3}],
 sprites:[{k:'hoop',x:5.2,y:2.6,z:0,shadow:.5},{k:'tree',x:4.5,y:.6,z:.6,seed:9,shadow:1.2},{k:'bush',x:3.4,y:.6,z:.6,seed:5},{k:'antenna',x:9.3,y:.4,z:0,h:44},
  {k:'bush',x:13,y:-3,z:-1.2,seed:2},{k:'bush',x:14.5,y:-1.5,z:-1.2,seed:3},{k:'tree',x:-5,y:7,z:1.2,seed:6,shadow:1},
  {k:'player',x:4,y:5.2,z:0,shadow:.35},{k:'flyer',x:7.5,y:6,z:1.4,shadow:.4},{k:'flyer',x:2,y:7.5,z:1.2,shadow:.4}],
 wires:[{pts:[[2.6,3,1.7],[6.8,3.4,1.7]],sag:.25,c:'co1',seed:8,hang:[{k:'cloth',s:.2},{k:'cloth',s:.42},{k:'cloth',s:.64},{k:'cloth',s:.85}]}],
 lights:[{x:4.2,y:5.4,z:.7,c:JADE,i:.5,r:1.3}],
 fx:{rays:{c:'255,220,160',from:[760,150],n:7,a:.14},mist:{c:'230,215,225',a:.22,low:true},parts:[{kind:'dust',n:24,box:[0,0,10,9,.3,4],c:'255,230,180'}],trace:{from:[4.25,5.2,.5],to:[7.5,6,1.8]},grade:{c:'255,200,140',a:.1}}}];

// ---------- v3 hero: Hotpot Stairs ledge market (retro hybrid, 480x270 shown at x2) ----------
TILES.plaza=mk((t,s)=>{t.each((x,y)=>{const seam=x%8===7||y%8===7;let k=seam?'co2':'co3';if(!seam&&t.r(x,y)<.1)k='co2';
  const m=vn(x/5+s*4,y/5,s+21);if(m>.46||(seam&&m>.3))k=m>.68?'mo4':m>.58?'mo3':'mo2';t.set(x,y,k);});});
TILES.tarp=mk((t,s)=>{const pair=[['tw4','tw5'],['ru1','ru2'],['mo2','mo3'],['co3','co4']][s];t.each((x,y)=>{let k=pair[(x>>2)&1];if(t.r(x,y)<.06)k='tw2';t.set(x,y,k);});});
const HL={W:480,H:270,a:16,b:8,c:15,ox:250,oy:44,tpm:8,spx:2,wpx:1};
function wireLanterns(w,ss){return ss.map((s,j)=>({k:j%3===1?'lanternDead':'lanternLit',s}));}
const LEDGE_WIRES=[
 {pts:[[6.5,0,4.6],[.1,8,1.9]],sag:.7,c:'tw0',hang:wireLanterns(null,[.14,.32,.5,.68,.86])},
 {pts:[[12,0,5.2],[16,6,3]],sag:.4,c:'co1',seed:5,hang:[{k:'cloth',s:.2},{k:'cloth',s:.4},{k:'cloth',s:.6},{k:'cloth',s:.8}]},
 {pts:[[3.5,-2,11],[-7,3,-3]],sag:1.4},{pts:[[3.5,-1.5,10.5],[-5,6,-5.5]],sag:1.6},{pts:[[8.5,-1,9],[3.5,-1,8.5]],sag:.6},
 {pts:[[12,-1,8.5],[8.5,-1.5,9.5]],sag:.5},{pts:[[16,0,7],[12,-.5,6.5]],sag:.4}];
const LEDGE={...HL,id:'ledge',retro:{k:1.7,bias:.15,tint:.55},aoK:.6,aoMin:.18,soft:2,
 bg:{stops:[[0,'#1e1830'],[.35,'#433457'],[.7,'#7d6585'],[1,'#94683a']],
   layers:[{c:'tw5',base:150,hmin:30,hmax:110,wmin:6,wmax:14,gap:3,win:'br5',wd:.04,seed:41,par:2},{c:'tw4',base:175,hmin:30,hmax:120,wmin:8,wmax:16,gap:4,win:'br4',wd:.05,seed:42,par:5},{c:'tw3',base:205,hmin:40,hmax:140,wmin:10,wmax:20,gap:3,win:'br4',wd:.06,seed:43,par:9}]},
 sun:{dir:[.5,-.62,.5],col:[1.0,.72,.5]},amb:[.4,.34,.52],
 fog:{c:rgb('#5e4a6e'),a:0,z:-.6,kz:.07,d0:-8,kd:.02,max:.85},
 boxes:[
  {x0:0,y0:0,x1:18,y1:13,z0:-12,z1:0,top:'plaza',sx:'rock',sy:'rock',seed:3,vines:.6},
  ...[[0,2.4],[3.2,5.5],[6.6,11],[11.8,18]].map(([a,b])=>({x0:0,y0:a,x1:.25,y1:b,z0:0,z1:.55,top:'concrete',sx:'concreteMoss',sy:'concrete',vines:.4})),
  {x0:0,y0:-5,x1:3.5,y1:0,z0:-1,z1:13,top:'roofTar',sx:'pinkapt',sy:'pinkapt',vines:.38,seed:81},
  {x0:3.5,y0:-5,x1:6.5,y1:0,z0:-1,z1:6,top:'mossTop',sx:'apt',sy:'apt',vines:.55,seed:82},
  ...Array.from({length:8},(_,k)=>({x0:6.5,y0:-(k+1)*.8,x1:8.5,y1:-k*.8,z0:-1,z1:(k+1)*.38,top:'stairs',sx:'concrete',sy:'concrete',seed:90+k})),
  {x0:6.5,y0:-12,x1:8.5,y1:-6.4,z0:-1,z1:3.04,top:'plaza',sx:'concrete',sy:'concrete'},
  {x0:8.5,y0:-5,x1:12,y1:0,z0:-1,z1:16,top:'roofTar',sx:'apt',sy:'apt',vines:.28,seed:83},
  {x0:12,y0:-5,x1:17,y1:0,z0:-1,z1:9,top:'mossTop',sx:'pinkapt',sy:'pinkapt',vines:.42,seed:84},
  {x0:4.5,y0:-14,x1:10,y1:-9,z0:-1,z1:20,top:'roofTar',sx:'apt',sy:'apt',vines:.2,seed:85},
  {x0:3.5,y0:-3,x1:3.7,y1:-2,z0:7,z1:11,top:'concrete',sx:'signRose',sy:'concrete'},
  {x0:9,y0:0,x1:10,y1:.2,z0:3,z1:7,top:'concrete',sx:'concrete',sy:'signJade'},
  {x0:12.5,y0:0,x1:15.5,y1:.2,z0:2.6,z1:3.5,top:'concrete',sx:'concrete',sy:'signSodium'},
  {x0:4,y0:0,x1:6,y1:.2,z0:2.2,z1:3,top:'concrete',sx:'concrete',sy:'signDead'},
  ...[[9,8],[10.5,11.5],[13,6.5],[13.5,10.5],[.6,7.8],[1.8,10.6]].map(([x,z],k)=>({x0:x,y0:0,x1:x+1.6,y1:.7,z0:z,z1:z+.15,top:'concrete',sx:'concrete',sy:'concrete',seed:200+k})),
  ...[[4,4.2],[1.5,9],[5,3.5],[10,6.6],[14,7.2]].map(([x,z],k)=>({x0:x,y0:0,x1:x+.6,y1:.35,z0:z,z1:z+.45,top:'concrete',sx:'ac',sy:'ac',seed:300+k})),
  {x0:4.5,y0:2,x1:6.5,y1:3,z0:0,z1:.9,top:'timber',sx:'timber',sy:'timber'},{x0:4.3,y0:1.8,x1:6.7,y1:3.3,z0:1.75,z1:1.85,top:'tarp',sx:'tarp',sy:'tarp',seed:1},
  {x0:4.4,y0:3.1,x1:4.5,y1:3.2,z0:0,z1:1.75,sx:'concrete',sy:'concrete'},{x0:6.5,y0:3.1,x1:6.6,y1:3.2,z0:0,z1:1.75,sx:'concrete',sy:'concrete'},
  {x0:10,y0:2.4,x1:12.2,y1:3.3,z0:0,z1:.9,top:'timber',sx:'timber',sy:'timber'},{x0:9.8,y0:2.2,x1:12.4,y1:3.6,z0:1.7,z1:1.8,top:'tarp',sx:'tarp',sy:'tarp',seed:3},
  {x0:12.2,y0:3.4,x1:12.3,y1:3.5,z0:0,z1:1.7,sx:'concrete',sy:'concrete'},{x0:9.9,y0:3.4,x1:10,y1:3.5,z0:0,z1:1.7,sx:'concrete',sy:'concrete'},
  {x0:1.5,y0:4.5,x1:4,y1:7,z0:0,z1:.6,top:'mossTop',sx:'brick',sy:'brick'},
  {x0:5.5,y0:7.4,x1:8.5,y1:8.2,z0:0,z1:.25,top:'signDead',sx:'concrete',sy:'concrete'},{x0:11.2,y0:8.4,x1:14,y1:10.8,z0:0,z1:.6,top:'mossTop',sx:'brick',sy:'brick'},{x0:9.5,y0:10.5,x1:10.7,y1:11.3,z0:0,z1:.03,top:'water',seam:-99,noShadow:true},{x0:2.5,y0:9.5,x1:4,y1:10.3,z0:0,z1:.03,top:'water',seam:-99,noShadow:true},{x0:15.5,y0:7,x1:17.5,y1:8.6,z0:0,z1:1,top:'tarp',sx:'timber',sy:'timber',seed:2},{x0:1.2,y0:11,x1:2.4,y1:12.2,z0:0,z1:.7,top:'timber',sx:'timber',sy:'timber'},{x0:2.5,y0:11.4,x1:3.2,y1:12.1,z0:0,z1:.45,top:'timber',sx:'timber',sy:'timber'},
  {x0:14,y0:4.5,x1:15.2,y1:5.7,z0:0,z1:.8,top:'rust',sx:'rust',sy:'rust'},
  {x0:-30,y0:-20,x1:0,y1:40,z0:-30,z1:-10,top:'mossTop',sx:'rock',sy:'rock'},
  {x0:-40,y0:-40,x1:-22,y1:60,z0:-40,z1:-16,top:'water',seam:-31,noShadow:true},
  {x0:-19.9,y0:-11.5,x1:-17.9,y1:-9.6,z0:-10,z1:-7.4,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:820},
  {x0:-19.4,y0:-3.6,x1:-16.5,y1:-0.6,z0:-10,z1:-7.7,top:'roofTile',sx:'timber',sy:'timberWin',seed:849},
  {x0:-19.7,y0:0.3,x1:-17.7,y1:2.5,z0:-10,z1:-6.1,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:89},
  {x0:-19.5,y0:8.3,x1:-17.4,y1:10.5,z0:-10,z1:-5.9,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:8},
  {x0:-18.9,y0:17.0,x1:-16.4,y1:19.4,z0:-10,z1:-6.8,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:463},
  {x0:-19.6,y0:21.0,x1:-17.8,y1:22.8,z0:-10,z1:-6.8,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:532},
  {x0:-19.4,y0:24.4,x1:-16.2,y1:26.5,z0:-10,z1:-7.3,top:'roofTile',sx:'timber',sy:'timberWin',seed:651},
  {x0:-19.7,y0:28.4,x1:-16.8,y1:30.7,z0:-10,z1:-6.9,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:104},
  {x0:-15.7,y0:-7.3,x1:-12.7,y1:-5.3,z0:-10,z1:-6.0,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:471},
  {x0:-15.6,y0:-3.9,x1:-12.4,y1:-1.7,z0:-10,z1:-6.6,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:19},
  {x0:-15.6,y0:0.2,x1:-12.9,y1:3.2,z0:-10,z1:-6.1,top:'roofTile',sx:'timber',sy:'timberWin',seed:301},
  {x0:-14.9,y0:4.4,x1:-12.8,y1:7.0,z0:-10,z1:-8.0,top:'roofTile',sx:'timber',sy:'timberWin',seed:373},
  {x0:-15.8,y0:8.9,x1:-13.5,y1:11.1,z0:-10,z1:-8.1,top:'roofTile',sx:'timber',sy:'timberWin',seed:435},
  {x0:-15.9,y0:16.9,x1:-13.3,y1:20.0,z0:-10,z1:-6.8,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:597},
  {x0:-14.8,y0:20.1,x1:-12.3,y1:23.0,z0:-10,z1:-7.3,top:'roofTile',sx:'timber',sy:'timberWin',seed:490},
  {x0:-15.5,y0:24.6,x1:-13.4,y1:27.0,z0:-10,z1:-6.7,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:851},
  {x0:-15.8,y0:28.0,x1:-13.6,y1:30.6,z0:-10,z1:-6.4,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:891},
  {x0:-11.6,y0:-10.9,x1:-9.4,y1:-9.0,z0:-10,z1:-6.9,top:'roofTile',sx:'timber',sy:'timberWin',seed:507},
  {x0:-11.5,y0:-6.9,x1:-8.9,y1:-3.8,z0:-10,z1:-8.0,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:673},
  {x0:-10.9,y0:-3.6,x1:-8.5,y1:-1.5,z0:-10,z1:-6.3,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:347},
  {x0:-10.8,y0:9.2,x1:-8.1,y1:11.0,z0:-10,z1:-6.1,top:'roofTile',sx:'timber',sy:'timberWin',seed:786},
  {x0:-11.9,y0:16.2,x1:-9.2,y1:18.8,z0:-10,z1:-6.5,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:224},
  {x0:-11.8,y0:24.7,x1:-9.7,y1:27.1,z0:-10,z1:-6.4,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:899},
  {x0:-11.9,y0:29.1,x1:-9.9,y1:31.8,z0:-10,z1:-6.3,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:540},
  {x0:-7.9,y0:-11.2,x1:-5.9,y1:-8.6,z0:-10,z1:-7.7,top:'roofTile',sx:'timber',sy:'timberWin',seed:43},
  {x0:-7.1,y0:-7.4,x1:-5.3,y1:-4.4,z0:-10,z1:-6.2,top:'roofTile',sx:'timber',sy:'timberWin',seed:557},
  {x0:-7.8,y0:-2.8,x1:-5.4,y1:0.0,z0:-10,z1:-6.2,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:98},
  {x0:-6.9,y0:1.0,x1:-4.6,y1:4.2,z0:-10,z1:-7.3,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:69},
  {x0:-6.9,y0:4.8,x1:-3.8,y1:7.2,z0:-10,z1:-8.1,top:'roofTile',sx:'timber',sy:'timberWin',seed:381},
  {x0:-7.8,y0:12.6,x1:-5.5,y1:15.2,z0:-10,z1:-6.0,top:'roofTile',sx:'timber',sy:'timberWin',seed:6},
  {x0:-7.9,y0:16.1,x1:-5.0,y1:18.8,z0:-10,z1:-7.0,top:'roofTile',sx:'timber',sy:'timberWin',seed:422},
  {x0:-7.1,y0:25.2,x1:-4.4,y1:27.9,z0:-10,z1:-6.8,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:558},
  {x0:-2.9,y0:-11.6,x1:-0.6,y1:-8.7,z0:-10,z1:-6.8,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:402},
  {x0:-3.1,y0:-7.6,x1:-0.6,y1:-5.6,z0:-10,z1:-8.2,top:'roofTile',sx:'timber',sy:'timberWin',seed:692},
  {x0:-2.9,y0:0.4,x1:-0.6,y1:2.7,z0:-10,z1:-6.8,top:'roofTile',sx:'timber',sy:'timberWin',seed:79},
  {x0:-2.9,y0:4.2,x1:-0.6,y1:6.5,z0:-10,z1:-7.6,top:'roofTile',sx:'timber',sy:'timberWin',seed:619},
  {x0:-2.9,y0:9.0,x1:-0.6,y1:11.9,z0:-10,z1:-5.9,top:'roofTile',sx:'timber',sy:'timberWin',seed:187},
  {x0:-3.4,y0:12.7,x1:-0.6,y1:15.6,z0:-10,z1:-5.9,top:'roofTile',sx:'timber',sy:'timberWin',seed:177},
  {x0:-3.2,y0:16.9,x1:-0.6,y1:19.9,z0:-10,z1:-7.6,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:614},
  {x0:-3.4,y0:20.3,x1:-1.1,y1:23.1,z0:-10,z1:-7.0,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:823},
  {x0:-3.5,y0:25.0,x1:-1.3,y1:27.4,z0:-10,z1:-8.4,top:'roofTile',sx:'timber',sy:'timberWin',seed:554},
  {x0:-3.3,y0:29.0,x1:-1.0,y1:31.3,z0:-10,z1:-8.3,top:'roofTile',sx:'timber',sy:'timberWin',seed:470}],
 sprites:[
  {k:'tree',x:2.8,y:5.8,z:.6,seed:14,w:40,h:46,p:2,shadow:2.4},{k:'tree',x:12.6,y:9.6,z:.6,seed:15,w:36,h:42,p:2,shadow:2.2},{k:'tree',x:15.6,y:1.6,z:0,seed:16,w:30,h:36,p:2,shadow:1.8},{k:'tree',x:9.4,y:12.2,z:0,seed:26,w:26,h:30,p:2,shadow:1.6},
  {k:'tree',x:5,y:-2.5,z:6,seed:17,w:28,h:30,p:2,shadow:1.6},{k:'tree',x:14.5,y:-2.5,z:9,seed:18,w:26,h:28,p:2},{k:'tree',x:1.7,y:-2,z:13,seed:19,w:24,h:26,p:2},
  ...[[.8,2.5],[.6,11.5],[3.5,9.5],[6.5,8],[11,9.5],[13.5,7.5],[16,8],[4,1],[7.8,.4],[12.8,.5],[16.5,2.8],[9.5,4.6],[1,13.5],[6,12],[12,13]].map(([x,y],k)=>({k:'bush',x,y,z:0,seed:30+k,w:12+(k%3)*4,h:6+(k%2)*3})),
  ...[[.6,5.2],[.7,8.8],[17,9.5],[16.8,11.8],[11,12.4],[4.6,12.5],[9.2,8.6],[13,3.8],[2.2,3.2],[6.9,10.3]].map(([x,y],k)=>({k:'bush',x,y,z:0,seed:120+k,w:16,h:9,p:2})),
  ...[[7,-2.5,.95],[7.6,-5.2,2],[7.2,-9,3.04],[3.8,-.2,6],[13,-.3,9],[9.8,.35,8.15],[13.8,.35,6.65]].map(([x,y,z],k)=>({k:'bush',x,y,z,seed:60+k,w:10,h:5})),
  ...[[-2,1],[-6,6],[-11,0],[-2,14],[-9,11],[-14,6],[-5,-6],[-15,18],[-3,22]].map(([x,y],k)=>({k:'tree',x,y,z:-10,seed:22+k,w:30,h:34,p:2,dz:-.5})),
  {k:'table',x:7.6,y:5.6,z:0,shadow:.6},{k:'stool',x:6.9,y:6.1,z:0},{k:'stool',x:8.3,y:5.2,z:0},
  {k:'banner',x:4.6,y:3.25,z:1.15},{k:'banner',x:10.3,y:3.55,z:1.05},
  {k:'lamp',x:.9,y:4,z:0,h:20},{k:'lamp',x:.9,y:10.6,z:0,h:20},{k:'lamp',x:16.6,y:5.2,z:0,h:20},{k:'scooter',x:5.6,y:4.6,z:0,shadow:.5},{k:'scooter',x:14.2,y:5.8,z:0,shadow:.5},{k:'player',x:6,y:9.5,z:0,shadow:.4},{k:'grunt',x:9.5,y:5.8,z:0,shadow:.5},{k:'grunt',x:7.4,y:-3.5,z:1.33,shadow:.5},{k:'flyer',x:12.5,y:10,z:1.3,shadow:.4}],
 wires:LEDGE_WIRES,
 lights:[{x:3.9,y:-2.5,z:9,c:ROSE,i:1.8,r:3.2,flick:true},{x:9.5,y:.6,z:5,c:JADE,i:1.6,r:3},{x:14,y:.6,z:3,c:SODIUM,i:1.2,r:2.6,flick:true},
  ...[.14,.5,.86,.68].map(s=>{const p=wirePoint(LEDGE_WIRES[0],s);return {x:p[0],y:p[1]+.2,z:p[2]-.5,c:WARM,i:1.7,r:2.3,flick:s===.5};}),
  {x:7.6,y:5.8,z:.8,c:rgb('#ff8a5c'),i:1.3,r:1.7},{x:1,y:4.2,z:2.8,c:SODIUM,i:1.5,r:2.6},{x:1,y:10.8,z:2.8,c:SODIUM,i:1.5,r:2.6,flick:true},{x:16.6,y:5.4,z:2.8,c:SODIUM,i:1.3,r:2.4},{x:6.2,y:9.8,z:1,c:JADE,i:.7,r:1.5},{x:-5,y:0,z:-7,c:WARM,i:1.4,r:2.5},{x:-3,y:9,z:-7.5,c:WARM,i:1.2,r:2.2},{x:-9,y:13,z:-8,c:WARM,i:1.2,r:2.2},{x:-13,y:3,z:-7.5,c:WARM,i:1.2,r:2.2}],
 fx:{rays:{c:'255,200,140',from:[920,-40],n:6,a:.1},mist:{c:'150,120,170',a:.2,band:[.05,.45]},steam:[[7.6,5.6,.6]],
   parts:[{kind:'leaf',n:22,box:[0,0,16,14,1,8],c:'130,140,80'},{kind:'firefly',n:18,box:[-12,-4,0,20,-10,-6],c:'200,220,150'},{kind:'dust',n:30,box:[0,0,16,14,.3,5],c:'255,220,180'}],
   trace:{from:[6.25,9.5,.55],to:[9.5,5.8,.45]},grade:{c:'200,150,170',a:.06},tilt:[.14,.84],bloom:.35}};
// ---------- v3: upper-tier materials, musical details, the other four tiers ----------
TILES.pianoKeys=mk((t,s)=>{t.each((x,y)=>{let k=x%4===3?'co3':(y<15?'co5':'co4');if(y<9&&(x%4===0||x%4===2)&&(x>>2)%2===0&&x%4!==2)k='tw0';t.set(x,y,k);});
  for(let y=0;y<9;y++){t.set(3,y,'tw0');t.set(4,y,'tw0');t.set(7,y,'tw0');t.set(8,y,'tw0');}},1);
TILES.pianoFront=mk((t,s)=>{t.each((x,y)=>t.set(x,y,x%4===0?'br1':'br2'));t.rect(0,6,16,4,'co5');for(let x=3;x<16;x+=4)t.rect(x,6,1,4,'co3');for(const x of [1,2,5,6,9,10,13])t.rect(x,6,1,2,'tw0');t.rect(0,10,16,1,'br0');t.rect(2,1,12,3,'br1');},1);
TILES.lacquer=mk((t,s)=>{t.fill('tw0');t.each((x,y)=>{if((x+y)%11===0)t.set(x,y,'tw2');else if(t.r(x,y)<.05)t.set(x,y,'tw1');});},1);
function staveFn(base,line,note){return (t,s)=>{base(t,s);if(s>1)return;for(const y of [3,5,7,9,11])t.rect(0,y,16,1,line);
  if(s===0){t.rect(2,2,1,11,note);t.set(3,4,note);t.set(3,9,note);t.set(1,7,note);t.set(4,7,note);}else{t.rect(7,8,2,2,note);t.rect(8,3,1,6,note);t.rect(12,6,2,2,note);t.rect(13,1,1,6,note);}};}
const marbleFn=(t,s)=>{t.fill('tw7');t.each((x,y)=>{const v=Math.sin(x*.5+y*.9+vn(x/4,y/4,s+5)*5);if(v>.93)t.set(x,y,'co5');else if(v<-.97)t.set(x,y,'pe3');});};
TILES.marble=mk(marbleFn);
TILES.marbleTile=mk((t,s)=>{marbleFn(t,s);t.each((x,y)=>{if(x%8===7||y%8===7)t.set(x,y,'co5');});});
TILES.stave=mk(staveFn(concreteFn,'co2','co1'));
TILES.staveMarble=mk(staveFn(marbleFn,'br4','br3'));
TILES.staveTimber=mk(staveFn((t,s)=>t.each((x,y)=>t.set(x,y,x%4===0?'br1':'br2')),'br0','br0'));
TILES.brass=mk((t,s)=>{t.fill('br4');t.rect(0,0,16,1,'br5');t.rect(0,15,16,1,'br3');t.each((x,y)=>{if(t.r(x,y)<.05)t.set(x,y,'br3');});for(let x=2;x<16;x+=6)t.set(x,7,'br2');},2);
TILES.glass=mk((t,s)=>{t.fill('pa2');t.each((x,y)=>{if((x-y+16)%16<2)t.set(x,y,'pa3');else if(t.r(x,y)<.04)t.set(x,y,'pa1');});t.rect(0,0,16,1,'br4');t.rect(0,0,1,16,'br4');t.rect(8,0,1,16,'br3');t.rect(0,8,16,1,'br3');},2);
TILES.roofGlaze=mk((t,s)=>{t.each((x,y)=>{const m=y%4,c=(x+(y>>2)*2)%4;let k=m===0?'le3':m===3?'le0':'le1';if(c===0&&m!==0)k='le0';if(m===1&&c===2)k='le2';t.set(x,y,k);});});
TILES.lawn=mk((t,s)=>{t.fill('le1');t.each((x,y)=>{const r=t.r(x,y);if(r<.2)t.set(x,y,'le0');else if(r>.82)t.set(x,y,'le2');if(r>.985)t.set(x,y,['bl3','pe3','tw7'][(x+y)%3]);});});
TILES.flowerbed=mk((t,s)=>{t.fill('le0');t.each((x,y)=>{const r=t.r(x,y);if(r<.35)t.set(x,y,'le1');if(r>.8)t.set(x,y,['bl2','bl3','pe2','pa2','pa1'][(x*7+y*3+s)%5]);});});
TILES.pond=mk((t,s)=>{t.fill('pa1');t.each((x,y)=>{if(Math.sin(x*.7+y*1.6+s*2)>.88)t.set(x,y,'pa2');});if(s<2){const cx=4+s*6,cy=5+s*4;t.each((x,y)=>{const d=(x-cx)**2+(y-cy)**2;if(d<6)t.set(x,y,d<1.5&&s===0?'bl3':'le2');else if(d<9&&t.r(x,y)<.6)t.set(x,y,'le1');});}});
TILES.plazaWarm=mk((t,s)=>{t.each((x,y)=>{const seam=x%8===7||y%8===7;let k=seam?'co3':(h3(x>>3,y>>3,s+3)<.35?'co4':'co5');if(!seam&&t.r(x,y)<.08)k='co4';
  const m=vn(x/5+s*4,y/5,s+31);if(m>.6||(seam&&m>.38))k=m>.72?'le2':'le1';t.set(x,y,k);});});
TILES.modules=mk((t,s)=>{t.fill('br1');t.rect(0,0,16,1,'br2');for(let j=0;j<3;j++)for(let i=0;i<3;i++){const x=1+i*5,y=2+j*5;t.rect(x,y,4,4,'tw1');t.rect(x,y,4,1,'co2');t.set(x+1,y+2,['ne1','ne0','br5','ne1'][(i+j+s)%4]);t.set(x+2,y+2,'co1');}},2);
TILES.speaker=mk((t,s)=>{t.fill('tw1');t.rect(0,0,16,1,'co1');t.rect(0,15,16,1,'tw0');for(const [cx,cy,r] of [[8,5,3],[8,11,2]])t.each((x,y)=>{const d=Math.hypot(x-cx,y-cy);if(d<r+.5)t.set(x,y,d<1?'co3':d<r-.5?'co0':'co2');});},1);
const cerPe=ceramicFn('pe2','pe1','pe3');TILES.peachCer=mk(cerPe);TILES.peachWin=mk((t,s)=>{windowFn(cerPe,false)(t,s);t.rect(2,2,12,11,'pa0');for(let i=0;i<6;i++)t.set(4+i,10-i,'pa1');for(let x=2;x<14;x+=3)t.rect(x,1,1,13,'br3');});
TILES.peachWinLit=mk(windowFn(cerPe,true),2);TILES.peachBal=mk((t,s)=>{cerPe(t,s);t.rect(1,9,14,1,'br4');for(let x=1;x<15;x+=2)t.rect(x,10,1,4,'br3');t.rect(1,14,14,1,'br4');t.each((x,y)=>{if(y>4&&y<9&&t.r(x,y)<.4)t.set(x,y,['le1','le2','bl2'][(x+y)%3]);});});
function peachCell(cx,cy,seed){const r=h3(cx,cy,seed+3);return r<.35?'peachWin':r<.42?'peachWinLit':r<.62?'peachBal':'peachCer';}
const _tex=tex;tex=function(name,u,v,seed,B){if(name==='peachapt'){const cu=Math.floor(u*TPM/16),cv=Math.floor(v*TPM/16);name=peachCell(cu,cv,seed);}return _tex(name,u,v,seed,B);};

Object.assign(SPR,{
 horn:{rows:['...aaaa..','..abbbba.','.ab....ba','.ab..cccc','.ab.cddddc','..abcddddc','...bbcdddc','.....cccc.'],map:{a:'br2',b:'br4',c:'br3',d:'br5'}},
 erhu:{rows:['.a.','.a.','.a.','.a.','ba.','.a.','.a.','.a.','.a.','ccc','cdc','ccc','.a.','.a.'],map:{a:'br1',b:'br3',c:'ru1',d:'br0'}},
 chimes:{rows:['aaaaaaa','.b.b.b.','.b.b.b.','cb.b.b.','cc.d.b.','cc.dd.c','.c.dd.c','...d..c','......c'],map:{a:'br2',b:'co3',c:'br4',d:'br5'}},
 drum:{rows:['.aaaaaaa.','abbbbbbba','acccccccа','adddddddа','addedddda','adddddddа','acccccccа','.aaaaaaa.','.f.....f.','f.......f'].map(r=>r.replace(/а/g,'a')),map:{a:'br3',b:'pe3',c:'br4',d:'ru2',e:'br5',f:'br1'}},
 guitar:{rows:['.a.','.a.','.a.','.a.','.a.','bbb','bcbb'.slice(0,3),'bbbb'.slice(0,3),'bdb','bbb','bbb','.b.'],map:{a:'br1',b:'br3',c:'tw0',d:'br5'}},
 keyboard:{rows:['aaaaaaaaaaaa','abcbcbbcbcba','abbbbbbbbbba','aaaaaaaaaaaa'],map:{a:'co1',b:'co5',c:'tw0'}},
 cassette:{rows:['aaaa','abba','aaaa'],map:{a:'tw2',b:'co4'}},
 cello:{rows:['..a..','..a..','..a..','..a..','..a..','.bbb.','bbbbb','bbcbb','.bbb.','bbbbb','bbcbb','bbbbb','.bbb.','..a..'],map:{a:'br1',b:'br2',c:'tw0'}},
 gramophone:{rows:['.....aaa','....abba','...abba.','..abba..','.cc.....','dddd....','deed....','dddd....'],map:{a:'br5',b:'br4',c:'br3',d:'br1',e:'br2'}},
 sheet:{rows:['aaa','bbb','aaa','bbb'],map:{a:'tw7',b:'tw5'}},
 bench:{rows:['aaaaaaaaaaaa','bbbbbbbbbbbb','aaaaaaaaaaaa','c..........c','c..........c'],map:{a:'br3',b:'br2',c:'co1'}},
 clock:{rows:['.aaa.','abbba','abcba','abbba','.aaa.','..d..','..d..','..d..','..d..','..d..','..d..','..d..','..d..','..d..','..d..','..d..','.ddd.','ddddd'],map:{a:'br3',b:'tw7',c:'tw0',d:'co1'}},
 bell:{rows:['..a..','.bbb.','.bcb.','bcccb','bbbbb','..d..'],map:{a:'co1',b:'br3',c:'br4',d:'br5'}},
 keeper:{rows:['..aaa..','.aaaaa.','aaaaaaa','..bbb..','..bcb..','.ddddd.','ddddddd','.ddedd.','.ddddd.','.ddddd.','..d.d..','.ff.ff.'],map:{a:'br3',b:'tw7',c:'tw0',d:'ru1',e:'br4',f:'tw1'}},
 sitter:{rows:['..aaa..','.abbba.','.abcba.','..ddd..','.ddddd.','ddddddd','.eeeee.','.e...e.'],map:{a:'tw3',b:'pe2',c:'tw0',d:'mo3',e:'br1'}},
 cat:{rows:['a...a..','aa.aa..','aaaaa..','.aaaaaa','.aaaaa.','.a...a.'],map:{a:'co2'}},
 teapot:{rows:['.aa.','abbaa','abba.','.aa..'].map(r=>r.padEnd(5,'.')),map:{a:'ru1',b:'ru2'}},
 urn:{rows:['.aaa.','abbba','.aaa.','.bbb.','.aaa.'],map:{a:'co5',b:'tw7'}},
});
function scatter(kind,pts,extra){return pts.map((p,k)=>Object.assign({k:kind,x:p[0],y:p[1],z:p[2]||0,seed:(extra&&extra.seed||10)+k*7},extra||{},p[3]||{}));}
function lowerCity(x0,x1,y0,y1,z,seed,o={}){const out=[],st=o.step||4,pick=(a,k)=>Array.isArray(a)?a[(h3(k,9,seed)*a.length)|0]:a;
  for(let gx=x0;gx<x1;gx+=st)for(let gy=y0;gy<y1;gy+=st){if(h3(gx,gy,seed)>(o.fill||.72))continue;const bx=gx+h3(gx,gy,seed+1)*1.2,by=gy+h3(gx,gy,seed+2)*1.2;let w=1.8+h3(gx,gy,seed+3)*(o.wvar||1.4);const d=1.8+h3(gx,gy,seed+4)*(o.wvar||1.4),h=(o.hmin||1.6)+h3(gx,gy,seed+5)*(o.hvar||2.6);
    if(bx+w>x1-.6)w=x1-.6-bx;if(w<1)continue;const k=gx*31+gy;out.push({x0:bx,y0:by,x1:bx+w,y1:by+d,z0:z,z1:z+h,top:pick(o.top||'roofTile',k),sx:pick(o.sx||'timber',k+1),sy:pick(o.sy||'timberWin',k+2),seed:(h3(gx,gy,seed+6)*900)|0,vines:o.vines});}return out;}
function zoomOf(S,player,w=320,h=180){const [px,py]=proj(S,player.x,player.y,player.z);return {...S,id:S.id+'-zoom',W:w,H:h,ox:Math.round(S.ox-(px-w*.46)),oy:Math.round(S.oy-(py-h*.6))};}
const POST=rgb('#ffd27f'),BLUSH=rgb('#ffb6a8');

// tier 3 extras: musical clutter in the market
LEDGE.boxes.push({x0:13,y0:3.6,x1:13.7,y1:4.2,z0:0,z1:.9,top:'concrete',sx:'speaker',sy:'speaker'},{x0:13.1,y0:3.7,x1:13.6,y1:4.1,z0:.9,z1:1.5,top:'concrete',sx:'speaker',sy:'speaker'},
  {x0:3.5,y0:-.12,x1:6.5,y1:0,z0:.2,z1:1.6,sy:'stave',sx:'stave',seed:4});
LEDGE.sprites.push({k:'keyboard',x:11.1,y:2.9,z:.9},{k:'guitar',x:4.15,y:5.2,z:0},...scatter('cassette',[[8.5,7],[9.1,7.4],[2.9,8.6],[13.3,5]]),{k:'sheet',x:7.2,y:8.4,z:0},{k:'sheet',x:12.3,y:7.1,z:0});
LEDGE.sprites=LEDGE.sprites.filter(s=>!s.skip);
LEDGE.fx.parts.push({kind:'paper',n:6,box:[0,0,16,13,.3,4],c:'230,220,235'});

// ---------- Tier 1: The Silt (darkest) ----------
const SILT3={...HL,id:'silt',ox:262,oy:40,retro:{k:1.7,bias:-.2,tint:.5},aoK:.6,aoMin:.18,soft:2,
 bg:{stops:[[0,'#120e1c'],[.5,'#1e1830'],[1,'#2a3f2e']],layers:[{c:'tw2',base:120,hmin:30,hmax:100,wmin:8,wmax:16,gap:4,win:'br3',wd:.04,seed:51,par:3},{c:'tw1',base:150,hmin:40,hmax:130,wmin:10,wmax:20,gap:3,win:'br3',wd:.05,seed:52,par:7}]},
 sun:{dir:[-.3,-.5,.8],col:[.3,.38,.36]},amb:[.42,.44,.52],
 fog:{c:rgb('#2a3f2e'),a:.05,z:1,kz:.09,d0:-6,kd:.02,max:.8},
 boxes:[
  {x0:-40,y0:-40,x1:60,y1:60,z0:-8,z1:-1.2,top:'water',seam:-7,noShadow:true},
  {x0:0,y0:0,x1:18,y1:12,z0:-8,z1:0,top:'silt',sx:'concreteMoss',sy:'concreteMoss',flood:7.4,seed:5},
  {x0:0,y0:9.5,x1:18,y1:12,z0:0,z1:.06,top:'mossTop'},{x0:12,y0:4,x1:16,y1:7,z0:0,z1:.05,top:'mossTop'},
  ...[[0,3.5],[4.4,7.2],[8.6,12]].map(([a,b])=>({x0:0,y0:a,x1:.7,y1:b,z0:-1,z1:1.3,top:'concreteMoss',sx:'stave',sy:'concrete',flood:1.6,seed:7})),
  {x0:0,y0:-5,x1:4,y1:0,z0:-1,z1:6,top:'mossTop',sx:'brick',sy:'brick',vines:.5,flood:2.2},
  ...Array.from({length:8},(_,k)=>({x0:4,y0:-(k+1)*.8,x1:6.5,y1:-k*.8,z0:-1,z1:(k+1)*.4,top:'stairs',sx:'concrete',sy:'concrete',seed:120+k,flood:1.2})),
  {x0:4,y0:-14,x1:6.5,y1:-6.4,z0:-1,z1:3.2,top:'concreteMoss',sx:'concrete',sy:'concrete'},
  {x0:6.5,y0:-5,x1:11,y1:0,z0:-1,z1:13,top:'roofTar',sx:'pinkapt',sy:'pinkapt',vines:.32,flood:2.2,seed:131},
  {x0:11,y0:-5,x1:18,y1:0,z0:-1,z1:7,top:'rust',sx:'rust',sy:'rust',vines:.45,flood:2.2},
  {x0:2,y0:-14,x1:8,y1:-9,z0:-1,z1:18,top:'roofTar',sx:'apt',sy:'apt',vines:.25,seed:132},
  {x0:7.2,y0:0,x1:8.2,y1:.2,z0:4,z1:7,top:'concrete',sx:'concrete',sy:'signDead'},
  {x0:-12,y0:-8,x1:-9,y1:-5,z0:-8,z1:22,top:'concrete',sx:'concreteMoss',sy:'concreteMoss',flood:6.8,vines:.3},
  {x0:-6,y0:3,x1:-1.4,y1:6.4,z0:-2,z1:-.6,top:'timber',sx:'rust',sy:'rust',flood:.9},{x0:-5.3,y0:3.6,x1:-3.2,y1:5.6,z0:-.6,z1:.8,top:'roofTar',sx:'rust',sy:'rust'},
  {x0:-4,y0:9,x1:-2.2,y1:10.6,z0:-1.6,z1:-.9,top:'timber',sx:'timber',sy:'timber'},
  {x0:9,y0:7,x1:10.6,y1:7.7,z0:-.5,z1:.95,top:'timber',sx:'timber',sy:'pianoFront'},
  {x0:14,y0:1.2,x1:15.1,y1:2.3,z0:0,z1:.9,top:'timber',sx:'timber',sy:'timber'},{x0:15.2,y0:1.5,x1:16,y1:2.3,z0:0,z1:.6,top:'timber',sx:'timber',sy:'timber'},
  {x0:2.5,y0:2,x1:2.9,y1:2.4,z0:0,z1:.7,top:'rust',sx:'rust',sy:'rust'},{x0:6,y0:2,x1:6.4,y1:2.4,z0:0,z1:.7,top:'rust',sx:'rust',sy:'rust'}],
 sprites:[
  ...scatter('bush',[[1.5,10.5],[3,11.5],[6.5,10.2],[9.5,11.4],[12.5,10.6],[15.5,11.2],[17,9.8],[11.8,6.6],[13.6,4.2],[15.4,5.9],[8.6,7.9],[10.8,8],[.9,8.2],[.9,4]],{style:'reeds',w:12,h:9,p:2,seed:300}),
  ...scatter('bush',[[2,-1,6],[13,-1.5,7],[16.5,-3,7]],{w:14,h:7,p:2,seed:330}),
  {k:'tree',x:3,y:-3,z:6,seed:41,w:30,h:36,p:2,style:'willow',shadow:1.4},{k:'tree',x:16.5,y:9,z:0,seed:42,w:30,h:40,p:2,style:'willow',shadow:1.6},{k:'tree',x:2.2,y:7,z:0,seed:43,w:24,h:32,p:2,style:'willow',shadow:1.2},
  {k:'horn',x:11.6,y:8.5,z:0},{k:'lanternLit',x:-3.2,y:4.6,z:.8,hang:true},{k:'lanternDead',x:7.6,y:.4,z:3.6,hang:true},
  {k:'lamp',x:.4,y:4,z:1.3,h:20},{k:'lamp',x:.4,y:8,z:1.3,h:20},
  {k:'player',x:6.5,y:6,z:0,shadow:.4},{k:'grunt',x:10.5,y:4.5,z:0,shadow:.5},{k:'grunt',x:13,y:8.3,z:0,shadow:.5}],
 wires:[{pts:[[18,-8,16],[-14,6,13]],sag:1.6,c:'tw0',hang:[{k:'cablecar',s:.62}]},{pts:[[6.5,-1,9],[.2,6,2.4]],sag:.8},{pts:[[11,-1,6.5],[18,4,4]],sag:.5,c:'co1',seed:9,hang:[{k:'cloth',s:.25},{k:'cloth',s:.5},{k:'cloth',s:.75}]}],
 lights:[{x:-3.2,y:4.9,z:.2,c:WARM,i:2,r:2.8,flick:true},{x:.6,y:4.2,z:2.6,c:SODIUM,i:1.3,r:2.4,flick:true},{x:.6,y:8.2,z:2.6,c:SODIUM,i:1.3,r:2.4},{x:6.8,y:6.3,z:1,c:JADE,i:.7,r:1.5},{x:-4,y:9.8,z:-.5,c:WARM,i:1,r:1.8}],
 fx:{mist:{c:'80,120,95',a:.24,band:[.25,.9]},sparkle:{box:[-14,-6,0,20,-1.2],c:'200,210,170'},parts:[{kind:'firefly',n:30,box:[0,0,18,12,.3,2.5],c:'180,225,150'}],trace:{from:[6.75,6,.55],to:[10.5,4.5,.45]},grade:{c:'40,80,60',a:.08},tilt:[.14,.84],bloom:.35}};

// ---------- Tier 2: Stilt Row ----------
const STILT3={...HL,id:'stilt',ox:236,oy:96,retro:{k:1.6,bias:0,tint:.6},aoK:.6,aoMin:.18,soft:2,
 bg:{stops:[[0,'#433457'],[.4,'#7d6585'],[.62,'#d6b26a'],[1,'#94683a']],sun:{x:420,y:70,r:22,col:'#ecd79a'},layers:[{c:'tw4',base:150,hmin:20,hmax:70,wmin:8,wmax:14,gap:3,win:'br5',wd:.04,seed:61,par:3}]},
 sun:{dir:[.66,-.5,.45],col:[1.05,.74,.46]},amb:[.42,.35,.5],
 fog:{c:rgb('#7d6585'),a:0,z:-.6,kz:.07,d0:-8,kd:.02,max:.85},
 boxes:[
  {x0:0,y0:0,x1:18,y1:11,z0:-.3,z1:0,top:'timber',sx:'timber',sy:'timber'},
  ...[1,4,7,10,13,16].map(x=>({x0:x,y0:10.6,x1:x+.3,y1:10.9,z0:-16,z1:-.3,sx:'timber',sy:'timber'})),...[0,3,6,9].map(y=>({x0:.2,y0:y,x1:.5,y1:y+.3,z0:-16,z1:-.3,sx:'timber',sy:'timber'})),
  ...[[0,2.5],[3.4,6],[7,11]].map(([a,b])=>({x0:0,y0:a,x1:.2,y1:b,z0:0,z1:.6,top:'timber',sx:'timber',sy:'timber'})),
  {x0:0,y0:-12,x1:18,y1:-6,z0:-1,z1:16,top:'mossTop',sx:'rock',sy:'rock',vines:.4},
  {x0:0,y0:-4,x1:3.6,y1:0,z0:0,z1:3.4,top:'roofTile',sx:'timber',sy:'timberWin',seed:11},{x0:4.2,y0:-4,x1:7.4,y1:0,z0:0,z1:3.9,top:'roofTile',sx:'timber',sy:'timberWin',seed:12},
  ...Array.from({length:6},(_,k)=>({x0:7.4,y0:-(k+1)*.75,x1:9,y1:-k*.75,z0:-1,z1:(k+1)*.55,top:'stairs',sx:'timber',sy:'timber',seed:150+k})),
  {x0:9,y0:-4,x1:13,y1:0,z0:0,z1:3.2,top:'roofTile',sx:'timber',sy:'timberWin',seed:13},{x0:13.6,y0:-4,x1:18,y1:0,z0:0,z1:4.2,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:14},
  {x0:.5,y0:-6,x1:4,y1:-4,z0:3.4,z1:6.8,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:15},{x0:5,y0:-6,x1:9,y1:-4,z0:3.9,z1:7.4,top:'roofTile',sx:'timber',sy:'timberWin',seed:16},
  {x0:10,y0:-6,x1:14,y1:-4,z0:3.2,z1:6.4,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:17},{x0:14.6,y0:-6,x1:18,y1:-4,z0:4.2,z1:7.8,top:'roofTile',sx:'timber',sy:'timberWin',seed:18},
  {x0:2,y0:-8,x1:6,y1:-6,z0:6.8,z1:10,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:19},{x0:11,y0:-8,x1:15.5,y1:-6,z0:7,z1:10.5,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:20},
  {x0:9.4,y0:-.15,x1:12.6,y1:0,z0:2.2,z1:3,sy:'staveTimber',sx:'timber',seed:3},
  {x0:4.8,y0:3,x1:6.4,y1:4.2,z0:0,z1:.55,top:'timber',sx:'timber',sy:'timber'},{x0:12.5,y0:5,x1:14,y1:6.2,z0:0,z1:.55,top:'timber',sx:'timber',sy:'timber'},
  {x0:16,y0:2,x1:17.2,y1:3.2,z0:0,z1:.8,top:'rust',sx:'rust',sy:'rust'},
  {x0:14.5,y0:1.5,x1:18,y1:8.5,z0:0,z1:3.6,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:21},{x0:15,y0:2,x1:18,y1:7.5,z0:3.6,z1:5.4,top:'roofTile',sx:'timberWin',sy:'timberWin',seed:22},
  ...[[2,6],[6.5,8.6],[10,4.5]].map(([x,y],k)=>({x0:x,y0:y,x1:x+1.6,y1:y+1.6,z0:0,z1:.5,top:'mossTop',sx:'timber',sy:'timber',seed:30+k})),
  {x0:8.2,y0:1,x1:11,y1:1.9,z0:0,z1:.9,top:'modules',sx:'timber',sy:'timber'},{x0:8.2,y0:.2,x1:11,y1:1,z0:0,z1:1.6,top:'modules',sx:'timber',sy:'timber',seed:2},{x0:3,y0:1.4,x1:4.6,y1:2.2,z0:0,z1:.95,top:'timber',sx:'timber',sy:'speaker'},
  {x0:-30,y0:-30,x1:-.6,y1:50,z0:-30,z1:-14,top:'silt',sx:'concreteMoss',sy:'concreteMoss'},
  ...lowerCity(-18,-1,-10,30,-14,71,{top:['roofTar','mossTop','rust'],sx:['brick','rust'],sy:['pinkapt','brick','rust'],hmin:1.5,hvar:4,vines:.4}),
  {x0:-60,y0:-60,x1:-19,y1:80,z0:-40,z1:-15,top:'water',seam:-40,noShadow:true}],
 sprites:[
  {k:'tree',x:12.6,y:9.4,z:0,seed:61,w:34,h:42,p:2,style:'ginkgo',shadow:2},{k:'tree',x:2.8,y:6.8,z:.5,seed:65,w:30,h:36,p:2,style:'moss',shadow:1.8},{k:'tree',x:7.3,y:9.4,z:.5,seed:66,w:28,h:34,p:2,style:'ginkgo',shadow:1.6},{k:'tree',x:10.8,y:5.2,z:.5,seed:67,w:24,h:30,p:2,style:'moss',shadow:1.4},{k:'tree',x:2.5,y:-5,z:6.8,seed:62,w:28,h:32,p:2,style:'ginkgo'},{k:'tree',x:13,y:-7,z:10.5,seed:63,w:28,h:30,p:2,style:'moss'},{k:'tree',x:6,y:-9,z:16,seed:64,w:26,h:28,p:2,style:'moss'},
  ...scatter('bush',[[1,1.5],[1,9.5],[7.5,10.2],[11.5,10.3],[17.2,5.6],[3.2,.6],[11,.6]],{style:'ginkgo',w:12,h:7,p:2,seed:400}),
  ...scatter('bush',[[5,-5,7.4],[16,-5,7.8],[12,-5,6.4],[3,-7,10]],{w:12,h:6,p:2,seed:420}),
  {k:'drum',x:13.2,y:.6,z:0,shadow:.5},{k:'erhu',x:5.2,y:4.4,z:.55},{k:'chimes',x:2,y:.15,z:3.4,hang:true},{k:'chimes',x:15.6,y:.15,z:4.2,hang:true},{k:'chimes',x:6.8,y:-3.9,z:7.4,hang:true},
  {k:'banner',x:4.6,y:.2,z:1.8},{k:'banner',x:9.8,y:.2,z:1.2},
  ...[[1,.3,2.9],[2.8,.3,2.9],[5,.3,3.3],[6.6,.3,3.3],[10.2,.3,2.6],[12,.3,2.6],[14.4,.3,3.6],[16.4,.3,3.6]].map(([x,y,z])=>({k:'lanternLit',x,y,z})),
  {k:'table',x:13.3,y:5.9,z:.55},{k:'stool',x:12.4,y:6.6,z:0},{k:'sitter',x:14.3,y:6.6,z:0,shadow:.35},{k:'teapot',x:13.1,y:5.5,z:1.1},
  {k:'keeper',x:9.6,y:2.5,z:0,shadow:.35},{k:'cat',x:5.8,y:4.6,z:.55},{k:'keyboard',x:3.7,y:2,z:.95},{k:'guitar',x:2.6,y:2.3,z:0},
  ...scatter('bush',[[14.2,9],[14.2,4],[5,10.4],[9.5,10.4],[.8,5],[4.8,2.6],[8,4.4]],{style:'moss',w:12,h:7,p:2,seed:440}),
  {k:'player',x:7.5,y:6.5,z:0,shadow:.4}],
 wires:[{pts:[[20,-10,20],[-16,4,10]],sag:1.4,c:'tw1',hang:[{k:'cablecar',s:.42}]},{pts:[[0,10,.6],[-10,4,-11]],sag:.6,c:'tw1'},{pts:[[3,0,3.2],[14.5,6,3.2]],sag:.6,c:'br1',seed:2,hang:[{k:'lanternLit',s:.15},{k:'lanternLit',s:.32},{k:'lanternDead',s:.5},{k:'lanternLit',s:.68},{k:'lanternLit',s:.85}]},{pts:[[7.4,0,3.6],[1,9,.6]],sag:.5,c:'br1',seed:4,hang:[{k:'cloth',s:.3},{k:'cloth',s:.5},{k:'cloth',s:.7}]}],
 lights:[[1,.6,2.6],[2.8,.6,2.6],[5,.6,3],[10.2,.6,2.3],[14.4,.6,3.3],[16.4,.6,3.3]].map(([x,y,z],k)=>({x,y,z,c:WARM,i:1.6,r:2.2,flick:k===2})).concat([{x:9.6,y:1.4,z:1.4,c:JADE,i:.9,r:1.6},{x:-6,y:6,z:-11,c:WARM,i:1,r:2.5},{x:5,y:1.8,z:2.6,c:WARM,i:1.4,r:2.2},{x:9.5,y:3.3,z:2.6,c:WARM,i:1.4,r:2.2,flick:true},{x:12.7,y:5.1,z:2.6,c:WARM,i:1.4,r:2.2},{x:14.2,y:5,z:2.4,c:WARM,i:1.2,r:2}]),
 fx:{rays:{c:'255,205,140',from:[900,-30],n:7,a:.13},mist:{c:'160,130,170',a:.18,band:[.2,.95]},steam:[[13.3,5.7,1.1]],parts:[{kind:'leaf',n:26,box:[0,-2,18,11,.5,8],c:'214,178,106'},{kind:'firefly',n:14,box:[-14,-4,0,20,-14,-10],c:'240,210,150'}],grade:{c:'240,180,110',a:.08},tilt:[.14,.84],bloom:.4}};

// ---------- Tier 4: Line 2, now a garden station (brighter, pastel) ----------
const GARDEN={...HL,id:'line2',ox:250,oy:48,retro:{k:1.65,bias:-.1,tint:.72},aoK:.6,aoMin:.18,soft:2,
 bg:{stops:[[0,'#1e1830'],[.28,'#433457'],[.5,'#6f78a8'],[.68,'#c7809a'],[.84,'#e09f80'],[1,'#f2c39b']],sun:{x:430,y:150,r:24,col:'#fbe0c0'},layers:[{c:'tw4',base:150,hmin:30,hmax:110,wmin:8,wmax:14,gap:5,win:'br4',wd:.04,seed:71,par:3},{c:'tw3',base:175,hmin:30,hmax:120,wmin:10,wmax:18,gap:4,win:'br5',wd:.05,seed:72,par:7}]},
 sun:{dir:[.72,-.5,.3],col:[1.2,.64,.5]},amb:[.32,.35,.6],
 fog:{c:rgb('#6f78a8'),a:0,z:-.6,kz:.07,d0:-8,kd:.02,max:.85},
 boxes:[
  {x0:0,y0:0,x1:18,y1:13,z0:-12,z1:0,top:'plazaWarm',sx:'peachCer',sy:'peachCer',vines:.45,seed:4},
  {x0:2,y0:7,x1:16.5,y1:8.2,z0:0,z1:.02,top:'pianoKeys',noShadow:true},
  ...[[0,2.2],[3,5.8],[6.6,10],[10.8,13]].map(([a,b])=>({x0:0,y0:a,x1:.3,y1:b,z0:0,z1:.75,top:'marble',sx:'staveMarble',sy:'marble',seed:3})),
  {x0:0,y0:-5,x1:6,y1:0,z0:-1,z1:12,top:'leafTop'.replace('leafTop','lawn'),sx:'peachapt',sy:'peachapt',vines:.3,seed:171},
  {x0:6,y0:-5,x1:9,y1:0,z0:-1,z1:6,top:'lawn',sx:'peachapt',sy:'peachapt',vines:.5,seed:172},
  {x0:9,y0:-5,x1:14,y1:0,z0:-1,z1:15,top:'roofTar',sx:'peachapt',sy:'peachapt',vines:.22,seed:173},
  {x0:14,y0:-5,x1:18,y1:0,z0:-1,z1:8,top:'lawn',sx:'apt',sy:'apt',vines:.4,seed:174},
  {x0:10.6,y0:-5,x1:12,y1:30,z0:5,z1:5.8,top:'concrete',sx:'railBeam',sy:'railBeam',seed:5},
  {x0:10.3,y0:0,x1:12.3,y1:.1,z0:4.7,z1:7.4,sy:'dark',noShadow:true},
  {x0:10.75,y0:-3,x1:11.85,y1:3.4,z0:5.8,z1:6.9,top:'concrete',sx:'trainSide',sy:'trainSide'},
  {x0:11,y0:4.5,x1:11.6,y1:5.1,z0:0,z1:5,sx:'peachCer',sy:'peachCer'},{x0:11,y0:10.5,x1:11.6,y1:11.1,z0:0,z1:5,sx:'peachCer',sy:'peachCer'},
  {x0:13.4,y0:1.2,x1:13.6,y1:1.4,z0:0,z1:3,sx:'brass',sy:'brass'},{x0:17.4,y0:1.2,x1:17.6,y1:1.4,z0:0,z1:3,sx:'brass',sy:'brass'},{x0:13.4,y0:5.6,x1:13.6,y1:5.8,z0:0,z1:3,sx:'brass',sy:'brass'},{x0:17.4,y0:5.6,x1:17.6,y1:5.8,z0:0,z1:3,sx:'brass',sy:'brass'},
  {x0:13.2,y0:1,x1:17.8,y1:6,z0:3,z1:3.15,top:'glass',sx:'brass',sy:'brass',noShadow:true},
  {x0:3.6,y0:3.6,x1:6.8,y1:6.4,z0:0,z1:.5,top:'pond',sx:'marble',sy:'marble'},{x0:4.9,y0:4.7,x1:5.5,y1:5.3,z0:.5,z1:1.4,top:'marble',sx:'marble',sy:'marble'},
  {x0:1,y0:9,x1:4,y1:12,z0:0,z1:.4,top:'flowerbed',sx:'marble',sy:'marble'},{x0:13.5,y0:9,x1:16.5,y1:11.6,z0:0,z1:.4,top:'flowerbed',sx:'marble',sy:'marble'},{x0:7,y0:1,x1:9.5,y1:2.6,z0:0,z1:.4,top:'flowerbed',sx:'marble',sy:'marble'},
  {x0:-30,y0:-30,x1:-.6,y1:50,z0:-30,z1:-10,top:'roofTar',sx:'pinkapt',sy:'pinkapt'},
  ...lowerCity(-18,-1,-10,30,-10,81,{top:['roofTar','mossTop','plaza'],sx:['pinkapt','apt'],sy:['pinkapt','apt'],hmin:2,hvar:5,vines:.35})],
 sprites:[
  {k:'tree',x:2.5,y:10.5,z:.4,seed:81,w:34,h:40,p:2,style:'blossom',shadow:2},{k:'tree',x:15,y:10.3,z:.4,seed:82,w:32,h:38,p:2,style:'leaf',shadow:2},{k:'tree',x:8.2,y:1.8,z:.4,seed:83,w:30,h:36,p:2,style:'wisteria',shadow:1.8},
  {k:'tree',x:7.5,y:-2.5,z:6,seed:84,w:28,h:32,p:2,style:'blossom'},{k:'tree',x:16,y:-2.5,z:8,seed:85,w:28,h:30,p:2,style:'leaf'},{k:'tree',x:3,y:-2.5,z:12,seed:86,w:26,h:28,p:2,style:'wisteria'},
  ...scatter('bush',[[1,1.2],[1,6.3],[6.2,11.8],[9.6,12.2],[12.8,12.4],[17.3,8],[12.8,1],[16.8,6.8],[9.8,4.5],[2.6,2.8]],{style:'hydrangea',w:14,h:8,p:2,seed:500}),
  ...scatter('bush',[[10.7,5.2,5.8],[10.7,9,5.8],[11.9,7,5.8]],{style:'wisteria',w:10,h:4,p:2,seed:520}),
  ...scatter('tree',[[11,6.2,4.8],[11.3,9.4,4.8]],{style:'wisteria',w:14,h:18,p:2,seed:530}),
  ...scatter('bush',[[-6,4,-8],[-3,12,-7],[-10,9,-6]],{style:'leaf',w:16,h:8,p:2,seed:540}),
  {k:'bench',x:9.2,y:4.6,z:0},{k:'bench',x:6.6,y:10.9,z:0},{k:'cello',x:10.1,y:4.4,z:0},{k:'clock',x:12.6,y:6.6,z:0,shadow:.3},{k:'bell',x:15.5,y:3.4,z:3,hang:true},
  {k:'lamp',x:.5,y:2.6,z:.75,h:18},{k:'lamp',x:.5,y:10.4,z:.75,h:18},
  {k:'player',x:7.5,y:6.4,z:0,shadow:.4},{k:'grunt',x:13.5,y:3.6,z:0,shadow:.5},{k:'flyer',x:4,y:8,z:1.3,shadow:.4}],
 wires:[],
 lights:[{x:.7,y:2.8,z:2.5,c:SODIUM,i:1.7,r:2.6},{x:.7,y:10.6,z:2.5,c:SODIUM,i:1.7,r:2.6,flick:true},{x:15.5,y:3.6,z:2.6,c:SODIUM,i:1.6,r:2.8},{x:11.3,y:1.5,z:6.2,c:JADE,i:1.2,r:2.4},{x:7.8,y:6.7,z:1,c:JADE,i:.7,r:1.5},{x:15.6,y:2.5,z:3.1,c:WARM,i:1.2,r:2.4}],
 fx:{rays:{c:'255,160,130',from:[860,300],n:6,a:.12},mist:{c:'110,110,170',a:.22,band:[.15,.9]},parts:[{kind:'leaf',n:30,box:[0,-2,18,13,.5,7],c:'230,150,175'},{kind:'paper',n:5,box:[0,0,18,13,.3,4],c:'235,215,225'},{kind:'firefly',n:12,box:[0,0,18,13,.4,3],c:'255,190,140'}],
   trace:{from:[7.75,6.4,.55],to:[13.5,3.6,.45]},grade:{c:'255,140,120',a:.08},tilt:[.14,.84],bloom:.3}};

// ---------- Tier 5: Fog Crown, the pavilion garden (brightest) ----------
const PIPES=Array.from({length:10},(_,k)=>{const h=1.4+Math.sin(k*.6)*1.1+Math.sin(k*1.4)*.4+1.2;return [{x0:1+k*1.15,y0:-1.6,x1:1.45+k*1.15,y1:-1.15,z0:-1,z1:h,top:'brass',sx:'marble',sy:'marble'},{x0:.95+k*1.15,y0:-1.65,x1:1.5+k*1.15,y1:-1.05,z0:h,z1:h+.2,top:'brass',sx:'brass',sy:'brass'}];}).flat();
const CROWN3={...HL,id:'crown',ox:250,oy:92,retro:{k:1.6,bias:-.05,tint:.72},aoK:.6,aoMin:.18,soft:2,
 bg:{stops:[[0,'#1e1830'],[.24,'#433457'],[.44,'#6f78a8'],[.6,'#c7809a'],[.74,'#e09f80'],[1,'#9b5a7a']],sun:{x:110,y:150,r:28,col:'#fbe0c0'},clouds:{top:'240,170,160',mid:'200,130,150',base:'120,90,140'},layers:[{c:'tw4',base:118,hmin:10,hmax:50,wmin:8,wmax:14,gap:20,win:'br5',wd:.03,seed:91,par:2}]},
 sun:{dir:[-.72,-.5,.26],col:[1.25,.66,.52]},amb:[.32,.34,.6],
 fog:{c:rgb('#c7809a'),a:-.05,z:-.4,kz:.1,d0:-8,kd:.015,max:.85},
 boxes:[
  {x0:0,y0:0,x1:17,y1:12,z0:-14,z1:0,top:'marbleTile',sx:'peachCer',sy:'peachCer',vines:.35,seed:2},
  {x0:.6,y0:7,x1:6.5,y1:11.4,z0:0,z1:.04,top:'lawn'},{x0:11,y0:.6,x1:16.4,y1:4,z0:0,z1:.04,top:'lawn'},
  ...[[0,3.4],[4.4,8],[9,12]].map(([a,b])=>({x0:0,y0:a,x1:.35,y1:b,z0:0,z1:.8,top:'marble',sx:'staveMarble',sy:'marble',seed:5})),
  ...[[0,6],[7.4,12],[13,17]].map(([a,b])=>({x0:a,y0:11.65,x1:b,y1:12,z0:0,z1:.8,top:'marble',sx:'marble',sy:'staveMarble',seed:6})),
  ...PIPES,
  {x0:0,y0:-6,x1:17,y1:-2,z0:-1,z1:1.2,top:'lawn',sx:'marble',sy:'marble'},
  {x0:12,y0:-6,x1:17,y1:-2.2,z0:1.2,z1:5,top:'glass',sx:'glass',sy:'glass',noShadow:true},
  ...[[4,2],[8,2],[4,5.4],[8,5.4]].map(([x,y])=>({x0:x,y0:y,x1:x+.4,y1:y+.4,z0:0,z1:3,top:'marble',sx:'marble',sy:'marble'})),
  {x0:3.5,y0:1.5,x1:8.9,y1:6.3,z0:3,z1:3.35,top:'roofGlaze',sx:'brass',sy:'brass'},{x0:4.6,y0:2.6,x1:7.8,y1:5.2,z0:3.35,z1:4.4,top:'roofGlaze',sx:'marble',sy:'marble'},{x0:6,y0:3.7,x1:6.4,y1:4.1,z0:4.4,z1:5,top:'brass',sx:'brass',sy:'brass'},
  {x0:3.7,y0:1.7,x1:8.7,y1:6.1,z0:0,z1:.15,top:'marble',sx:'marble',sy:'marble'},
  {x0:5.2,y0:3.3,x1:6.9,y1:4.5,z0:.6,z1:.95,top:'lacquer',sx:'lacquer',sy:'pianoFront'},{x0:5.4,y0:3.4,x1:5.55,y1:3.55,z0:.15,z1:.6,sx:'lacquer',sy:'lacquer'},{x0:6.6,y0:4.2,x1:6.75,y1:4.35,z0:.15,z1:.6,sx:'lacquer',sy:'lacquer'},
  {x0:9.4,y0:5.8,x1:14.6,y1:10.4,z0:-.3,z1:.04,top:'pond',sx:'marble',sy:'marble',noShadow:true},
  {x0:9.2,y0:5.6,x1:14.8,y1:5.8,z0:-.3,z1:.2,top:'marble',sx:'marble',sy:'marble'},{x0:9.2,y0:10.4,x1:14.8,y1:10.6,z0:-.3,z1:.2,top:'marble',sx:'marble',sy:'marble'},
  {x0:9.2,y0:5.6,x1:9.4,y1:10.6,z0:-.3,z1:.2,top:'marble',sx:'marble',sy:'marble'},{x0:14.6,y0:5.6,x1:14.8,y1:10.6,z0:-.3,z1:.2,top:'marble',sx:'marble',sy:'marble'},
  {x0:-12,y0:-4,x1:-5,y1:4,z0:-30,z1:-6,top:'lawn',sx:'peachapt',sy:'peachapt',vines:.3,seed:191},{x0:-11,y0:7,x1:-6,y1:13,z0:-30,z1:-8,top:'roofGlaze',sx:'peachapt',sy:'peachapt',seed:192},
  {x0:-16,y0:15,x1:-10,y1:21,z0:-30,z1:-7,top:'lawn',sx:'apt',sy:'apt',vines:.3,seed:193},{x0:20,y0:-14,x1:26,y1:-8,z0:-30,z1:-4,top:'lawn',sx:'peachapt',sy:'peachapt',seed:194}],
 sprites:[
  {k:'tree',x:2,y:9.5,z:0,seed:91,w:38,h:44,p:2,style:'blossom',shadow:2.2},{k:'tree',x:15.6,y:8.2,z:0,seed:92,w:34,h:44,p:2,style:'willow',shadow:2},{k:'tree',x:13.5,y:2,z:0,seed:93,w:30,h:36,p:2,style:'blossom',shadow:1.8},
  {k:'tree',x:2,y:-3.5,z:1.2,seed:94,w:28,h:32,p:2,style:'leaf'},{k:'tree',x:9.5,y:-3.5,z:1.2,seed:95,w:26,h:30,p:2,style:'blossom'},
  {k:'tree',x:-8,y:0,z:-6,seed:96,w:30,h:34,p:2,style:'blossom'},{k:'tree',x:-13,y:18,z:-7,seed:97,w:28,h:30,p:2,style:'leaf'},
  ...scatter('bush',[[1,6.4],[5,7.5],[1.2,1.2],[16.4,11],[11,11.2],[8.5,9],[16,4.6],[11.5,1],[3.5,11.2]],{style:'hydrangea',w:14,h:8,p:2,seed:600}),
  ...scatter('bush',[[3,6.8],[6,10.5],[12.5,3.6],[16.5,1],[10,4.6]],{style:'flowers',w:14,h:7,p:2,seed:620}),
  {k:'gramophone',x:9.6,y:3.6,z:0},{k:'lamp',x:.4,y:4,z:.8,h:14},{k:'lamp',x:.4,y:8.6,z:.8,h:14},{k:'lanternLit',x:6,y:3.9,z:3,hang:true},{k:'urn',x:3.4,y:1.4,z:.15},{k:'urn',x:9.2,y:6.6,z:.2},{k:'sheet',x:7.8,y:6.8,z:0},{k:'sheet',x:3,y:5,z:0},{k:'bench',x:11.8,y:11,z:0},
  {k:'player',x:7,y:8.6,z:0,shadow:.4},{k:'flyer',x:12,y:8,z:1.4,shadow:.4},{k:'flyer',x:3.4,y:4,z:1.6,shadow:.4}],
 wires:[],
 lights:[{x:6,y:3.9,z:2.6,c:WARM,i:1.8,r:2.6,flick:true},{x:7.3,y:8.9,z:1,c:JADE,i:.7,r:1.5},{x:14,y:-4,z:3,c:WARM,i:1.4,r:3},{x:9.8,y:3.8,z:.9,c:WARM,i:1,r:1.6},{x:.6,y:4,z:1.6,c:SODIUM,i:1.2,r:2.2},{x:.6,y:8.6,z:1.6,c:SODIUM,i:1.2,r:2.2}],
 fx:{rays:{c:'255,170,140',from:[220,300],ang:-.05,n:7,a:.13},mist:{c:'170,120,160',a:.24,band:[.55,1]},parts:[{kind:'leaf',n:36,box:[-2,-4,18,12,.5,8],c:'230,150,175'},{kind:'paper',n:4,box:[0,0,16,12,.3,4],c:'235,215,225'},{kind:'firefly',n:14,box:[0,0,16,12,.4,3],c:'255,190,140'}],
   trace:{from:[7.25,8.6,.55],to:[12,8,1.8]},grade:{c:'255,140,120',a:.08},tilt:[.14,.84],bloom:.3}};

const ISO3=[SILT3,STILT3,LEDGE,GARDEN,CROWN3];
const PLAYER_OF=S=>S.sprites.find(s=>s.k==='player');
// ---------- Plazas: large, sprawling rooms (960x540 low-res, 1 m = 32 px across) ----------
const PL={W:960,H:540,a:16,b:8,c:15,ox:432,oy:78,tpm:8,spx:2,wpx:1};
Object.assign(SPR,{
 stand:{rows:['aaaaa','abbba','aaaaa','..c..','..c..','..c..','..c..','.c.c.','c...c'],map:{a:'co1',b:'tw7',c:'co1'}},
 mic:{rows:['.a.','aba','.a.','.c.','.c.','.c.','.c.','.c.','.c.','.c.','ccc'],map:{a:'co2',b:'co4',c:'co1'}},
 drums:{rows:['..a.......a..','.aaa.....aaa.','..c..bbb..c..','.ddd.beb.ddd.','deeedbbbdeeed','deeed.c.deeed','.ddd.c.c.ddd.','.c.c.....c.c.'],map:{a:'br5',b:'ru1',c:'co1',d:'ru2',e:'pe3'}},
 statue:{rows:['...aa...','..abba..','...aa...','.aaaaa.b','a.aaa..b','..aaa...','..a.a...','..a.a...','.aa.aa..'],map:{a:'br3',b:'br4'}},
 sampan:{rows:['a..........a','abbbbbbbbbba','.accccccccа.'.replace('а','a'),'..aaaaaaaa..'],map:{a:'br1',b:'br2',c:'br3'}},
});
function rowAlong(axis,from,to,depth,seed,o={}){const out=[];let p=from,k=0;while(p<to-.5){const w=Math.min(to-p,(o.wmin||3)+h3(k,1,seed)*((o.wvar||3))),h=(o.hmin||5)+h3(k,2,seed)*(o.hvar||9),
  pick=(a,j)=>Array.isArray(a)?a[(h3(k,j,seed)*a.length)|0]:a,B=axis==='y'?{x0:-depth,y0:p,x1:0,y1:p+w}:{x0:p,y0:-depth,x1:p+w,y1:0};
  Object.assign(B,{z0:-1,z1:h,top:pick(o.top||'roofTar',3),sx:pick(o.face||'apt',4),sy:pick(o.face||'apt',5),vines:o.vines,seed:(h3(k,6,seed)*900)|0});out.push(B);
  if(o.signs&&h3(k,7,seed)<.45){const sc=pick(o.signs,8),z=2+h3(k,9,seed)*3,m=p+w*.4;out.push(axis==='y'?{x0:0,y0:m,x1:.22,y1:m+1,z0:z,z1:z+3,top:'concrete',sx:sc,sy:'concrete'}:{x0:m,y0:0,x1:m+1,y1:.22,z0:z,z1:z+3,top:'concrete',sx:'concrete',sy:sc});}
  p+=w;k++;}return out;}
function stall(x,y,w,d,seed,top='timber'){return [{x0:x,y0:y,x1:x+w,y1:y+d*.45,z0:0,z1:.9,top,sx:'timber',sy:'timber',seed},{x0:x-.2,y0:y-.2,x1:x+w+.2,y1:y+d+.2,z0:1.8,z1:1.9,top:'tarp',sx:'tarp',sy:'tarp',seed:seed%4},
  {x0:x+w,y0:y+d,x1:x+w+.1,y1:y+d+.1,z0:0,z1:1.8,sx:'concrete',sy:'concrete'},{x0:x-.1,y0:y+d,x1:x,y1:y+d+.1,z0:0,z1:1.8,sx:'concrete',sy:'concrete'}];}
function planter(x,y,w,d,top='mossTop',side='brick',h=.6){return {x0:x,y0:y,x1:x+w,y1:y+d,z0:0,z1:h,top,sx:side,sy:side};}

// A: The Drowned Bandstand (The Silt): four islands split by flooded channels, a bandstand in the middle
const BAND=[[13.6,10.9],[18.4,10.9],[13.6,15.4],[18.4,15.4],[16,10.6],[16,15.7]];
const PLAZA_A={...PL,id:'plazaA',retro:{k:1.7,bias:-.15,tint:.5},aoK:.55,aoMin:.2,soft:2,
 bg:{stops:[[0,'#120e1c'],[.5,'#1e1830'],[1,'#2a3f2e']],layers:[{c:'tw2',base:90,hmin:30,hmax:80,wmin:8,wmax:16,gap:4,win:'br3',wd:.04,seed:81,par:3}]},
 sun:{dir:[-.35,-.5,.78],col:[.32,.4,.38]},amb:[.42,.44,.54],
 fog:{c:rgb('#2a3f2e'),a:.04,z:1,kz:.08,d0:-10,kd:.012,max:.8},
 boxes:[
  {x0:-40,y0:-40,x1:80,y1:80,z0:-6,z1:-.35,top:'water',seam:-100,noShadow:true},
  ...[[0,0,15,12],[17.5,0,32,12],[0,14.5,15,26],[17.5,14.5,32,26]].map(([a,b,c,d],k)=>({x0:a,y0:b,x1:c,y1:d,z0:-6,z1:0,top:k%2?'plaza':'silt',sx:'stave',sy:'concreteMoss',flood:5.6,seed:k+3})),
  {x0:13.2,y0:10.4,x1:18.8,y1:16,z0:-6,z1:.35,top:'plaza',sx:'stave',sy:'stave',seed:9,flood:5.8},
  ...BAND.map(([x,y])=>({x0:x-.18,y0:y-.18,x1:x+.18,y1:y+.18,z0:.35,z1:3.2,sx:'brass',sy:'brass',flood:.7})),
  {x0:13,y0:10.2,x1:19,y1:16.2,z0:3.2,z1:3.45,top:'roofTile',sx:'brass',sy:'brass'},{x0:14.2,y0:11.4,x1:17.8,y1:15,z0:3.45,z1:4.3,top:'roofTile',sx:'timber',sy:'timber'},
  {x0:15.2,y0:12.6,x1:16.9,y1:13.8,z0:.75,z1:1.1,top:'lacquer',sx:'lacquer',sy:'pianoFront'},{x0:15.3,y0:12.7,x1:16.8,y1:13.7,z0:.35,z1:.75,sx:'lacquer',sy:'lacquer'},
  ...[[15,5.2],[15,19.6]].map(([x,y])=>({x0:x,y0:y,x1:x+2.5,y1:y+1.6,z0:-.2,z1:.12,top:'timber',sx:'timber',sy:'timber'})),
  ...[[6.6,12],[24.4,12]].map(([x,y])=>({x0:x,y0:y,x1:x+1.6,y1:y+2.5,z0:-.2,z1:.12,top:'timber',sx:'timber',sy:'timber'})),
  ...stall(3,3,2.4,1.6,1),...stall(8,2.4,2.4,1.6,2),...stall(21,3,2.6,1.6,3),...stall(26.5,6,2.4,1.6,1),...stall(4,19,2.4,1.6,2),...stall(25,20,2.6,1.6,3),
  planter(10,7.5,2,2),planter(21.5,17.5,2,2),planter(4.5,8.5,1.6,1.6),
  ...[[12,4],[29,2],[2,22],[29,24],[9,23]].map(([x,y],k)=>({x0:x,y0:y,x1:x+1,y1:y+1,z0:0,z1:.8,top:'timber',sx:'timber',sy:'timber',seed:k})),
  ...rowAlong('y',0,30,6,11,{face:['brick','apt','pinkapt','rust'],top:['roofTar','mossTop','rust'],hmin:4,hvar:8,vines:.45,signs:['signDead','signJade']}),
  ...rowAlong('x',0,36,6,12,{face:['apt','pinkapt','brick'],top:['roofTar','mossTop'],hmin:6,hvar:10,vines:.35,signs:['signDead','signSodium']}),
  {x0:-6,y0:-6,x1:0,y1:0,z0:-1,z1:15,top:'roofTar',sx:'apt',sy:'apt',vines:.3},
  {x0:34,y0:-14,x1:38,y1:-10,z0:-6,z1:26,top:'concrete',sx:'concreteMoss',sy:'concreteMoss',vines:.3,flood:5.4}],
 sprites:[
  ...BAND.slice(0,4).map(([x,y])=>({k:'lanternLit',x:x+.25,y:y+.25,z:3.2,hang:true})),
  {k:'stand',x:14.4,y:14.6,z:.35},{k:'stand',x:17.6,y:11.8,z:.35},{k:'stand',x:14.2,y:11.6,z:.35},{k:'horn',x:17.4,y:15,z:.35},
  ...scatter('bush',[[14.6,4],[17.9,8],[14.6,17],[17.9,22],[1,12.6],[31,12.4],[10,12.2],[22,12.3],[5,14.8],[27,14.8],[30.5,9],[1,25]],{style:'reeds',w:12,h:9,p:2,seed:700}),
  ...scatter('tree',[[11,8.5,.6],[22.5,18.5,.6],[2.5,6.5,0],[30,17,0],[6,24,0],[27.5,10,0]],{style:'willow',w:30,h:38,p:2,seed:710,shadow:1.6}),
  ...scatter('bush',[[5.3,9.3,.6],[8,16],[24,8],[11,21],[19.5,3.8],[29,21.5]],{style:'moss',w:12,h:7,p:2,seed:720}),
  {k:'sampan',x:16.2,y:24,z:-.35},{k:'sampan',x:6,y:13.2,z:-.35},{k:'lamp',x:13,y:9.8,z:0,h:20},{k:'lamp',x:19.2,y:16.8,z:0,h:20},{k:'lamp',x:1,y:1,z:0,h:20},
  {k:'player',x:9,y:17.5,z:0,shadow:.4},...scatter('grunt',[[20,6],[25,9],[22,22],[27,18],[7,6]],{shadow:.5})],
 wires:[{pts:[[0,8,7],[13,10.4,3.4]],sag:.6,c:'tw0',hang:[{k:'lanternLit',s:.3},{k:'lanternDead',s:.55},{k:'lanternLit',s:.8}]},{pts:[[19,16,3.4],[32,20,0]],sag:.3,c:'tw0'},{pts:[[24,0,9],[19,10.2,3.4]],sag:.5,c:'tw0',hang:[{k:'lanternLit',s:.4},{k:'lanternLit',s:.75}]}],
 lights:[...BAND.slice(0,4).map(([x,y])=>({x:x+.25,y:y+.4,z:2.6,c:WARM,i:1.7,r:2.4,flick:x<15})),{x:13,y:10,z:2.8,c:SODIUM,i:1.4,r:2.8},{x:19.2,y:17,z:2.8,c:SODIUM,i:1.4,r:2.8,flick:true},{x:1,y:1.2,z:2.8,c:SODIUM,i:1.2,r:2.6},{x:9.2,y:17.8,z:1,c:JADE,i:.7,r:1.6}],
 fx:{mist:{c:'80,120,95',a:.22,band:[.3,.95]},sparkle:{box:[-4,-4,36,30,-.35],c:'200,210,170'},parts:[{kind:'firefly',n:50,box:[0,0,32,26,.3,2.5],c:'180,225,150'}],trace:{from:[9.25,17.5,.55],to:[13.6,15.4,.9]},grade:{c:'40,80,60',a:.08},tilt:[.1,.9],bloom:.35},
 plan:{size:[32,26],entries:[[-0.5,13,'Flood stair (west)'],[16,-0.5,'Market lane (north)'],[32.5,13,'Barge quay (east)']],spawns:[[24,6],[26,20],[6,5],[6,22]],player:[9,17.5],
   notes:['Four islands joined by four bridges: every fight has a choke point and a way round.','The bandstand is the centre landmark and the only raised ground (0.35 m).','Channels block walking but not notes, so ranged play across water is a tactic.']}};

// B: Lantern Terrace Market (Hotpot Stairs): stall grid, lantern canopy, a KTV stage
const PLAZA_B={...PL,id:'plazaB',retro:{k:1.7,bias:.15,tint:.55},aoK:.6,aoMin:.18,soft:2,
 bg:{stops:[[0,'#1e1830'],[.35,'#433457'],[.7,'#7d6585'],[1,'#94683a']],layers:[{c:'tw4',base:100,hmin:40,hmax:110,wmin:6,wmax:14,gap:3,win:'br5',wd:.04,seed:91,par:3}]},
 sun:{dir:[.5,-.62,.5],col:[1.0,.72,.5]},amb:[.4,.34,.52],
 fog:{c:rgb('#5e4a6e'),a:0,z:-.6,kz:.07,d0:-12,kd:.012,max:.85},
 boxes:[
  {x0:0,y0:0,x1:34,y1:27,z0:-12,z1:0,top:'plaza',sx:'rock',sy:'rock',vines:.5,seed:3},
  ...[0,1,2].flatMap(r=>[0,1,2,3].map(c=>stall(3+c*5.2,4+r*5.5,2.6,1.7,r*4+c+1))).flat(),
  {x0:25,y0:2,x1:32,y1:8,z0:0,z1:.7,top:'timber',sx:'timber',sy:'stave',seed:4},
  {x0:25.2,y0:2.1,x1:26,y1:2.8,z0:.7,z1:2.3,top:'concrete',sx:'speaker',sy:'speaker'},{x0:31,y0:2.1,x1:31.8,y1:2.8,z0:.7,z1:2.3,top:'concrete',sx:'speaker',sy:'speaker'},
  {x0:25,y0:2,x1:32,y1:2.25,z0:3.6,z1:4.4,top:'concrete',sx:'concrete',sy:'signRose'},
  {x0:12.5,y0:20,x1:17.5,y1:24.5,z0:0,z1:.6,top:'mossTop',sx:'brick',sy:'brick'},
  ...[[23,14],[23,17],[26,15.5],[29,14],[29,17]].map(([x,y],k)=>({x0:x,y0:y,x1:x+1.4,y1:y+1,z0:0,z1:.75,top:'timber',sx:'timber',sy:'timber',seed:k})),
  ...[[2,22],[7,24],[22,24],[30,22],[33,10]].map(([x,y])=>({x0:x,y0:y,x1:x+1.2,y1:y+1.2,z0:0,z1:.8,top:'rust',sx:'rust',sy:'rust'})),
  ...rowAlong('y',0,30,6,21,{face:['pinkapt','apt'],top:['roofTar','mossTop'],hmin:8,hvar:12,vines:.35,signs:['signRose','signJade','signSodium','signDead']}),
  ...rowAlong('x',0,36,6,22,{face:['apt','pinkapt'],top:['roofTar','mossTop'],hmin:9,hvar:12,vines:.3,signs:['signRose','signJade','signDead']}),
  {x0:-6,y0:-6,x1:0,y1:0,z0:-1,z1:20,top:'roofTar',sx:'apt',sy:'apt',vines:.3}],
 sprites:[
  ...[0,1,2].flatMap(r=>[0,1,2,3].map(c=>({k:'lanternLit',x:4.3+c*5.2,y:6.2+r*5.5,z:1.8,hang:true}))),
  {k:'tree',x:15,y:22.2,z:.6,seed:31,w:44,h:50,p:2,style:'moss',shadow:2.6},{k:'tree',x:13.3,y:20.8,z:.6,seed:32,w:28,h:34,p:2,style:'moss',shadow:1.6},
  ...scatter('tree',[[1.5,2,0],[32.5,25,0],[1.5,15,0],[22,1.2,0]],{style:'moss',w:28,h:34,p:2,seed:740,shadow:1.6}),
  ...scatter('bush',[[13,24.2,.6],[17.2,20.3,.6],[2,9],[2,20],[33,20],[33,4],[10,26],[24,26],[20,11],[8,14]],{style:'moss',w:14,h:8,p:2,seed:750}),
  {k:'drums',x:28.5,y:4,z:.7},{k:'mic',x:27,y:6.5,z:.7},{k:'mic',x:30,y:6.8,z:.7},{k:'keyboard',x:29.5,y:5.8,z:.7},
  ...scatter('table',[[23.7,14.5],[29.7,17.5],[26.7,16]],{}),...scatter('stool',[[23,15.3],[25.2,14.3],[29,18.2],[31.2,17.2],[26,16.8]],{}),
  ...scatter('scooter',[[11,2],[11.8,2.6],[20,25],[3,12.2]],{shadow:.5}),...scatter('cassette',[[9,15],[18,9],[24,12],[6,20]],{}),
  {k:'player',x:12.5,y:16,z:0,shadow:.4},...scatter('grunt',[[18.5,6],[23.5,9.5],[7,20],[20,19]],{shadow:.5}),{k:'flyer',x:28,y:11,z:1.4,shadow:.4}],
 wires:[
  ...[0,1,2,3,4].map(k=>({pts:[[0,3+k*5.5,6.5],[24,k*1.2-.2,7.5]],sag:.9,c:'tw0',hang:[.18,.36,.54,.72,.9].map((s,j)=>({k:(j+k)%4===2?'lanternDead':'lanternLit',s}))})),
  {pts:[[0,28,6],[30,0,8]],sag:1.2,c:'co1',seed:5,hang:[.2,.3,.4,.5,.6,.7,.8].map(s=>({k:'cloth',s}))}],
 lights:[...[0,1,2].flatMap(r=>[0,1,2,3].map(c=>({x:4.3+c*5.2,y:6.4+r*5.5,z:1.4,c:WARM,i:1.3,r:2,flick:(r+c)%5===0}))),
  {x:28.5,y:3.4,z:3.2,c:ROSE,i:1.8,r:3.2,flick:true},{x:26.7,y:16.2,z:1,c:rgb('#ff8a5c'),i:1.2,r:1.8},{x:12.7,y:16.3,z:1,c:JADE,i:.7,r:1.6}],
 fx:{mist:{c:'150,120,170',a:.18,band:[.05,.5]},steam:[[23.7,14.5,.8],[29.7,17.5,.8],[26.7,16,.8]],parts:[{kind:'leaf',n:30,box:[0,0,34,27,1,8],c:'130,140,80'},{kind:'dust',n:40,box:[0,0,34,27,.3,5],c:'255,220,180'},{kind:'paper',n:6,box:[0,0,34,27,.3,4],c:'230,220,235'}],
   trace:{from:[12.75,16,.55],to:[20,19,.45]},grade:{c:'200,150,170',a:.06},tilt:[.1,.9],bloom:.35},
 plan:{size:[34,27],entries:[[-0.5,13,'Stair street (west)'],[17,-0.5,'Alley (north)'],[34.5,13,'Ledge steps (east)']],spawns:[[30,11],[20,2],[5,25],[30,24]],player:[12.5,16],
   notes:['A 4 × 3 grid of stalls makes lanes: line-of-sight is long down the lanes and short across them.','The stage on the north-east corner is the arena landmark and a ranged-enemy perch.','Hotpot tables and the banyan planter give a soft-cover pocket in the south.']}};

// C: Dawn Concourse (Line 2): a vast station forecourt under twin viaducts at sunrise
const PLAZA_C={...PL,id:'plazaC',retro:{k:1.65,bias:-.1,tint:.72},aoK:.6,aoMin:.18,soft:2,
 bg:{stops:[[0,'#1e1830'],[.28,'#433457'],[.5,'#6f78a8'],[.68,'#c7809a'],[.84,'#e09f80'],[1,'#f2c39b']],sun:{x:860,y:300,r:44,col:'#fbe0c0'},layers:[{c:'tw4',base:150,hmin:40,hmax:130,wmin:8,wmax:16,gap:5,win:'br4',wd:.04,seed:95,par:3},{c:'tw3',base:200,hmin:40,hmax:160,wmin:10,wmax:20,gap:4,win:'br5',wd:.05,seed:96,par:7}]},
 sun:{dir:[.72,-.5,.3],col:[1.2,.64,.5]},amb:[.32,.35,.6],
 fog:{c:rgb('#6f78a8'),a:0,z:-.6,kz:.07,d0:-12,kd:.012,max:.85},
 boxes:[
  {x0:0,y0:0,x1:34,y1:28,z0:-12,z1:0,top:'plazaWarm',sx:'peachCer',sy:'peachCer',vines:.45,seed:4},
  {x0:1.5,y0:15,x1:32.5,y1:16.4,z0:0,z1:.02,top:'pianoKeys',noShadow:true},{x0:1.5,y0:8,x1:32.5,y1:9.4,z0:0,z1:.02,top:'pianoKeys',noShadow:true},
  ...[9.5,22.5].flatMap(x=>[{x0:x,y0:-12,x1:x+1.4,y1:40,z0:5,z1:5.8,top:'concrete',sx:'railBeam',sy:'railBeam',seed:5},...[4,11,18,25].map(y=>({x0:x+.4,y0:y,x1:x+1,y1:y+.6,z0:0,z1:5,sx:'peachCer',sy:'peachCer'}))]),
  {x0:9.65,y0:-2,x1:10.75,y1:7,z0:5.8,z1:6.9,top:'concrete',sx:'trainSide',sy:'trainSide'},
  {x0:14.5,y0:10.5,x1:19.5,y1:13.5,z0:0,z1:.5,top:'pond',sx:'marble',sy:'marble'},{x0:16.5,y0:11.5,x1:17.5,y1:12.5,z0:.5,z1:1.6,top:'marble',sx:'staveMarble',sy:'staveMarble'},
  ...[0,1,2,3].flatMap(c=>[0,1,2].map(r=>planter(2.2+c*7.6+(c>1?2:0),3+r*9.6,2.2,2.2,'flowerbed','marble',.45))),
  {x0:26,y0:-1,x1:34,y1:5,z0:3.4,z1:3.55,top:'glass',sx:'brass',sy:'brass',noShadow:true},
  ...[[26,4.8],[33.8,4.8],[29.9,4.8]].map(([x,y])=>({x0:x,y0:y,x1:x+.2,y1:y+.2,z0:0,z1:3.4,sx:'brass',sy:'brass'})),
  ...rowAlong('y',0,32,6,31,{face:['peachapt','peachapt','apt'],top:['lawn','roofTar','roofGlaze'],hmin:8,hvar:12,vines:.35}),
  ...rowAlong('x',0,26,6,32,{face:['peachapt','apt'],top:['lawn','roofTar'],hmin:9,hvar:12,vines:.3}),
  {x0:26,y0:-6,x1:36,y1:-1,z0:-1,z1:7,top:'roofGlaze',sx:'peachapt',sy:'glass',seed:33},
  {x0:-6,y0:-6,x1:0,y1:0,z0:-1,z1:18,top:'lawn',sx:'peachapt',sy:'peachapt',vines:.3}],
 sprites:[
  ...[0,1,2,3].flatMap(c=>[0,1,2].map(r=>({k:'tree',x:3.3+c*7.6+(c>1?2:0),y:4.1+r*9.6,z:.45,seed:800+c*3+r,w:32,h:38,p:2,style:(c+r)%3===0?'wisteria':'blossom',shadow:1.8}))),
  {k:'statue',x:17,y:12,z:1.6},...scatter('bench',[[13.5,11],[20,13],[6,13],[28,13],[6,19.5],[28,19.5]],{}),
  ...scatter('lamp',[[1,8],[1,16],[33,8],[33,16],[13,1],[21,1],[13,27],[21,27]],{h:20}),
  {k:'cello',x:20.8,y:12.9,z:0},{k:'bell',x:29.9,y:4.6,z:3.4,hang:true},{k:'clock',x:24.5,y:12.2,z:0,shadow:.3},
  ...scatter('bush',[[10.2,3.2,5.8],[10.2,12,5.8],[23.2,8,5.8],[23.2,20,5.8]],{style:'wisteria',w:10,h:4,p:2,seed:830}),
  ...scatter('tree',[[10.2,7,4.9],[10.2,19,4.9],[23.2,14,4.9],[23.2,25,4.9]],{style:'wisteria',w:14,h:18,p:2,seed:840}),
  ...scatter('bush',[[1,2],[1,26],[33,26],[12,27.4],[25,27.4],[33,11],[1,11.5]],{style:'hydrangea',w:14,h:8,p:2,seed:850}),
  {k:'player',x:16,y:18.5,z:0,shadow:.4},...scatter('grunt',[[6,6],[28,9],[27,23],[5,24]],{shadow:.5}),...scatter('flyer',[[17,6,1.5],[12,22,1.4]],{shadow:.4})],
 wires:[],
 lights:[...[[1,8],[1,16],[33,8],[33,16],[13,1],[21,1],[13,27],[21,27]].map(([x,y],k)=>({x:x+.1,y:y+.2,z:2.8,c:SODIUM,i:1.5,r:2.6,flick:k===3})),{x:10.2,y:2.5,z:6.3,c:JADE,i:1.2,r:2.6},{x:16.3,y:18.8,z:1,c:JADE,i:.7,r:1.6},{x:29.9,y:2,z:3,c:WARM,i:1.2,r:2.6}],
 fx:{rays:{c:'255,160,130',from:[900,560],ang:1.15,n:8,a:.11},mist:{c:'110,110,170',a:.2,band:[.1,.95]},parts:[{kind:'leaf',n:50,box:[0,0,34,28,.5,7],c:'230,150,175'},{kind:'paper',n:8,box:[0,0,34,28,.3,4],c:'235,215,225'},{kind:'firefly',n:16,box:[0,0,34,28,.4,3],c:'255,190,140'}],
   trace:{from:[16.25,18.5,.55],to:[12,22,1.7]},grade:{c:'255,140,120',a:.08},tilt:[.1,.9],bloom:.3},
 plan:{size:[34,28],entries:[[-0.5,14,'Tower arcade (west)'],[30,-0.5,'Station hall (north-east)'],[17,28.5,'Overlook steps (south)']],spawns:[[6,6],[28,6],[28,24],[6,24]],player:[16,18.5],
   notes:['The biggest room: a 4 × 3 grid of tree planters gives cover spaced out across open paving.','Two viaducts split it into three bands. Trains crossing overhead telegraph flyer waves.','The two piano-key crossings are clear lanes for dashing across.']}};
const PLAZAS=[PLAZA_A,PLAZA_B,PLAZA_C];
const PLAZA_COPY={plazaA:{name:'The Drowned Bandstand',tier:'The Silt',size:'32 × 26 m'},plazaB:{name:'Lantern Terrace Market',tier:'Hotpot Stairs',size:'34 × 27 m'},plazaC:{name:'Dawn Concourse',tier:'Line 2',size:'34 × 28 m'}};
// ---------- section cut (320x200) ----------
const DIG={1:['.a.','aa.','.a.','.a.','aaa'],2:['aa.','..a','.a.','a..','aaa'],3:['aa.','..a','.a.','..a','aa.'],4:['a.a','a.a','aaa','..a','..a'],5:['aaa','a..','aa.','..a','aa.']};
function cutPath(){return [[30,182],[66,178],[78,148],[124,146],[136,116],[182,114],[194,84],[240,82],[252,52],[300,50]];}
function renderCut(t){const S={sky:['tw2','tw3','tw4','br3','br4'],skyH:.85,sun:{x:262,y:40,r:14,k:'br5',k2:'br6'}},b=buf(320,200);sky(b,S,t);
  skyline(b,{skyline:[{c:'tw4',base:118,hmin:6,hmax:22,wmin:5,wmax:10,gap:4,seed:31}]});
  const floors=[182,150,118,86,54],starts=[0,72,130,188,246],fc=[['mo2','mo1'],['br2','br1'],['tw3','tw2'],['co2','co1'],['tw5','tw4']];
  // ground mass: purple sandstone with strata
  for(let px=0;px<320;px++){let top=200;for(let i=4;i>=0;i--)if(px>=starts[i]+10){top=floors[i];break;}if(px<starts[1]+10)top=floors[0];
    for(let py=top;py<200;py++){const band=((py+Math.round(Math.sin(px*.07)*2))>>2)&3;put(b,px,py,['ru0','tw2','tw1','tw2'][band]);}}
  // river
  for(let py=184;py<200;py++)for(let px=0;px<62;px++){const g=px+(bay(px,py)-.5)*10>34;const w=Math.sin(px*.4+t*2+py)>.6;put(b,px,py,g?(w?'mo3':'mo2'):(w?'br3':'br2'));}
  // buildings per tier
  for(let i=0;i<5;i++){let x=starts[i]+12;const end=i<4?starts[i+1]+6:318;while(x<end){const w=5+(h3(x,i,4)*9|0),h=8+(h3(x,i,5)*(16+i*3)|0),top=floors[i]-h;
    if(x+w>end)break;rect(b,x,top,w,h,fc[i][1]);rect(b,x,top,w,1,fc[i][0]);for(let yy=top+2;yy<floors[i]-1;yy+=3)for(let xx=x+1;xx<x+w-1;xx+=2)if(h3(xx,yy,i)<.12)put(b,xx,yy,i===2?'ne0':'br5');
    if(i===0&&h3(x,1,1)<.5)for(let yy=top-3;yy<top;yy++)put(b,x+1,yy,'mo3');x+=w+1+(h3(x,i,6)*3|0);}}
  // tier-specific details: stilts, monorail, court
  for(let x=80;x<124;x+=6){line(b,x,150,x,170,'br1');}rect(b,190,74,60,2,'br4');rect(b,190,76,60,1,'co1');
  for(let x=190;x<250;x+=14)rect(b,x,77,1,9,'co2');const tx=190+((t*20)%70)-10;rect(b,tx,70,16,4,'co5');rect(b,tx,72,16,1,'ne1');
  rect(b,266,50,22,1,'tw7');
  // overgrowth on cliff edges
  for(let i=1;i<5;i++){const x0=starts[i]+10;for(let k=0;k<10;k++){const xx=x0+(h3(k,i,3)*4|0),L=4+(h3(k,i,4)*20|0);line(b,xx,floors[i],xx,floors[i]+L,k%2?'mo3':'mo2');}}
  // escalator, cable car
  line(b,66,178,78,150,'br5');line(b,124,146,136,118,'co4');line(b,182,114,194,86,'br4');line(b,240,82,252,54,'co5');
  for(let x=0;x<130;x++){put(b,x,96+Math.round(30*Math.pow((x-60)/70,2))-4,'tw1');}const cx=(t*14)%130;rect(b,cx-3,96+Math.round(30*Math.pow((cx-60)/70,2)),6,4,'ru2');
  // fog layer through the middle
  for(let py=96;py<140;py++)for(let px=0;px<320;px++){const f=1-Math.abs(py-118)/22,n=vn(px/22+t*.08,py/6,2);if(f*.75*n>bay(px,py)*.7)put(b,px,py,'tw5');}
  // tier numbers
  for(let i=0;i<5;i++){const x=starts[i]+14,y=floors[i]+6;rect(b,x-2,y-2,7,9,'tw0');spr(b,DIG[i+1],{a:'br5'},x,y);}
  // a run climbing
  const P=cutPath(),segs=P.length-1,u=((t*.06)%1)*segs,si=Math.floor(u),fr=u-si,a=P[si],c=P[si+1],x=a[0]+(c[0]-a[0])*fr,y=a[1]+(c[1]-a[1])*fr-2;
  put(b,x,y,'ne1');put(b,x+1,y,'ne1');put(b,x,y-1,'ne1');put(b,x+1,y-1,'ne1');glow(b,x|0,y|0,6,.9);
  return b;}

