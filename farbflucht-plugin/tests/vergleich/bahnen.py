# Schreibt Bahnen aus dem Rechenskript des Konzepts, mit denen die Tests den Kern vergleichen.
# python -I bahnen.py <Pfad zu rennen.py> <Ausgabe>
import sys,numpy as np,importlib.util as u
sp=u.spec_from_file_location('r',sys.argv[1]); r=u.module_from_spec(sp); sp.loader.exec_module(r)
for i in range(1,8): r.S[1+i]=(0,5,i*2.-.15,i*2.,'K'); r.A[1+i]=r.S[1+i][:4]   # Startboxen sind im Plugin niedriger, damit alle acht ins Bild passen
rng=np.random.default_rng(11); out=open(sys.argv[2],'w',newline='\n')
out.write('teile '+' '.join(f'{v!r}' if isinstance(v,str) else repr(float(v)) for s in r.S for v in s).replace("'",'')+'\n')
starts=[(2.5,b*2.,0.) for b in range(8)]
for s in r.S:                                   # dazu auf jedem Teil, zu wechselnden Zeiten und Bildstellen
    if s[1]-s[0]>1.5 and s[3]<15: starts.append((float(rng.uniform(s[0]+.1,s[1]-.1)),float(s[3]),round(float(rng.uniform(0,20))*60)/60))
starts=(starts*8)[:400]
for x,y,t0 in starts:
    n=180; k0=round(t0*60); L=max(0.,min(x-34*float(rng.uniform(.15,.7)),r.END-r.W))
    P=np.array([[x],[y],[0.],[0.],[1.],[0.],[k0/60],[1.]]); d=0; ks=[]; ps=[]
    for q in range(n):
        if q==0 or rng.random()<.05: d=int(rng.choice([-1,0,1],p=[.2,.15,.65]))
        j=bool(rng.random()<.07); P=r.step(P,np.array([float(d)]),np.array([j]),(k0+q)/60,L) if P[7,0] else P
        lead=P[0,0]; L0=L
        if P[7,0]: L+=max(0,min(r.CAM*r.DT,min(lead-r.LEAD*r.W,r.END-r.W)-L))
        ks.append((d+1)+(3 if j else 0))
        if q%6==5: ps+=[P[0,0],P[1,0],P[4,0],P[7,0]]   # jeder 6. Schritt reicht, Abweichungen pflanzen sich fort
        if q==0: first=L0
    out.write(f"bahn {k0} {x!r} {y!r} {float(first)!r} {''.join(map(str,ks))} "+' '.join(repr(float(v)) for v in ps)+'\n')
