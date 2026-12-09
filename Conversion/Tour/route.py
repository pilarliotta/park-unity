import json, math
from pathlib import Path
home=Path(__file__).resolve().parent
nav=json.loads((home.parent/'walk_routes.json').read_text(encoding='utf8'))
western=[p['unity'] for p in nav['paths']['west_ramp_stairs_garden']['waypoints']]
east=[p['unity'] for p in nav['paths']['fitness_from_sidewalk']['waypoints']]
stops=[]
def node(label,x,z,look=None,hold=0,speed=1.62,moving=False):
    n=dict(label=label,x=x,z=z,speed=speed,hold=hold,hasLook=look is not None,lookMoving=moving)
    if look: n['look']=dict(zip(('x','y','z'),look))
    stops.append(n)
def navnode(label,p,*args,**kwargs):
    node(label,p[0],p[2],*args,**kwargs)
node('Street entry',31.64,2.0,(31.65,1.85,17.8),1.5)
node('Garden entrance',31.64,7.4,(27,1.3,13.8),1.4,moving=False)
node('Garden cross-walk',31.62,10.9)
node('Garden centre aisle',31.7,14.6,(41,2.25,15.3),1.8)
navnode('Bridge-side garden',western[41],(36.5,2.05,22.1),2.4,moving=True)
navnode('Bridge-side seating',western[42],(39.9,1.58,21.55),2.6,moving=True)
navnode('Garden furniture and path',western[41])
for k in range(40,32,-1):
    look=(27.24,1.59,21.72) if k==39 else (18.5,2.8,21.45) if k==34 else None
    navnode('Drinking fountain' if k==39 else 'Stair approach '+str(k),western[k],look,2.4 if k==39 else 1.2 if k==34 else 0,speed=1.42,moving=bool(look))
navnode('Stair ascent',western[16],(15.95,4.50,21.4),.8,speed=1.05,moving=True)
navnode('Sheltered cycle parking',western[15],(17.5,4.02,19.22),3.1,speed=1.16)
for k in range(14,-1,-1):
    point=western[k]
    if k==12:navnode('Deck overview',point,(18.6,3.90,19.6),2.4,speed=1.25)
    elif k==8:navnode('Garden from access ramp',point,(10.0,2.15,12.8),2.25,speed=1.48)
    else:navnode('Descending access ramp '+str(k),point,speed=1.4)
node('West street walk',12,2.95)
node('Street bicycle rings',18.85,3.5,(19.1,1.22,5.6),2.5)
node('Western rest garden exterior',25.2,3.5)
node('Central path junction',31.6,2.90,(31.7,1.8,15.4),1.7)
node('Street planting',38.0,2.62,(42.4,1.6,8.5),1.5)
node('Eastern garden front',48.1,3.86,(48.1,1.13,5.44),2)
node('Garden exit',53.8,4.02)
node('Bridge context',62.3,4.18,(65,4.6,23),1.6)
navnode('Eastern approach',east[0])
navnode('Fitness bicycle bays',east[1],(80.2,1.34,6.55),2.4)
for i in range(2,8):
    navnode('Fitness gate '+str(i),east[i], (84.2,2.1,14.5) if i==4 else None,1.4 if i==4 else 0)
node('Parallel bars group one',81.25,10.05,(82.31,1.31,13.52),2.7)
node('Parallel bars group two',84.7,10.0,(85.31,1.31,13.52),2.7,moving=True)
node('Exercise spacing - parallel bars',83.65,11.4,(83.80,1.33,13.95),1.75)
node('Inner fitness aisle',83.65,15.6)
node('Through pull-up stations',83.64,18.25)
node('Pull-up station one',81.45,20.02,(81.825,1.83,17.0),2.7)
node('Pull-up station two',84.8,20.05,(84.825,1.74,17.0),2.7,moving=True)
node('East strength aisle',86.24,18.9)
node('Between pull-up groups',86.30,15.54)
node('Pull-up station three',87.65,13.43,(87.825,1.90,17.0),2.7)
node('Pull-up station four',90.25,13.45,(90.325,1.75,17.0),2.7,moving=True)
node('All four pull-up stations',91.60,13.65,(85.05,2.20,17),2.2)
node('Balance beam one',90.75,12.76,(88.55,1.03,10.45),2.8,moving=True)
node('Exercise spacing - balance beams',91.72,9.76,(88.52,1.06,9.57),2.3,moving=True)
node('Balance beam two',90.35,7.06,(88.55,1.03,8.7),2.8,moving=True)
node('Fitness court and bridge',90.0,7.0,(84.9,2.38,16.80),3.25)
route=dict(spawn=dict(x=31.64,y=.67,z=1.1),yaw=0,stops=stops)
(home/'route.json').write_text(json.dumps(route,indent=2,ensure_ascii=False),encoding='utf8')
print(len(stops),sum(s['hold'] for s in stops))
