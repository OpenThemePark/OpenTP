#!/usr/bin/env python3
"""Replay World local Golden Ticket decisions in a private x86 address space.

Requires pefile and Unicorn, the supplied French tp.exe and its four extracted
level directories. Never starts the game or reads/writes player data. Values
injected here are test data for the offline emulator only.

Native code traverses the synthetic visitor list and tile flags, truncates
each happiness value, computes its x87 mean, reads profit, checks research
and construction, subtracts the old admissions sample, computes elapsed game
time, awards every matching flag and updates the total/wallet/key counters.
Stubs provide the current profile, advance its map iterator, discard log and
calendar formatting, and collect notifications. No branch or reward patched.
"""
import argparse
import hashlib
import json
from pathlib import Path
import re
import struct
import pefile
from unicorn import Uc, UC_ARCH_X86, UC_MODE_32, UC_HOOK_CODE
from unicorn.x86_const import (UC_X86_REG_EAX as AX, UC_X86_REG_ECX as CX,
                               UC_X86_REG_EIP as IP, UC_X86_REG_ESP as SP)

SHA = 'd0399acfc1bcbdcbe5836814b19e386486bfa06f057646ae7821bc25e9927ac9'
ISLANDS = ('jungle', 'hallow', 'fantasy', 'space')
FIELDS = ('Visitors', 'PeopleInPark', 'Happiness', 'AtLeastThisManyHappyPeople',
          'ProfitYear', 'RecentVisitors', 'RecentVisitorMonths')
PROFILE, HEAD, ENTRY, THEME, META, BANK, RESEARCH, DEFS, TILES = range(0x2000000, 0x2090000, 0x10000)
STACK, STOP, STATS, WORLD, PEOPLE = 0x20fd000, 0x20ff000, 0x2100000, 0x2200000, 0x2400000
CONTROLS = WORLD + 0x1d943c
FIRST = 0x7cfb90


def read_number(filename, field):
    match = re.findall(r'(?mi)^\s*' + re.escape(field) + r'\s+([0-9]+)\b',
                       filename.read_text(encoding='latin-1'))
    if len(match) != 1:
        raise ValueError(f'{filename.name}: expected one {field}')
    return int(match[0])


def check_construction(run, put, path):
    """004ca6b0 -> 00503b30 and 004d3d80. Each row originates in the original
    park WAD and its category defaults. The SAM research category is distinct
    from Info.WhichUIType. Check missing and duplicate live instances by ID."""
    catalog = json.loads(path.read_text())
    for island in ISLANDS:
        rows = catalog[island]
        if not 0 < len(rows) <= 150 or len({r[0] for r in rows}) != len(rows):
            raise ValueError(f'Bad catalogue for {island}')
        put(0x7890a0 + 0x528, len(rows))
        put(CONTROLS + 0x12c0, len(rows))
        for index, (obj, ui, price, category) in enumerate(rows):
            definition = 0x20b0000 + 0x600 * index
            put(0x7890a0 + index * 4, definition)
            put(definition, obj)
            put(definition + 0x4ac, ui)
            put(definition + 0xc4, price)
            put(definition + 0x17c, category)
            put(CONTROLS + index * 32, obj)
            put(CONTROLS + index * 32 + 0x18, 1)
        def eligible():
            return bool(run(0x4ca6b0, STATS) & 255)
        put(RESEARCH + 0x145c, 5)
        for c in range(5):
            put(RESEARCH + 12 + c * 20, rows[c][0], c, 0, 0x3f800000, 0x3f800000)
        assert eligible()
        for c in range(5):
            progress = RESEARCH + 0x1c + c * 20
            put(progress, 0x3f7fffff)  # one float below the required amount
            assert not eligible(), (island, 'unfinished', c)
            put(progress, 0x3f800001)
            assert eligible()
        required = extra = 0
        for index, (obj, ui, price, category) in enumerate(rows):
            count = CONTROLS + index * 32 + 0x18
            put(count, 0)
            missing = not eligible()
            assert missing == (ui != 4 and price == 0), (island, obj)
            required += missing
            extra += missing and category == 4
            put(count, 2)
            assert eligible()
            put(count, 1)
        print(f'PASS {island} {len(rows)} definitions, {required} required including {extra} attachments')


def machine(exe, levels, inventory=None):
    blob = exe.read_bytes()
    if hashlib.sha256(blob).hexdigest() != SHA:
        raise ValueError('Different executable. Addresses apply only to French World ' + SHA)
    pe = pefile.PE(data=blob, fast_load=True)
    u = Uc(UC_ARCH_X86, UC_MODE_32)
    u.mem_map(0, 0x1000)  # FS:0 in the native metadata accessor
    u.mem_map(0x400000, 0xc00000)
    for section in pe.sections:
        u.mem_write(pe.OPTIONAL_HEADER.ImageBase + section.VirtualAddress, section.get_data())
    u.mem_map(PROFILE, 0x500000)

    def put(address, *values):
        u.mem_write(address, struct.pack('<%dI' % len(values), *(n & 0xffffffff for n in values)))

    def get(address):
        return struct.unpack('<I', u.mem_read(address, 4))[0]

    def flags(address, count, mask):
        u.mem_write(address, bytes((mask >> index) & 1 for index in range(count)))

    def run(address, this=PROFILE):
        put(STACK, STOP)
        u.reg_write(SP, STACK)
        u.reg_write(CX, this)
        u.emu_start(address, STOP, count=500000)
        if u.reg_read(IP) != STOP or u.reg_read(SP) != STACK + 4:
            raise RuntimeError(f'unexpected end of {address:x} at {u.reg_read(IP):x}')
        return u.reg_read(AX)

    events = []
    def hook(uc, address, size, data):
        sp = uc.reg_read(SP)
        pop, value = 0, 0
        if address == 0x409410:
            value = PROFILE
        elif address == 0x5b2480:
            it = uc.reg_read(CX)
            put(it, get(get(it)))
        elif address == 0x4d4fa0:
            events.append([get(sp + 4), get(sp + 8)])
            pop = 8
        elif address == 0x5fc660:
            # Date components are unused at 004f8870. Preserve native elapsed time.
            if get(sp) != 0x4f8870:
                raise RuntimeError('Unexpected calendar call')
            pop = 0x24
        elif address != 0x5da3c0:
            raise RuntimeError(hex(address))
        uc.reg_write(AX, value)
        uc.reg_write(SP, sp + 4 + pop)
        uc.reg_write(IP, get(sp))

    for call in (0x409410, 0x5b2480, 0x4d4fa0, 0x5fc660, 0x5da3c0):
        u.hook_add(UC_HOOK_CODE, hook, begin=call, end=call)

    put(PROFILE + 0x3c, HEAD)
    put(HEAD, ENTRY)
    put(PROFILE + 0x20, 1)
    prices = {}
    for i, island in enumerate(ISLANDS):
        offset = i * 0x100
        put(ENTRY + offset, HEAD if i == 3 else ENTRY + offset + 0x100)
        put(ENTRY + offset + 0x20, THEME + offset)
        put(THEME + offset + 0x1c, META + offset)
        prices[island] = read_number(levels / island / 'global.sam', 'Keys.CostToEnter')
        put(META + offset + 0x14, prices[island])

    put(0x80239c, WORLD, TILES)
    put(WORLD + 0x1da720, 1 | (2 << 16), 3 << 16)
    for index, value in enumerate((STATS, STATS, RESEARCH, BANK)):
        put(FIRST + index * 20, value)
    put(WORLD + 0x2a0 + 0x1c, 15000)  # default at 004f7ea9
    u.mem_write(WORLD + 0x2a0, struct.pack('<Q', 125911584000000000))
    if inventory:
        check_construction(run, put, inventory)
        u.mem_write(CONTROLS, bytes(0x12cc))
        u.mem_write(RESEARCH, bytes(0x146c))
    # Three definitions: one required, one category 4, one mystery purchase.
    put(0x7890a0, DEFS, DEFS + 0x1000, DEFS + 0x2000)
    put(0x7890a0 + 0x528, 3)
    put(CONTROLS + 0x12c0, 3)
    for i in range(3):
        put(DEFS + i * 0x1000, i + 1)
        put(CONTROLS + i * 0x20, i + 1)
    put(RESEARCH + 0x145c, 1)
    put(TILES + 8, 1)
    put(TILES + 0x44 + 8, 2)

    def evaluate(island, thresholds, admissions=0, people=0, happinessSum=0, profit=0,
                 initialMask=0, otherLocal=0, globalMask=0, secretMask=0, spent=0,
                 researchDone=False, builtCount=1, category=4, mysteryCost=1,
                 turn=0, olderAdmissions=None, wrapped=False):
        put(0x785790, *thresholds)
        active = ISLANDS.index(island)
        for i in range(4):
            mask = initialMask if i == active else otherLocal if i == (active + 1) % 4 else 0
            flags(THEME + 0x100 * i, 6, mask)
        current = THEME + 0x100 * active
        put(PROFILE + 0x48, current)
        flags(PROFILE + 0x18, 4, globalMask)
        flags(PROFILE + 0x26, 2, secretMask)
        put(PROFILE + 0x1c, spent)
        put(STATS + 0x21c08, admissions)
        put(BANK + 0x124, profit)
        put(WORLD + 0x1da70c, turn)
        put(RESEARCH + 0x18, 0x3f800000, 0x3f800000 if researchDone else 0)
        put(CONTROLS + 0x18, builtCount)
        put(DEFS + 0x1000 + 0x4ac, category)
        put(DEFS + 0x2000 + 0xc4, mysteryCost)
        months = thresholds[-1]
        capacity = 144  # 0x20a64 - 0x20824
        cursor = 1 if wrapped else months if olderAdmissions is not None else months - 1
        put(STATS + 0x20a64, cursor, capacity, int(wrapped))
        put(STATS + 0x20824 + 4 * ((cursor - months) % capacity), olderAdmissions or 0)
        # 004c9130 and 004c7bb0 read this chain. Include one non-visitor and
        # one visitor on an excluded tile. Fractions test truncation per person.
        put(0x7cf56c, FIRST + 4 * 20)
        mean, remainder = divmod(happinessSum, people or 1)
        for i in range(people + 2):
            idx, person = i + 4, PEOPLE + i * 0x200
            put(FIRST + idx * 20, person, idx, 0 if i == people + 1 else FIRST + (idx + 1) * 20)
            put(person, idx | ((2 if i == people else 1) << 16), 256 if i == people + 1 else 0)
            value = mean + (i < remainder) + .75 if i < people else 100.0
            u.mem_write(person + 0x19c, struct.pack('<f', value))
        if run(0x4c9130, STATS) != people:
            raise RuntimeError('Native visitor filter mismatch')
        events.clear()
        run(0x4d4bc0, WORLD + 0x2c0)
        return dict(events=events.copy(), mask=sum(int(x) << i for i, x in enumerate(u.mem_read(current, 6))),
                    earned=run(0x5af530), tickets=run(0x5af5d0), keys=run(0x5af680))
    return evaluate, prices


def vectors(levels, evaluate, prices):
    output = dict(sha256=SHA, prices=prices, thresholds={}, cases=[])
    for island in ISLANDS:
        path = levels / island / 'Standard.sam'
        thresholds = [read_number(path, 'GoldenTicketLocal.' + key) for key in FIELDS]
        output['thresholds'][island] = dict(zip(FIELDS, thresholds))
        first, full, happy, min_people, profit, recent, months = thresholds
        t = ((months + 1) * 2592000 * 4 + 14999) // 15000
        def case(name, ids, **inputs):
            result = evaluate(island, thresholds, **inputs)
            new_mask = sum(1 << x for x in ids)
            earned = sum(inputs.get(key, 0).bit_count() for key in
                         ('initialMask', 'otherLocal', 'globalMask', 'secretMask'))
            events = []
            for slot in ids:
                earned += 1
                keys = 1 + earned // 3
                events.append([slot, 1 if earned % 3 else 3 if keys in prices.values() else 2])
            expected = dict(events=events, mask=inputs.get('initialMask', 0) | new_mask,
                            earned=earned, tickets=earned-inputs.get('spent', 0), keys=1+earned//3)
            if result != expected:
                raise AssertionError((island, name, inputs, result, expected))
            output['cases'].append(dict(island=island, case=name, inputs=inputs, result=result))

        case('empty', [])
        case('below', [], admissions=first-1, people=full-1, happinessSum=(full-1)*happy-1, profit=profit-1)
        case('equal', [], admissions=first, people=full, happinessSum=full*happy, profit=profit)
        case('admission', [0], admissions=first+1)
        case('park', [1], people=full+1)
        case('minimum_occupancy', [], people=min_people, happinessSum=min_people*(happy+1))
        case('exact_happiness', [], people=min_people+1, happinessSum=(min_people+1)*happy)
        case('fractional_happiness', [2], people=min_people+1, happinessSum=(min_people+1)*happy+1)
        case('profit', [4], profit=profit+1)
        case('loss', [], profit=-1)
        case('research_incomplete', [], researchDone=False)
        case('missing_construction', [], researchDone=True, builtCount=0)
        case('category_required', [], researchDone=True, category=3)
        case('non_mystery_required', [], researchDone=True, mysteryCost=0)
        case('research_and_construction', [3], researchDone=True)
        former = first + 31
        history = dict(admissions=former+recent+1, initialMask=1)
        case('no_history', [], **history, turn=t)
        case('equal_recent', [], **history, turn=t, olderAdmissions=former+1)
        case('before_seventh_month', [], **history, turn=t-1, olderAdmissions=former)
        case('seventh_month', [5], **history, turn=t, olderAdmissions=former)
        case('ring_wrap', [5], **history, turn=t, olderAdmissions=former, wrapped=True)
        base = dict(admissions=former+recent+1, people=full+1, happinessSum=(full+1)*happy+1, profit=profit+1)
        case('four_simultaneous', [0,1,2,4], **base)
        case('spent_prior_ticket', [0,1,2,4], **base, otherLocal=3, spent=1)
        case('secret_and_global', [0,1,2,4], **base, globalMask=2, secretMask=1)
        all_six = dict(**base, researchDone=True, turn=t, olderAdmissions=former)
        case('all_six', list(range(6)), **all_six)
        case('only_missing', [1,3,5], **all_six, initialMask=21)
        case('repeat', [], **all_six, initialMask=63, spent=1)
    return output


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--exe', type=Path, required=True)
    parser.add_argument('--levels', type=Path, required=True)
    parser.add_argument('--inventory', type=Path, help='Also verify Fixtures/world-construction.json')
    destination = parser.add_mutually_exclusive_group(required=True)
    destination.add_argument('--output', type=Path)
    destination.add_argument('--check', type=Path)
    args = parser.parse_args()
    result = vectors(args.levels, *machine(args.exe, args.levels, args.inventory))
    if args.check:
        if result != json.loads(args.check.read_text()):
            raise SystemExit('Fixture differs from native execution')
    else:
        args.output.write_text(json.dumps(result, indent=2) + '\n')
    print(f"PASS {len(result['cases'])} native local-ticket cases for {len(ISLANDS)} islands")
