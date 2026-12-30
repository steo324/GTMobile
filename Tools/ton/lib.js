const fs=require('fs');const SR=44100;
exports.SR=SR;
exports.lies=f=>{const b=fs.readFileSync(f);let p=12;while(b.toString('latin1',p,p+4)!=='data')p+=8+b.readUInt32LE(p+4);const n=b.readUInt32LE(p+4)>>1,x=new Float32Array(n);for(let i=0;i<n;i++)x[i]=b.readInt16LE(p+8+i*2)/32768;return x};
exports.wav=(f,x)=>{const b=Buffer.alloc(44+x.length*2);b.write('RIFF',0);b.writeUInt32LE(36+x.length*2,4);b.write('WAVEfmt ',8);b.writeUInt32LE(16,16);b.writeUInt16LE(1,20);b.writeUInt16LE(1,22);b.writeUInt32LE(SR,24);b.writeUInt32LE(SR*2,28);b.writeUInt16LE(2,32);b.writeUInt16LE(16,34);b.write('data',36);b.writeUInt32LE(x.length*2,40);for(let i=0;i<x.length;i++)b.writeInt16LE(Math.max(-32767,Math.min(32767,Math.round(x[i]*32767))),44+i*2);fs.writeFileSync(f,b)};
function fft(re,im){const n=re.length;for(let i=1,j=0;i<n;i++){let b=n>>1;for(;j&b;b>>=1)j^=b;j^=b;if(i<j){[re[i],re[j]]=[re[j],re[i]];[im[i],im[j]]=[im[j],im[i]]}}for(let l=2;l<=n;l<<=1){const a=-2*Math.PI/l,wr=Math.cos(a),wi=Math.sin(a);for(let i=0;i<n;i+=l){let cr=1,ci=0;for(let k=0;k<l/2;k++){const p=i+k,q=p+l/2,tr=re[q]*cr-im[q]*ci,ti=re[q]*ci+im[q]*cr;re[q]=re[p]-tr;im[q]=im[p]-ti;re[p]+=tr;im[p]+=ti;const t=cr*wr-ci*wi;ci=cr*wi+ci*wr;cr=t}}}}
exports.fft=fft;
exports.hoch=(x,fc)=>{const y=Float32Array.from(x);for(let k=0;k<2;k++){const w=2*Math.PI*fc/SR,c=Math.cos(w),al=Math.sin(w)/1.414,a0=1+al,b0=(1+c)/2/a0,b1=-(1+c)/a0,a1=-2*c/a0,a2=(1-al)/a0;let x1=0,x2=0,y1=0,y2=0;for(let i=0;i<y.length;i++){const v=y[i],o=b0*v+b1*x1+b0*x2-a1*y1-a2*y2;x2=x1;x1=v;y2=y1;y1=o;y[i]=o}}return y};
// Drehzahlverlauf: Kammfilter ueber halbe Ordnungen, bester Weg per Viterbi; gibt rpm je Abtastwert
exports.verfolge=(x,t0,t1,lo,hi,haupt,win=4096)=>{const D=4,sr=SR/D,W=win/2,H=128;const a=Math.max(0,t0*SR|0),n=((t1-t0)*sr)|0,d=new Float32Array(n+W);for(let i=0;i<d.length;i++){let s=0;const k=a+(i-W/2)*D;for(let j=0;j<D;j++)s+=x[k+j]||0;d[i]=s/D}
 const F=(n/H)|0,C=[];for(let r=lo;r<=hi;r*=1.004)C.push(r);const N=W*2,sc=[];for(let f=0;f<F;f++){const re=new Float64Array(N),im=new Float64Array(N);for(let i=0;i<W;i++)re[i]=d[f*H+i]*(0.5-0.5*Math.cos(2*Math.PI*i/W));fft(re,im);const m=new Float64Array(N/2);for(let i=0;i<N/2;i++)m[i]=Math.log(1e-6+Math.hypot(re[i],im[i]));
  // Grundrauschen abziehen
  const g=new Float64Array(N/2);let run=0;const B=24;for(let i=0;i<N/2;i++){let s=0,c=0;for(let j=Math.max(0,i-B);j<Math.min(N/2,i+B);j+=2){s+=m[j];c++}g[i]=m[i]-s/c}
  const at=h=>{const p=h*N/sr,i=p|0;return i+1<N/2?g[i]+(g[i+1]-g[i])*(p-i):0};
  sc.push(C.map(r=>{let s=0;for(const [k,w] of haupt)for(let q=1;q<=4;q++){const h=r/60*k*q;if(h<1500)s+=w*at(h)/Math.sqrt(q)-w*.3*(at(h*(1-.12/q))+at(h*(1+.12/q)))/2}return s}))}
 const V=[sc[0].slice()],Z=[];const M=5;for(let f=1;f<F;f++){const v=[],z=[];for(let c=0;c<C.length;c++){let b=-1e9,bi=0;for(let j=Math.max(0,c-M);j<=Math.min(C.length-1,c+M);j++){const s=V[f-1][j]-.05*(j-c)*(j-c);if(s>b){b=s;bi=j}}v.push(b+sc[f][c]);z.push(bi)}V.push(v);Z.push(z)}
 let c=V[F-1].indexOf(Math.max(...V[F-1]));const w=new Array(F);let g=0;for(let f=F-1;f>=0;f--){w[f]=C[c];g+=sc[f][c];if(f)c=Z[f-1][c]}
 const gl=w.map((_,i)=>{let s=0,k=0;for(let j=-3;j<=3;j++)if(w[i+j]){s+=w[i+j];k++}return s/k});return {rpm:gl,dt:H/sr,t0,guete:g/F}};
