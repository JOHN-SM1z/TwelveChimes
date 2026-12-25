"""How long the player has before somebody notices Momiq. Needs no Unity: python3 Playtest/measure_noticing.py

Reads the real numbers from TwelveChimes/Assets/_Project/Settings (now) and from git (before the change of Dec 25, 2026) and
copies the rules of Watcher, GrandmaBehaviour, MomBehaviour, GuestBehaviour, KidBehaviour, Dancer and StartleReaction.
Momiq is in full view of the person all the time: the worst case. It is arithmetic, not a playtest.
"""
import copy, math, pathlib, random, re, subprocess

def sub(a,b): return tuple(x-y for x,y in zip(a,b))
def add(a,b): return tuple(x+y for x,y in zip(a,b))
def mul(a,k): return tuple(x*k for x in a)
def norm(a):
    l=math.sqrt(sum(x*x for x in a)); return tuple(x/l for x in a)
def dot(a,b): return sum(x*y for x,y in zip(a,b))
def slerp(a,b,t):
    a,b=norm(a),norm(b); w=math.acos(max(-1,min(1,dot(a,b))))
    if w<1e-5: return b
    return norm(add(mul(a,math.sin((1-t)*w)/math.sin(w)),mul(b,math.sin(t*w)/math.sin(w))))
def smooth(t): t=max(0,min(1,t)); return t*t*(3-2*t)
def run(p,him,light=1.,assist=1.,freeze_at=None,look=None,start=0.,offset=None,dt=1/60,jitter=None,moving=1.):
    """one warning + look. returns (time caught or None, suspicion at end)"""
    w=p['w']; eye=p['eye']; tw=p['warn']; look=p['look'][1] if look is None else look
    chest=add(him,(0,.9,0)); lookp=(0,max(0,him[1]+1+(jitter or 0)),0)
    rest=norm(sub(p['rest'],eye)); aim=norm(sub(lookp,eye)); gaze=rest; partial=slerp(rest,aim,p['lift'])
    t=0.; sus=start; next_tick=random.uniform(0,w['interval']) if offset is None else offset; last=-9 if start==0 else 0.
    end=tw+look+p['ret']+.0001; top=sus; lookstart=None
    while t<end:
        if t<tw: gaze=slerp(rest,partial,smooth(t/tw)); att=p['always']
        elif t<tw+look: gaze=slerp(gaze,aim,1-math.exp(-p['sharp']*dt)); att=True; back=gaze
        else: gaze=slerp(back,rest,smooth((t-tw-look)/max(p['ret'],.01))); att=p['always']
        if t>=next_tick:
            next_tick=t+w['interval']
            if att and lookstart is None: lookstart=t
            if not att: lookstart=None
            f=1. if w['focus']<=0 else (0 if lookstart is None else min(1,(t-lookstart)/w['focus']))
            rate=0.
            d=sub(chest,eye); dist=math.sqrt(dot(d,d)); ang=math.degrees(math.acos(max(-1,min(1,dot(norm(d),gaze)))))
            if att and dist<=w['view'] and ang<=w['fov']/2 and not (freeze_at is not None and t>=freeze_at):
                rate=w['base']*(w['closeM'] if dist<w['close'] else w['farM'] if dist>w['far'] else 1)*(w['edgeM'] if ang>w['fov']/2-w['edge'] else 1)*light*assist*f*moving
            if rate>0:
                last=t; sus=min(100,sus+rate*w['interval']); top=max(top,sus)
                if sus>=100: return t,100
            elif t-last>=w['delay']: sus=max(0,sus-w['decay']*w['interval'])
        t+=dt
    return None,top
SPOTS={'floor (start)':(20,.0,-15),'gifts (h 8)':(14,7,1),'low branch (h 14)':(6,13.7,4),'middle (h 40)':(-5,40,3),'top (h 60)':(4,60,-4)}
def avg(f,n=200):
    x=[f() for _ in range(n)]; x=[v for v in x if v is not None]; return sum(x)/len(x) if x else None
OLD='e6eeb7b' # the last commit before the change
repo=str(pathlib.Path(__file__).resolve().parent.parent); base='TwelveChimes/Assets/_Project/Settings/'
def load(name,rev):
    s=subprocess.run(['git','-C',repo,'show',f'{rev}:{base}{name}.asset'],capture_output=True,text=True).stdout if rev else open(f'{repo}/{base}{name}.asset').read()
    return {k:float(v) for k,v in re.findall(r'^  (\w+): (-?[\d.]+)$',s,re.M)}
def world(rev):
    T={n:load(n,rev) for n in('WatcherTuning','KidWatcherTuning','GrandmaTuning','MomTuning','GuestTuning','KidTuning','DanceTuning','StartleTuning')}
    old=rev is not None
    def w(n):
        t=T[n]; return dict(view=t['viewDistance'],fov=t['fovDegrees'],edge=t['coneEdgeDegrees'],interval=t['checkInterval'],base=t['baseRate'],close=t['closeDistance'],closeM=t['closeMultiplier'],far=t['farDistance'],farM=t['farMultiplier'],edgeM=t['edgeMultiplier'],still=t['stillUnfrozenMultiplier'],decay=t['decayRate'],delay=t['decayDelay'],focus=t.get('focusTime',0.))
    A,K=w('WatcherTuning'),w('KidWatcherTuning'); G,M,U,L,D,S=(T[x] for x in('GrandmaTuning','MomTuning','GuestTuning','KidTuning','DanceTuning','StartleTuning'))
    lk=lambda t:(t['lookMin'],t['lookMax'])
    P={'Grandma':dict(w=A,eye=(0,69,-140),rest=(0,30,-145),warn=G['glanceWarning'],lift=G['warningLift'],sharp=G['lookTurnSharpness'],look=lk(G),always=old,ret=G['returnTime'],jit=10),
     'Mom':dict(w=A,eye=(85,88,-60),rest=(200,70,-60),warn=M['glanceWarning'],lift=M['warningTurn'],sharp=8,look=lk(M),always=False,ret=.5,jit=10),
     'Guest':dict(w=A,eye=(-14,69,120),rest=(40,60,120),warn=U['glanceWarning'],lift=U['warningTurn'],sharp=8,look=lk(U),always=False,ret=.5,jit=10),
     'Laylo, running':dict(w=K,eye=(50,55,20),rest=(50,55,120),warn=L['giggleWarning'],lift=0,sharp=14,look=lk(L),always=False,ret=0,jit=8),
     'Mom / guest, dancing':dict(w=A,eye=(90,85,-45),rest=(90,85,-20),warn=D['shoutWarning'],lift=.15,sharp=8,look=lk(D),always=False,ret=.5,jit=10),
     'Laylo, dancing':dict(w=K,eye=(65,55,-20),rest=(90,55,-20),warn=D['shoutWarning'],lift=.15,sharp=8,look=lk(D),always=False,ret=.5,jit=10)}
    s=(S['lookTime'],)*2
    P['Crash: Grandma']=dict(P['Grandma'],warn=S['reactionDelay'],lift=0,sharp=14,look=s,always=False)
    P['Crash: Laylo']=dict(P['Laylo, running'],warn=S['reactionDelay'],lift=0,sharp=14,look=s)
    return P
hear={'Grandma':.35,'Mom':.5,'Guest':.1} # how long it takes to hear that a rhythm has stopped
def react(n): return hear.get(n,0)+random.uniform(.35,.7)+.08+(random.uniform(0,.35) if random.random()<.3 else 0)
random.seed(7); N=400
b,a=world(OLD),world(None); H=SPOTS['middle (h 40)']
AT={n:(-5,120,3) for n in('Mom / guest, dancing','Laylo, dancing')} # they only dance while he is at the top
def f(p,**k): return avg(lambda: run(p,H,look=45,**k)[0],12)
def share(p,l): return 100*sum(run(p,H,light=l,look=random.uniform(*p['look']),jitter=random.uniform(-p['jit'],p['jit']))[0] is not None for _ in range(N))/N
def calm(n,p):
    x=[run(p,H,freeze_at=react(n),look=random.uniform(*p['look']))[1] for _ in range(N)]; return 100*sum(v==0 for v in x)/N,sum(x)/N
print(f"{'':22s} dist | warning | caught after (s) | lit | assist slower | very slow | normal reaction: meter untouched | avg meter | never freezes, caught per look: normal light | lit")
for n in b:
    H=AT.get(n,SPOTS['middle (h 40)']); p,q=b[n],a[n]; d=math.dist(p['eye'],add(H,(0,.9,0))); c,e=calm(n,p),calm(n,q)
    print(f"{n:22s} {d:4.0f} | {p['warn']:.2f}->{q['warn']:.2f} | {f(p):4.1f}->{f(q):4.1f} | {f(p,light=1.5):4.1f}->{f(q,light=1.5):4.1f} | {f(p,assist=.6):4.1f}->{f(q,assist=.6):4.1f} | {f(p,assist=.3):4.1f}->{f(q,assist=.3):4.1f} | {c[0]:3.0f}%->{e[0]:3.0f}% | {c[1]:2.0f}->{e[1]:2.0f} | {share(p,1):3.0f}%->{share(q,1):3.0f}% | {share(p,1.5):3.0f}%->{share(q,1.5):3.0f}%")
print('by distance (Grandma-like adult looking, time from the START OF THE LOOK):')
for d in (40,100,150,200):
    r=[]
    for W in (b,a):
        p=dict(W['Mom'],eye=(d,40.9,0),rest=(d,40.9,100)); p['w']=dict(p['w']); r.append(avg(lambda: run(p,(0,40,0),look=20)[0],12)-p['warn'])
    print(f'  adult {d:3d} u: {r[0]:.1f}->{r[1]:.1f}')
for d in (45,70,100,170):
    r=[]
    for W in (b,a):
        p=dict(W['Laylo, running'],eye=(d,40.9,0),rest=(d,40.9,100)); r.append(avg(lambda: run(p,(0,40,0),look=20)[0],12)-p['warn'])
    print(f'  Laylo {d:3d} u: {r[0]:.1f}->{r[1]:.1f}')
