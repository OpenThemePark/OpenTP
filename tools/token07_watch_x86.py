"""Watch all guest accesses overlapping token 7 during existing startup/controller cases."""
from itertools import product
import json
import sys
from unittest.mock import patch
from unicorn import Uc, UC_HOOK_MEM_READ, UC_HOOK_MEM_WRITE, UC_MEM_WRITE
from unicorn.x86_const import UC_X86_REG_EIP
import person_replay_start_x86_probe as startup
import person_replay_controller_x86_probe as controller
from token45_reader_x86 import BASE, mapped_pe, require


def watch(module, image, args):
    owner = module.OWNER
    cell = owner + 0x50
    hits, controls, instances = [], [], []

    def access(cpu, kind, addr, size, value, data):
        if addr < cell + 4 and addr + size > cell:
            hits.append([cpu.reg_read(UC_X86_REG_EIP), kind, addr-owner, size])
        if kind == UC_MEM_WRITE and addr == owner+0x24:
            controls.append(cpu.reg_read(UC_X86_REG_EIP))

    def factory(*params):
        cpu = Uc(*params)
        cpu.hook_add(UC_HOOK_MEM_READ | UC_HOOK_MEM_WRITE, access)
        instances.append(cpu)
        return cpu

    with patch.object(module, 'Uc', factory):
        module.run(image, BASE, *args)
    require(len(instances) == 1, 'missing instrumented emulator')
    require(not hits, f'cell access: {hits}')
    return dict(args=args, accesses=hits, control_writes=controls)


if __name__ == '__main__':
    digest, image = mapped_pe(sys.argv[1])
    rows = {}
    for module, matrix in ((startup, product(range(2), range(4), range(2))),
                           (controller, product(range(3), range(2), (0,1,9)))):
        cases = [watch(module, image, args) for args in matrix]
        require(any(row['control_writes'] for row in cases), 'no positive control')
        rows[module.__name__] = cases
    print(json.dumps(dict(sha256=digest, offset=0x50, cases=rows,
                          scope='relocated owner, guest accesses only; injected services and token55 handler'),
                     sort_keys=True, separators=(',', ':')))
