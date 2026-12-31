// Aufnahme -> kurbelsynchrone Schleifen. Ausgabe: <ziel>/<name>.bytes  (int32 Anzahl, je: int32 last, float rpm, int32 proZyklus, int32 zyklen, int16[])
const L=require('./lib.js'),fs=require('fs');const {SR}=L;const ziel=process.argv[2];fs.mkdirSync(ziel,{recursive:true});
const TOL=.15;const V6=[[1.5,.6],[3,1.4]],B6=[[1.5,.8],[3,1.2]],V8=[[2,.8],[4,1.2]],V10=[[2.5,1],[5,1]],V12=[[3,1],[6,1]],R4=[[2,1.4],[4,.6]],K8=[[2,1],[4,1],[.5,.3]];
const M={
 ferrari:{m:4,hp:130,s:[[1,2.2,7.2,5000,9000,[[2,1],[4,1]],[5400,5900,6500,7100]],[0,10.6,13.6,4800,7500,[[2,1],[4,1]],[5250,5700,6100]]]},
 v6:{m:3,hp:55,s:[[1,7.6,11.55,2500,5600,V6,[3600,4100,4600,5050]],[1,16.7,22.8,2500,4000,V6,[3080,3300]],[0,58,77,900,2600,V6,[1350,1700,2050]]]},
 boxer:{m:3,hp:55,s:[[1,31,35.3,1800,6500,B6,[2700,3300,3900]],[1,38.2,39.75,1800,7500,B6,[4300,5000,5900]],[0,39.65,41.3,1500,7500,B6,[5000,4000,2900]]]},
 v8:{m:4,hp:95,s:[[1,8.9,9.75,1500,3600,V8,[2350,2850,3150]],[1,10.2,12.1,2300,3400,V8,[2680]]]},
 formel:{m:3,hp:90,s:[[1,18.7,20.45,3300,7600,V6,[4350,5400,6500]],[1,4.3,5.5,6500,7600,V6,[7080]]]},
 // 0.42: Dubai (V10), Lamborghini (V12), NASCAR, Supra, Rallyeauto, V8 mit Kompressor
 v10:{hell:.6,rein:.7,m:5,hp:70,s:[[1,1.0,3.75,1900,8000,V10,[2900,3700,4600,5600,6700,7300]]]},
 v12:{hell:1.6,rein:.7,m:6,hp:70,s:[[1,48.2,51.3,2400,4600,V12,[3050,3450,3850,4150]]]},
 nascar:{hell:1.3,rein:.65,m:4,hp:70,s:[[1,3.3,9.0,4200,7900,K8,[4900,5600,6300,6900,7400]]]},
 supra:{hell:2.6,rein:.65,m:3,hp:60,s:[[1,17.2,25.6,3200,8800,V6,[3700,4400,5200,6200,7200,8100]]]},
 rallye:{hell:3,rein:.65,m:2,hp:60,s:[[1,55,58.6,2000,5200,R4,[3600,4200]],[1,47,49.2,4800,7600,R4,[5600,6300,6900]]]},
 kompr:{hell:1.4,rein:.65,m:4,hp:60,s:[[1,35.2,44.8,5600,7200,K8,[6300,6600]]]},
};
const roh=process.env.ROH||__dirname+'/../roh',nur=process.argv.slice(3);
for(const n in M){if(nur.length&&!nur.includes(n))continue;const {m,hp,s}=M[n];const quelle={v6:'v6vtec',boxer:'porsche',v8:'maserati',formel:'v6formel',v10:'457560',v12:'112075',nascar:'43485',supra:'496171',rallye:'193679',kompr:'213976'}[n]||n;const x=L.hoch(L.lies(roh+'/'+quelle+'.wav'),hp);if(M[n].hell){const o=L.hoch(x,650);for(let i=0;i<x.length;i++)x[i]=x[i]*.8+o[i]*M[n].hell}   // Obertoene anheben: Handylautsprecher geben den Grundton kaum wieder
const teile=[];
 for(const [last,t0,t1,lo,hi,h,punkte] of s){const sp=L.verfolge(x,t0,t1,lo,hi,h),a=t0*SR|0,N=(t1-t0)*SR|0;let ph=new Float64Array(N+1);const rp=t=>{const p=t/sp.dt,i=Math.min(sp.rpm.length-2,Math.max(0,p|0)),f=Math.min(1,Math.max(0,p-i));return sp.rpm[i]*(1-f)+sp.rpm[i+1]*f};
  for(let i=0;i<N;i++)ph[i+1]=ph[i]+rp(i/SR)/60/SR;   // Umdrehungen
  for(let it=0;it<3;it++){const W=(SR*[.05,.03,.02][it])|0,cr=new Float64Array(N+1),ci=new Float64Array(N+1);for(let i=0;i<N;i++){const q=-2*Math.PI*m*ph[i],v=x[a+i];cr[i+1]=cr[i]+v*Math.cos(q);ci[i+1]=ci[i]+v*Math.sin(q)}let alt=0,off=0;const th=new Float64Array(N+1);for(let i=0;i<=N;i++){const u=Math.max(0,i-W),v=Math.min(N,i+W);let t=Math.atan2(ci[v]-ci[u],cr[v]-cr[u])+off;while(t-alt>Math.PI){t-=2*Math.PI;off-=2*Math.PI}while(t-alt<-Math.PI){t+=2*Math.PI;off+=2*Math.PI}th[i]=t;alt=t}for(let i=0;i<=N;i++)ph[i]+=th[i]/(2*Math.PI*m)}
  const rpmAn=i=>{const d=SR*.02|0,u=Math.max(0,i-d),v=Math.min(N,i+d);return (ph[v]-ph[u])/(v-u)*SR*60};
  for(const R of punkte){let b=0,bd=1e9;for(let i=SR*.05|0;i<N-SR*.05;i+=64){const d=Math.abs(rpmAn(i)-R);if(d<bd-1){bd=d;b=i}}const spz=Math.round(SR*120/R);
   // Laenge: soweit die Drehzahl um hoechstens 9 % abweicht, 0.35-1.1 s
   let u=b,v=b;while(u>0&&b-u<SR*.7&&Math.abs(rpmAn(u)/R-1)<TOL)u-=64;while(v<N&&v-b<SR*.7&&Math.abs(rpmAn(v)/R-1)<TOL)v+=64;u=Math.max(0,u);v=Math.min(N,v);
   const c0=Math.ceil(ph[u]/2*m)/m,ges=Math.floor(ph[v]/2-c0),bl=Math.max(2,Math.round(ges*.28)),C=ges-bl;if(C<5){console.log(n,R,'zu kurz',ges);continue}
   const y=new Float64Array((C+bl)*spz);let j=u;for(let k=0;k<y.length;k++){const z=(c0+k/spz)*2;while(j<N-1&&ph[j+1]<z)j++;const f=(z-ph[j])/Math.max(1e-9,ph[j+1]-ph[j]),p=a+j;const A=x[p-1],B=x[p],D=x[p+1],E=x[p+2];y[k]=B+.5*f*(D-A+f*(2*A-5*B+4*D-E+f*(3*(B-D)+E-A)))}
   // Pegelverlauf glaetten
   const W=spz*2,cu=new Float64Array(y.length+1);for(let i=0;i<y.length;i++)cu[i+1]=cu[i]+y[i]*y[i];const e=y.map((_,i)=>{const u=Math.max(0,i-W),v=Math.min(y.length,i+W);return Math.sqrt((cu[v]-cu[u])/(v-u))});for(let i=0;i<y.length;i++)y[i]*=.2/e[i];
   const len=C*spz,o=new Float64Array(len);for(let i=0;i<len;i++)o[i]=y[i];const bn=bl*spz;for(let i=0;i<bn;i++){const w=i/bn;const g=1/Math.sqrt(w*w+(1-w)*(1-w)+2*w*(1-w)*.7);o[i]=(y[i]*w+y[len+i]*(1-w))*g}
   let mx=0,q=0;for(const v of o){mx=Math.max(mx,Math.abs(v));q+=v*v}
   // Guete: Anteil der Energie, der sich von Arbeitsspiel zu Arbeitsspiel wiederholt
   const mi=new Float64Array(spz);for(let i=0;i<len;i++)mi[i%spz]+=o[i]/C;let qm=0;for(const v of mi)qm+=v*v*C;
   {const P=Math.max(.05,qm/q),k=M[n].rein?Math.min(2.2,Math.max(.7,Math.sqrt(M[n].rein/(1-M[n].rein)*(1-P)/P)-1)):.7;let q2=0;for(let i=0;i<len;i++){o[i]+=mi[i%spz]*k;q2+=o[i]*o[i]}const g=Math.sqrt(q/q2);mx=0;for(let i=0;i<len;i++){o[i]*=g;mx=Math.max(mx,Math.abs(o[i]))}}
   {const ord=[];const nn=spz*C;for(let k=1;k<=16;k++){let a=0,b=0;for(let i=0;i<nn;i++){const w=2*Math.PI*k*i/spz;a+=o[i]*Math.cos(w);b+=o[i]*Math.sin(w)}ord.push(Math.round(20*Math.log10(Math.hypot(a,b)/nn*2/.2+1e-4)))}process.stdout.write('   halbe Ordnungen dB '+ord.join(' ')+'\n')}
   teile.push({last,rpm:SR*120/spz,spz,C,o,mx});console.log(n.padEnd(8),last?'zug  ':'schub',String(R).padStart(5),'Zyklen',C,'Laenge',(len/SR).toFixed(2),'Spitze',mx.toFixed(2),'wiederholt',(qm/q*100).toFixed(0)+'%')}}
 teile.sort((a,b)=>b.last-a.last||a.rpm-b.rpm);const bs=[Buffer.alloc(4)];bs[0].writeInt32LE(teile.length);for(const t of teile){const h=Buffer.alloc(16);h.writeInt32LE(t.last,0);h.writeFloatLE(t.rpm,4);h.writeInt32LE(t.spz,8);h.writeInt32LE(t.C,12);const d=Buffer.alloc(t.o.length*2);for(let i=0;i<t.o.length;i++)d.writeInt16LE(Math.round(Math.tanh(t.o[i]*.95)*32767),i*2);bs.push(h,d)}
 fs.writeFileSync(ziel+'/'+n+'.bytes',Buffer.concat(bs))}
