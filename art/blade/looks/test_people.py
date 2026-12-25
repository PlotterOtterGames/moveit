import sys, os, math
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import pk
pk.clear()
b=pk.Piece("floor"); b.box(-9,9,-6,9,-0.1,0,pk.mat("f","#D9C7A8"),0.0); b.finish()
pk.world("#E8F1F8","#A8CCF0",0.75); pk.sun((-0.5,-0.6,0.8),2.9,"#FFF0D8")
READY=dict(torso=(4,-7,0),hand_r=(0.17,0.73,0.27),hand_l=(-0.21,0.68,0.17),blade=(0.35,0.7,0.42))
names=["You","You2","Ari","Bora","Niko","Lea","Tomi","Dea","Maks","Judge"]
for i,n in enumerate(names):
    x=(i%5-2)*0.92; y=0 if i<5 else 1.6
    pk.person(n,(x,y,0),180+12*((i%3)-1) if "--back" not in sys.argv else 15*((i%3)-1),READY,team="#2F6FE4" if i%2==0 else "#E8413C", face=3 if i in(4,7) else 0)
pk.camera((0,-7.6,2.5),(0,0.5,0.78),18)
pk.shoot(sys.argv[sys.argv.index("--")+1],64,0.85)
