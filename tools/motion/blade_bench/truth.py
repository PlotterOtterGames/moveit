"""Every real arm swing in recordings (the wrist about the shoulders, smoothed both ways in time, torso lengths) and what the reader made of it.
truth.py <dump dir> <recording...> [--list]"""
import json, sys, os, math
import numpy as np
from collections import Counter
LS,RS,LW,RW,LH,RH=5,6,9,10,11,12
def load(p):
    T=[];K=[]
    for l in open(p):
        try: d=json.loads(l)
        except Exception: continue
        if 'people' in d: 
            if not d['people']: continue
            k=d['people'][0]['k']; c=d.get('cam'); a=c['w']/c['h'] if isinstance(c,dict) and 'w' in c else d.get('w',4)/d.get('h',3)
        elif 'k' in d: k=d['k']; a=d.get('a') or d.get('w',4)/d.get('h',3)
        else: continue
        k=np.array(k,float).reshape(-1,4)[:17]; k[:,0]=(1-k[:,0])*a; k[:,1]=1-k[:,1]
        T.append(d['t']/1000); K.append(k)
    return np.array(T),np.array(K)
def smooth(T,X,vis,s=0.022):
    """gaussian in time over sure samples"""
    out=np.empty_like(X)
    for i,t in enumerate(T):
        a,b=np.searchsorted(T,[t-3*s,t+3*s+1e-6]); w=np.exp(-0.5*((T[a:b]-t)/s)**2)*np.clip((vis[a:b]-0.2)/0.5,0.02,1); out[i]=(w[:,None]*X[a:b]).sum(0)/w.sum()
    return out
def swings(T,K,peak=4.0,far=0.7):
    sh=(K[:,LS,:2]+K[:,RS,:2])/2; hp=(K[:,LH,:2]+K[:,RH,:2])/2; torso=np.median(np.linalg.norm(sh-hp,axis=1)); shs=smooth(T,sh,np.ones(len(T)),0.05); res=[]; P={}
    for side,w in ((-1,LW),(1,RW)):
        p=smooth(T,(K[:,w,:2]-shs)/torso,K[:,w,3]); P[side]=p
        v=np.gradient(p,T,axis=0); sp=np.linalg.norm(v,axis=1); i=0
        while i<len(T):
            if sp[i]<peak: i+=1; continue
            j=i
            while j+1<len(T) and sp[j+1]>=peak*0.55 and T[j+1]-T[j]<0.1 and np.dot(v[j+1],v[i:j+1].mean(0))>0: j+=1
            a=i
            while a>0 and sp[a-1]>1.5 and T[a]-T[a-1]<0.1 and np.dot(v[a-1],v[i])>0: a-=1
            b=j
            while b+1<len(T) and sp[b+1]>1.5 and T[b+1]-T[b]<0.1 and np.dot(v[b+1],v[j])>0: b+=1
            d=p[b]-p[a]
            if np.linalg.norm(d)>=far and T[b]-T[a]<0.7: res.append(dict(side=side,a=T[a],b=T[b],pk=T[a+np.argmax(sp[a:b+1])],peak=sp[a:b+1].max(),way=math.degrees(math.atan2(d[1],d[0])),fway=(lambda q:math.degrees(math.atan2(q[1],q[0])))(p[min(j+1,b)]-p[max(i-1,a)]),far=float(np.linalg.norm(d)),fr=p[a],to=p[b],vis=float(K[a:b+1,w,3].min())))
            i=max(j,b)+1
    # the coming back: the same hand the other way within 0.6 s of a bigger one
    res.sort(key=lambda r:r['a'])
    for r in res:
        r['back']=any(q is not r and q['side']==r['side'] and 0<=r['a']-q['b']<0.45 and math.cos(math.radians(q['way']-r['way']))<-0.5 for q in res)
        r['down']=r['to'][1]<-0.95 and r['way']<-40; r['up']=35<r['way']<145
    return res,P,torso
if __name__=='__main__':
    d=sys.argv[1]; lst='--list' in sys.argv; tot=Counter(); late=[]; lead=[]; mins=0
    for p in [x for x in sys.argv[2:] if not x.startswith('--')]:
        T,K=load(p); R,P,_=swings(T,K); mins+=(T[-1]-T[0])/60
        rows=[l.strip().split(',') for l in open(os.path.join(d,os.path.splitext(os.path.basename(p))[0]+'.csv'))]
        rt=np.array([float(r[0]) for r in rows]); g=np.array([int(r[1]) for r in rows]); cuts=[]
        for r in rows:
            for n in range(int(r[2])): cuts.append((float(r[0]),int(r[3+n*3]),float(r[4+n*3]),float(r[5+n*3])))
        used=set(); 
        for r in R:
            kind='back' if r['back'] else 'up' if r['up'] else 'swing'
            hit=[c for c in cuts if r['a']-0.05<=c[0]<=r['b']+0.12 and (c[1]==r['side'] or c[1]==0)]
            guard=g[(rt>=r['a']-0.05)&(rt<=r['b'])].mean()>0.3; tot[kind]+=1
            if hit: tot[kind+' read']+=1; used.add(hit[0])
            else: tot[kind+(' missed in guard' if guard else ' missed')]+=1
            if hit and kind=='swing':
                late.append(hit[0][0]-r['a']); lead.append(r['b']-hit[0][0]); off=abs((hit[0][2]-r['way']+180)%360-180); tot['way off >30']+=off>30
            if lst: print(f"{r['a']-T[0]:7.2f} {'L' if r['side']<0 else 'R'} {kind:5} way {r['way']:5.0f} far {r['far']:.2f} peak {r['peak']:4.1f} {(r['b']-r['a'])*1000:4.0f} ms vis {r['vis']:.2f} {'guard' if guard else '     '} -> {'read +%d ms way %d'%((hit[0][0]-r['a'])*1000,hit[0][2]) if hit else 'MISSED'}")
        tot['cuts read']+=len(cuts); tot['cuts of nothing']+=len([c for c in cuts if c not in used]); tot['guard s']+=int((np.diff(rt)*g[1:]).clip(0,0.2).sum()); tot['s']+=int(T[-1]-T[0])
    print(f"{mins:.1f} min"); [print(f"  {k:24}{v}") for k,v in sorted(tot.items())]
    if late: print("a swing read this long after it set off (ms) p10 p50 p90:",*[int(1000*x) for x in np.percentile(late,[10,50,90])],"| before its end:",*[int(1000*x) for x in np.percentile(lead,[10,50,90])])
