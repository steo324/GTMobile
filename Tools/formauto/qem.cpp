// Netz vereinfachen (Kantenkollaps mit Fehlerquadriken). Haelt Materialgrenzen, offene Raender und die Spiegelebene y = 0.
// cl /O2 /LD /EHsc qem.cpp  ->  qem.dll, aufgerufen aus bau.py ueber ctypes
#include <vector>
#include <queue>
#include <unordered_map>
#include <cmath>
#include <algorithm>
#include <cstdint>
#include <cstring>
using namespace std; typedef double D;
struct V3{D x,y,z;}; static V3 operator-(V3 a,V3 b){return{a.x-b.x,a.y-b.y,a.z-b.z};} static V3 operator+(V3 a,V3 b){return{a.x+b.x,a.y+b.y,a.z+b.z};} static V3 operator*(V3 a,D s){return{a.x*s,a.y*s,a.z*s};}
static D dot(V3 a,V3 b){return a.x*b.x+a.y*b.y+a.z*b.z;} static V3 cr(V3 a,V3 b){return{a.y*b.z-a.z*b.y,a.z*b.x-a.x*b.z,a.x*b.y-a.y*b.x};} static D len(V3 a){return sqrt(dot(a,a));}
struct Q{D a[10]={0}; void ebene(V3 n,D d,D w){D v[4]={n.x,n.y,n.z,d}; int k=0; for(int i=0;i<4;i++)for(int j=i;j<4;j++)a[k++]+=w*v[i]*v[j];} void dazu(const Q&o){for(int i=0;i<10;i++)a[i]+=o.a[i];}
 D fehler(V3 p)const{return a[0]*p.x*p.x+2*a[1]*p.x*p.y+2*a[2]*p.x*p.z+2*a[3]*p.x+a[4]*p.y*p.y+2*a[5]*p.y*p.z+2*a[6]*p.y+a[7]*p.z*p.z+2*a[8]*p.z+a[9];}
 bool best(V3&p)const{D A=a[0],B=a[1],C=a[2],E=a[4],F=a[5],I=a[7]; D c0=E*I-F*F,c1=C*F-B*I,c2=B*F-C*E,det=A*c0+B*c1+C*c2,sp=A+E+I; if(fabs(det)<1e-5*sp*sp*sp)return false; D x=-a[3],y=-a[6],z=-a[8];
  p.x=(c0*x+c1*y+c2*z)/det; p.y=(c1*x+(A*I-C*C)*y+(B*C-A*F)*z)/det; p.z=(c2*x+(B*C-A*F)*y+(A*E-B*B)*z)/det; return true;}};
struct K{D c;int a,b,sa,sb;V3 p; bool operator<(const K&o)const{return c>o.c;}};
extern "C" __declspec(dllexport) int vereinfache(double*P,int nv,int*T,int*M,int nt,int ziel,double maxf,double rand){
 vector<V3> p(nv); vector<Q> q(nv); vector<int> st(nv,0); vector<char> eb(nv,0); vector<vector<int>> an(nv); vector<char> tot(nt,0); int leb=nt;
 for(int i=0;i<nv;i++){p[i]={P[3*i],P[3*i+1],P[3*i+2]}; eb[i]=fabs(p[i].y)<1e-7;}
 unordered_map<uint64_t,pair<int,int>> k; k.reserve(nt*2); auto key=[](int a,int b){if(a>b)swap(a,b);return((uint64_t)a<<32)|(uint32_t)b;};
 for(int t=0;t<nt;t++){int*v=T+3*t; V3 n=cr(p[v[1]]-p[v[0]],p[v[2]]-p[v[0]]); D l=len(n); if(l>0){n=n*(1/l); D d=-dot(n,p[v[0]]); for(int i=0;i<3;i++)q[v[i]].ebene(n,d,l*.5);} for(int i=0;i<3;i++){an[v[i]].push_back(t); auto e=key(v[i],v[(i+1)%3]); auto f=k.find(e); if(f==k.end())k[e]={t,-1}; else f->second.second=t;}}
 for(auto&e:k){int t=e.second.first,u=e.second.second; if(u>=0&&M[t]==M[u])continue; int a=(int)(e.first>>32),b=(int)(uint32_t)e.first; V3 d=p[b]-p[a]; D l=len(d); if(l<=0)continue; for(int x:{t,u}){if(x<0)continue; int*v=T+3*x; V3 n=cr(p[v[1]]-p[v[0]],p[v[2]]-p[v[0]]); V3 m=cr(d,n); D L=len(m); if(L<=0)continue; m=m*(1/L); D w=l*l*rand; q[a].ebene(m,-dot(m,p[a]),w); q[b].ebene(m,-dot(m,p[a]),w);}}
 priority_queue<K> h; auto rein=[&](int a,int b){Q s=q[a]; s.dazu(q[b]); K e; e.a=a;e.b=b;e.sa=st[a];e.sb=st[b]; V3 c[4]; int n=0; V3 m=(p[a]+p[b])*.5; D l=len(p[a]-p[b]); V3 o; if(s.best(o)&&len(o-m)<l*1.2)c[n++]=o; c[n++]=m;c[n++]=p[a];c[n++]=p[b]; e.c=1e30;
  for(int i=0;i<n;i++){V3 r=c[i]; if(eb[a]||eb[b]){ if(eb[a]&&!eb[b]){r=p[a];} else if(eb[b]&&!eb[a]){r=p[b];} else r.y=0;} D f=max(0.,s.fehler(r)); if(f<e.c){e.c=f;e.p=r;}} e.c+=l*l*l*l*1e-7; h.push(e);};
 for(auto&e:k)rein((int)(e.first>>32),(int)(uint32_t)e.first); k.clear();
 vector<int> ma(nv,0); int mz=0;
 while(leb>ziel&&!h.empty()){K e=h.top();h.pop(); int a=e.a,b=e.b; if(st[a]!=e.sa||st[b]!=e.sb||st[a]<0||st[b]<0)continue; if(e.c>maxf)break;
  int gem=0,tg=0; ++mz; for(int t:an[a])if(!tot[t])for(int i=0;i<3;i++)ma[T[3*t+i]]=mz; ++mz; for(int t:an[b])if(!tot[t]){bool g=false;for(int i=0;i<3;i++)if(T[3*t+i]==a)g=true; if(g)tg++; for(int i=0;i<3;i++){int v=T[3*t+i]; if(v!=a&&v!=b&&ma[v]==mz-1){ma[v]=mz;gem++;}}}
  if(gem!=tg||tg==0||tg>2)continue; bool ok=true;
  for(int s=0;s<2&&ok;s++){int v=s?b:a,w=s?a:b; for(int t:an[v]){if(tot[t])continue; int*x=T+3*t; if(x[0]==w||x[1]==w||x[2]==w)continue; V3 g[3]; for(int i=0;i<3;i++)g[i]=x[i]==v?e.p:p[x[i]]; V3 n0=cr(p[x[1]]-p[x[0]],p[x[2]]-p[x[0]]),n1=cr(g[1]-g[0],g[2]-g[0]); D l0=len(n0),l1=len(n1); if(l0>1e-14&&(l1<1e-14||dot(n0,n1)<.35*l0*l1)){ok=false;break;}
    D k1=max(len(g[1]-g[0]),max(len(g[2]-g[1]),len(g[0]-g[2]))); if(l1<k1*k1*.012&&l0>l1){ok=false;break;}}}
  if(!ok)continue; p[a]=e.p; q[a].dazu(q[b]); eb[a]=eb[a]||eb[b]; for(int t:an[b]){if(tot[t])continue; int*x=T+3*t; if(x[0]==a||x[1]==a||x[2]==a){tot[t]=1;leb--;continue;} for(int i=0;i<3;i++)if(x[i]==b)x[i]=a; an[a].push_back(t);}
  an[b].clear(); st[b]=-1; st[a]++; auto&L=an[a]; L.erase(remove_if(L.begin(),L.end(),[&](int t){return tot[t];}),L.end()); ++mz; for(int t:L)for(int i=0;i<3;i++){int v=T[3*t+i]; if(v!=a&&ma[v]!=mz){ma[v]=mz;rein(a,v);}}}
 int n=0; for(int t=0;t<nt;t++)if(!tot[t]){for(int i=0;i<3;i++)T[3*n+i]=T[3*t+i]; M[n]=M[t]; n++;} for(int i=0;i<nv;i++){P[3*i]=p[i].x;P[3*i+1]=p[i].y;P[3*i+2]=p[i].z;} return n;}
