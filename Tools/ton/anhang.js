// 0.42: haengt neue Aufnahmen an vorhandene Dateien an. node anhang.js <Ordner Resources/Ton> <Ordner mit geschnittenen Schleifen>
// geraeusche.bytes: ab Nr. 11 Rüttelstreifen, Gangwechsel, Abblasen, Publikum, Boxencrew; v8.bytes: Schleifen des Kompressor-V8 fuer oben
const L=require('./lib.js'),fs=require('fs'),{SR}=L,R=(process.env.ROH||__dirname+'/../roh')+'/',ziel=process.argv[2],neu=process.argv[3];
const norm=(y,r,sp)=>{let q=0,m=0;for(const v of y){q+=v*v;m=Math.max(m,Math.abs(v))}const g=Math.min(r?r/Math.sqrt(q/y.length):1e9,sp/m);return y.map(v=>v*g)};
function schleife(n,a,b,hp,bl,glatt,rms){const x=L.hoch(L.lies(R+n+'.wav'),hp),A=a*SR|0,N=(b-a)*SR|0,B=bl*SR|0;let y=x.slice(A,A+N);const W=SR*.25|0,c=new Float64Array(N+1);for(let i=0;i<N;i++)c[i+1]=c[i]+y[i]*y[i];const tot=Math.sqrt(c[N]/N);y=y.map((v,i)=>{const u=Math.max(0,i-W),w=Math.min(N,i+W);return v*Math.pow(tot/Math.sqrt((c[w]-c[u])/(w-u)+1e-12),glatt)});const o=y.slice(0,N-B);for(let i=0;i<B;i++){const t=i/B;o[i]=y[i]*Math.sqrt(t)+y[N-B+i]*Math.sqrt(1-t)}return norm(o,rms,.95)}
function schuss(n,a,b,hp,aus){const x=L.hoch(L.lies(R+n+'.wav'),hp);const y=x.slice(a*SR|0,b*SR|0),N=y.length,F=aus*SR|0;for(let i=0;i<F;i++)y[N-1-i]*=i/F;for(let i=0;i<200;i++)y[i]*=i/200;return norm(y,0,.95)}
const alt=fs.readFileSync(ziel+'/geraeusche.bytes');let p=4;for(let i=0;i<11;i++)p+=4+alt.readInt32LE(p)*2;
const t=[schleife('62652',4,10.8,40,.4,.6,.25),schuss('157451',0,.42,90,.2),schuss('659544',0,1.35,450,.35),schleife('397434',1.5,17.5,120,1.5,.5,.2),schleife('32267',5,23,150,1,.35,.17)];
const b=[Buffer.alloc(4),alt.subarray(4,p)];b[0].writeInt32LE(11+t.length);for(const y of t){const h=Buffer.alloc(4+y.length*2);h.writeInt32LE(y.length);y.forEach((v,i)=>h.writeInt16LE(Math.round(Math.max(-1,Math.min(1,v))*32767),4+i*2));b.push(h);console.log((y.length/SR).toFixed(2)+' s')}
fs.writeFileSync(ziel+'/geraeusche.bytes',Buffer.concat(b));
const teile=f=>{const d=fs.readFileSync(f),r=[];let q=4;for(let i=d.readInt32LE(0);i--;){const l=16+d.readInt32LE(q+8)*d.readInt32LE(q+12)*2;r.push(d.subarray(q,q+l));q+=l}return r};
const v=teile(ziel+'/v8.bytes').filter(e=>e.readFloatLE(4)<5000),k=teile(neu+'/kompr.bytes'),al=[...v,...k].sort((a,b)=>b.readInt32LE(0)-a.readInt32LE(0)||a.readFloatLE(4)-b.readFloatLE(4)),kopf=Buffer.alloc(4);kopf.writeInt32LE(al.length);fs.writeFileSync(ziel+'/v8.bytes',Buffer.concat([kopf,...al]));
console.log('V8',al.map(e=>(e.readInt32LE(0)?'zug ':'schub ')+e.readFloatLE(4).toFixed(0)).join(', '));
