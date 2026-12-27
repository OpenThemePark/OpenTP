"""Recalculate the expected bankruptcy from the UI log, independent of the GDScript."""
from pathlib import Path
import datetime as dt
import json
import re
import sys

def verify(folder):
    lines = (folder / 'log').read_text(errors='replace').splitlines()
    loans = [re.fullmatch(r'F03_LOAN (\d+) T(\d+) balance=(\d+)(?:\.0+)?', line)
             for line in lines if line.startswith('F03_LOAN ')]
    assert len(loans) == 15
    for i, row in enumerate(loans, 1):
        assert row and int(row[1]) == i and int(row[3]) == 49_850 - i * (36 * 365 - 10_000), row
    events = [json.loads(s[7:]) for s in lines if s.startswith('REPLAY {')]
    assert not any(e['action'] == 'FAIL' for e in events)
    start, = [e for e in events if e['action'] == '09_before_close']
    assert start['cash'] == 30 and start['park'] == 'science'
    rows = [json.loads(s.split(' ', 1)[1]) for s in lines if s.startswith('F03_CLOSE {')]
    expected = compute(start['turn'])
    assert len(rows) == len(expected), (rows, expected)
    for i, (row, t) in enumerate(zip(rows, expected), 1):
        assert row['turn'] == t and row['red'] == expected[0]
        assert row['cash'] == 30 - 50 * i and row['due'] is (i == len(rows))
    assert sum(s.startswith('F03_NATURAL_BANKRUPTCY PASS ') for s in lines) == 1
    for stem in ('09_before_close','10_first_deficit','11_still_playing','12_bankrupt','13_after_escape'):
        assert (folder / (stem + '.png')).read_bytes().startswith(b'\x89PNG\r\n\x1a\n')
    print('F03 validé, premier découvert au tour', expected[0],
          'et faillite au tour', expected[-1], 'après', len(expected)-1, 'clôtures supplémentaires.')

def compute(turn):
    # First instant of each subsequent Gregorian month, rounded up to a park turn.
    epoch = dt.datetime(2000,1,1)
    date = epoch + dt.timedelta(seconds=3750 * turn)
    due = []
    for _ in range(9):
        date = dt.datetime(date.year + int(date.month == 12), date.month % 12 + 1, 1)
        due.append(((date - epoch).days * 86400 + 3749) // 3750)
        if (due[-1] - due[0]) * 3750 >= 180 * 86400:
            return due
    raise AssertionError('No eligible month close')

if __name__ == '__main__':
    verify(Path(sys.argv[1]))
