"""Inc: verify 56 candidate directions plus roll against 0049b140."""
from native_head_pose import probe, get, u, eye, marker, handle, call, mat, context, EXE_SHA256
import native_head_pose as native
from math import cos,sin,pi,hypot,sqrt,atan2
from random import Random
import json
rng=Random(69)
def dot(a,b):return sum(x*y for x,y in zip(a,b))
def cross(a,b):return tuple(a[i-2]*b[i-1]-a[i-1]*b[i-2] for i in range(3))
def unit(a):return tuple(x/hypot(*a) for x in a)
def lookup(rad):return get(0xa4390c+4*(round(rad*get(0xa43904,'f'))&4095),'f')
def pitch(v,a):
    x,y,z=v
    s,c=lookup(a),lookup(a+pi/2)
    return (x,y*c-z*s,y*s+z*c)
def yaw(v,a):
    x,y,z=v
    s,c=lookup(a),lookup(a+pi/2)
    return (x*c+z*s,y,z*c-x*s)

def directions():
    d=(0.,1.,0.)
    for r in range(7):
        for c in range(8):
            yield d,r,c
            d=yaw(d,-pi/4)
        d=pitch(d,pi/6)
grid=list(directions())
def predict(view,up):
    D,r,c=max(grid,key=lambda v:dot(view,v[0]))
    if r in [0,6]:c=0
    Y=yaw(pitch((0.,0.,-1.),r*pi/6),-c*pi/4)
    X=cross(Y,D)
    # Components in the inverse basis formed from X,Y,D, not assumed orthogonal.
    right=dot(up,cross(Y,D))
    upper=dot(up,cross(D,X))
    return r*8+c,atan2(-right,upper)/(2*pi)
def case(view,up):
    z=unit(view)
    x=unit(cross(up,z))
    y=cross(z,x)
    e=probe(view,camera=(x,y,z))
    actual,roll=e['output'][13],e['output'][9]
    expected,angle=predict(view,y)
    error=abs((roll-angle+.5)%1-.5)
    assert actual==expected and error<1e-5,(view,y,e,expected,angle,error)
    return error
errors=[case(v,(.12,.54,.11)) for v,r,c in grid]
for i in range(120):
    view=[rng.uniform(-20,20) for _ in range(3)]
    up=[rng.uniform(-1,1) for _ in range(3)]
    errors.append(case(view,up))
print(json.dumps(dict(sha256=EXE_SHA256,poses=len(errors),max_roll_error_turns=max(errors))))
