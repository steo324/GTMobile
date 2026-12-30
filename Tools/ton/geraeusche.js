// Reihenfolge = Enum in Tonlager.cs: quietschen, kreischen, kies, schrammen, crash, crashGlas, metall, 4x Knall
const L=require('./lib.js'),fs=require('fs'),{SR}=L,R=__dirname+'/../roh/';const aus=[];
const norm=(y,r,sp)=>{let q=0,m=0;for(const v of y){q+=v*v;m=Math.max(m,Math.abs(v))}const g=Math.min(r?r/Math.sqrt(q/y.length):9,sp/m);return y.map(v=>v*g)};
function schleife(n,a,b,hp,bl){const x=L.hoch(L.lies(R+n+'.wav'),hp),A=a*SR|0,N=(b-a)*SR|0,B=bl*SR|0;let y=x.slice(A,A+N);const W=SR*.25|0,c=new Float64Array(N+1);for(let i=0;i<N;i++)c[i+1]=c[i]+y[i]*y[i];const tot=Math.sqrt(c[N]/N);y=y.map((v,i)=>{const u=Math.max(0,i-W),w=Math.min(N,i+W);return v*Math.pow(tot/Math.sqrt((c[w]-c[u])/(w-u)),.8)});const o=y.slice(0,N-B);for(let i=0;i<B;i++){const t=i/B;o[i]=y[i]*Math.sqrt(t)+y[N-B+i]*Math.sqrt(1-t)}return norm(o,.2,.95)}
function schuss(n,a,b,hp,aus_){const x=L.hoch(L.lies(R+n+'.wav'),hp);let y=x.slice(a*SR|0,b*SR|0);const N=y.length,F=aus_*SR|0;for(let i=0;i<F;i++)y[N-1-i]*=i/F;for(let i=0;i<60;i++)y[i]*=i/60;return norm(y,0,.95)}
const erst=n=>{const x=L.lies(R+n+'.wav');let m=0;for(const v of x)m=Math.max(m,Math.abs(v));return Math.max(0,x.findIndex(v=>Math.abs(v)>m*.08)/SR-.004)};
aus.push(schleife('reifen4',3,13,220,.5),schleife('reifen_bo',3.35,5.6,220,.3),schleife('kies',0.1,7.2,90,.4),schleife('schramme',.15,4.1,60,.4));
for(const [n,d] of [['crash1',2.8],['crash2',2.2],['metall',1.3]]){const t=erst(n),e=L.lies(R+n+'.wav').length/SR;aus.push(schuss(n,t,Math.min(e-.02,t+d),35,.5))}
// Fehlzuendungen: die lautesten einzelnen Knaller
const x=L.hoch(L.lies(R+'antilag.wav'),40),H=SR*.004|0,e=[];for(let i=0;i+H<x.length;i+=H){let s=0;for(let k=0;k<H;k++)s+=x[i+k]**2;e.push(s)}const p=[];for(const i of e.map((v,i)=>[v,i]).sort((a,b)=>b[0]-a[0]).map(v=>v[1])){if(p.every(q=>Math.abs(q-i)*.004>.12))p.push(i);if(p.length==4)break}
for(const i of p){const t=Math.max(0,i*.004-.012);aus.push(schuss('antilag',t,Math.min(x.length/SR-.01,t+.2),40,.12))}
const b=[Buffer.alloc(4)];b[0].writeInt32LE(aus.length);for(const y of aus){const h=Buffer.alloc(4+y.length*2);h.writeInt32LE(y.length);y.forEach((v,i)=>h.writeInt16LE(Math.round(Math.max(-1,Math.min(1,v))*32767),4+i*2));b.push(h);console.log((y.length/SR).toFixed(2)+'s')}
fs.writeFileSync(process.argv[2]+'/geraeusche.bytes',Buffer.concat(b));console.log('Knaller bei',p.map(i=>(i*.004).toFixed(2)).join(' '));
