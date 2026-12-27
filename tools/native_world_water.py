"""World FR. Set E to the user's tp.exe. Reuse the Jungle kart oracle's
synthetic map, account, direction tables and unmodified placement code.
No game files or persistent player state are written.
"""
from native_world_station import (u, put, get, run, index, upper, edge, closed, obj, lower, account,
                                  AX, BX, CX, IP, SP, BP, stack, struct, ride, nodes)
# 00524e32 dispatches WhichTrackType 2 to root type 16, not kart type 11.
put(0x81ecac, 2)
u.reg_write(SP, stack)
u.reg_write(BX, 0)
run(0x524e32, 0x524e49)
assert get(stack - 8) == 16
for degrees, expected in ((0, (44,41,38,41,4)), (90, (41,35,41,41,1)),
                          (180, (35,38,41,38,64)), (270, (38,44,38,38,16))):
    put(obj + 5, 40, 'B')
    put(obj + 7, 40, 'B')
    put(obj + 0x10, degrees)
    u.reg_write(SP, stack)
    run(0x5251bb, 0x525259)
    assert (*struct.unpack('<4i', u.mem_read(0x7639e0, 16)), get(0x818c50, 'B')) == expected
# 00523622 resolves the catalogue definition. Start just after that lookup
# with the base upgrade cost from Jungle Wateride.sam at definition + 0x1b8.
u.reg_write(SP, stack)
u.reg_write(AX, obj)
put(obj + 0x1b8, 5000)
run(0x523627, 0x523633)
assert get(0x81af4c) == 5000
# Standard.sam Costs.WaterTrackCell -> 0081b43c. Only an external root is charged.
put(0x785608, 500)
u.reg_write(SP, stack-4)
run(0x4081bb, 0x4081c9)
assert get(0x81b43c) == 500
for kind, preview, balance, expected in ((16,0,500,500), (16,0,499,None),
                                        (16,1,0,0), (17,0,0,0), (18,0,0,0)):
    put(0x8186d4, preview, 'B')
    put(account + 0xc, balance)
    u.reg_write(SP, stack)
    u.reg_write(CX, upper(index(82, 25)))
    put(stack + 4, kind)
    run(0x538fc0, 0x539003)
    if expected is None:
        run(0x539044, 0x539080)
        assert get(account + 0xc) == balance
    else:
        run(0x539044, 0x53908c)
        run(0x5391ba, 0x5391e3)
        assert balance - get(account + 0xc) == expected
print('Water 4 rotations, 500 accepted, 499 refused, preview=0, linked=0, station=0')
put(obj + 5, 81, 'B')
put(obj + 7, 28, 'B')
put(obj + 0x10, 90)
owner = index(81, 28)
put(upper(owner), owner, 'H')
put(lower + (owner-1)*68 + 0x24, 7, 'H')
put(0x8186c4, upper(owner))
u.reg_write(SP, stack)
run(0x5251bb, 0x525259)
assert struct.unpack('<4i',u.mem_read(0x7639e0,16)) == (82,23,82,29)
for west in (74,72):
    route = [(82,27),(82,25)]
    for x,y in [(82,23),(80,23),(80,21),(88,21),(88,5),(west,5),(west,3),(90,3),(90,29),(82,29)]:
        while route[-1] != (x,y):
            i,j = route[-1]
            route.append((i+2*((x>i)-(x<i)),j+2*((y>j)-(y<j))))
    assert len(set(route)) == len(route) == 124-west
    for i, point in enumerate(route):
        at = upper(index(*point))
        put(at,index(*point),'H')
        put(at + 8, 0x12 if i<2 else 0x10)
        mask = edge(point,route[i-1]) | edge(point,route[(i+1)%len(route)])
        put(at + 12,mask)
        put(at + 16,owner,'H')
        kind = {5:5,65:6,80:7,20:8,68:9,17:10}[mask]
        node = nodes+i*0x28
        put(node+4,kind | (0x10000 if i<2 else 0))
        put(node+0x24,node+0x28 if i+1<len(route) else 0)
    assert closed() == 1
    put(upper(index(84,21))+12,16,'B')
    assert closed() == 0
    # Walk the matching section chain. 004cc6f0 calls 00545310 for track type 2.
    u.reg_write(SP, stack)
    put(stack, 0x880000)
    put(stack+4,0x100)
    for i in range(4): put(stack+8+4*i, ride+0x300+4*i)
    u.emu_start(0x545310,0x880000,count=100000)
    assert u.reg_read(IP) == 0x880000 and u.reg_read(AX) == len(route)
    print('Water',len(route),'sections including station, closed=1 broken=0, external cost',500*(len(route)-2))


    # Native 004e06d4..fe passes these four outputs to 00545310.
    # Place those same results on its stack before the rating expression.
    stats = tuple(get(ride+0x300+4*i) for i in range(4))
    u.reg_write(SP, stack-0x14)
    u.reg_write(BX, 75)  # Jungle Wateride.sam UsageInfo.ExcitementLevel
    u.reg_write(BP, 0)
    for offset, value in zip((0x14,0x10,0x30,0x18),stats): put(stack+offset,value)
    run(0x4e06fe, 0x4e075e)
    assert stats == (10, 12, 0, 0) and get(stack + 0x30) == 77
    print('water stats', stats, 'base rating', get(stack + 0x30))
