"""Inc. Supply return code of 0060b440 at six state-1 callers. Exercise
the original dispatch and condition update without running another job."""
from native_inc_staff_condition import uc, put, setup, execute, check, person, counts, SI, AX, get

# 0060b4d4 failure=2, 0060b512 arrival=0. Pending patrol=1.
branches={4:(0x5da2ca,0x5da2da,0x5da2dc),5:(0x5d575a,0x5d576a,0x5d576c),
          6:(0x5d1ef0,0x5d1f00,0x5d1ebb),7:(0x5d3d18,0x5d3d28,0x5d3d2b),
          8:(0x61b662,0x61b672,0x61b675),20:(0x5d2aaa,0x5d2aba,0x5d2abc)}
put(0xa02260,'I',100000)
for job,(site,walking,done) in branches.items():
    for result in (0,1,2):
        setup(job,50000,0,50,37.25,9.5,35.25)
        uc.reg_write(SI,person)
        uc.reg_write(AX,result)
        execute(site,walking if result==1 else done)
        check('patrol',(37.225,9.5,35.2) if result==1 else (37.25,9.5,35.25))
for job,entry in ((6,0x62b3e0),(8,0x6287a0)):
    setup(job,18321,0,50,100,70,100)
    put(person+0x1b4,'I',24)
    for step in range(1200):
        if job==6:execute(entry)
        else:execute(entry,0x628a4a)
    check('1200',(50.9918212890625,70,1.9842098951339722))
    print(job,get(person+0x230,'3f'))
print(counts)
