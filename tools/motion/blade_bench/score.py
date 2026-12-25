"""strikes / drawings back / comings home in recordings, and what the reader made of them. score.py <dump dir> <recordings> [--list]"""
import sys, os, numpy as np, math
from collections import Counter
from truth import load, swings
opp=lambda x,y: math.cos(math.radians(x['way']-y['way']))<-0.4
def label(T,K):
    R,P,_=swings(T,K,peak=2.6,far=0.4)
    for s in (-1,1):
        q=[r for r in R if r['side']==s]
        for i,r in enumerate(q):
            n=q[i+1] if i+1<len(q) else None; v=q[i-1] if i else None
            r['nx']=n if n and n['a']-r['b']<0.15 and opp(r,n) else None; r['pv']=v if v and r['a']-v['b']<0.3 and opp(r,v) else None
        for r in q:
            out=(np.array([0,-0.25])-r['fr'])@np.array([math.cos(math.radians(r['way'])),math.sin(math.radians(r['way']))])
            r['room']=out
            if r['nx'] and r['nx']['peak']>r['peak']*1.15 and out<0.35: r['kind']='drawing back'
            elif r['pv'] and r['pv']['peak']>r['peak']*1.1 and r['pv']['peak']>5: r['kind']='coming home'
            elif r['peak']>=6 and r['far']>=0.7 and out>=0.15 and r['vis']>=0.3: r['kind']='strike up' if 60<r['way']<120 else 'strike'
            elif r['peak']>=6 and r['far']>=0.7: r['kind']='fast, away or unsure'
            else: r['kind']='slow'
    return R,P
if __name__=='__main__':
    d=sys.argv[1]; lst='--list' in sys.argv; N=Counter(); H=Counter(); late=[]; pk=[]; left=[]; off=[]; s=0; stray=0; total=0
    for p in [x for x in sys.argv[2:] if not x.startswith('--')]:
        T,K=load(p); R,P=label(T,K); s+=T[-1]-T[0]
        rows=[l.strip().split(',') for l in open(os.path.join(d,os.path.splitext(os.path.basename(p))[0]+'.csv'))]
        cuts=[(float(r[0]),int(r[3+n*3]),float(r[4+n*3]),float(r[5+n*3])) for r in rows for n in range(int(r[2]))]; total+=len(cuts)
        for r in R: r['hit']=None
        for c in cuts:
            m=[r for r in R if (c[1]==r['side'] or c[1]==0) and r['a']-0.03<=c[0]<=r['b']+0.10 and math.cos(math.radians(c[2]-r['way']))>0]
            if m: b=min(m,key=lambda r:abs(r['pk']-c[0])); b['hit']=b['hit'] or c
            else: stray+=1
        for r in R:
            N[r['kind']]+=1; H[r['kind']]+=r['hit'] is not None
            if r['hit'] and r['kind']=='strike': late.append(r['hit'][0]-r['a']); pk.append(r['hit'][0]-r['pk']); left.append(r['b']-r['hit'][0]); off.append(abs((r['hit'][2]-r['fway']+180)%360-180))
            if lst and (r['kind'].startswith('strike') or r['hit']): print(f"{os.path.basename(p)[5:16]} {r['a']-T[0]:6.2f} {'L' if r['side']<0 else 'R'} {r['kind']:20} way {r['way']:5.0f} far {r['far']:.2f} peak {r['peak']:4.1f} {(r['b']-r['a'])*1000:4.0f} ms room {r['room']:5.2f} vis {r['vis']:.2f} -> {'read +%d ms way %d'%((r['hit'][0]-r['a'])*1000,r['hit'][2]) if r['hit'] else 'MISSED'}")
    print(f"{s/60:.1f} min, {total} cuts read, {stray} of nothing at all"); [print(f"  {k:22}{H[k]:4} of {N[k]:4} read as a cut") for k in ('strike','strike up','fast, away or unsure','slow','drawing back','coming home')]
    if late: pc=lambda v,m=1000:' '.join(f'{int(m*x)}' for x in np.percentile(v,[10,50,90])); print(f"  a strike read against its fastest moment (ms, minus = before): {pc(pk)}"); print(f"  a strike read after (ms) {pc(late)}, before its end {pc(left)}; its way off by (degrees) {pc(off,1)}")
