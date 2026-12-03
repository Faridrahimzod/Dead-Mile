#!/usr/bin/env python3
"""Run four real development players on loopback; retain logs and reports."""
import json
import sys
from pathlib import Path
import subprocess
import time

ROOT = Path(__file__).resolve().parents[1]
BINARY = ROOT / 'Artifacts/DeadMile.app/Contents/MacOS/DEAD MILE'
disconnect = '--disconnect-client' in sys.argv
conflict = '--conflict' in sys.argv
impact = '--impact' in sys.argv
OUT = ROOT / ('Artifacts/lan-client-disconnect' if disconnect else 'Artifacts/lan')
OUT.mkdir(parents=True, exist_ok=True)
processes = []
try:
    for mode, delay in [('host', 0), ('driver', 2), ('gunner', 0), ('extra', 3)]:
        time.sleep(delay)
        report = OUT / (mode + '.json')
        if report.exists():
            report.unlink()
        command = [str(BINARY), '-batchmode', '-nographics', '-dmProbe', mode,
                   '-dmReport', str(report), '-dmPort', '7788',
                   '-logFile', str(OUT / (mode + '.log'))]
        if disconnect: command += ['-dmDisconnectClient', '1']
        if conflict: command += ['-dmConflict', '1']
        if impact: command += ['-dmImpact', '1']
        processes.append((mode, subprocess.Popen(command, stdout=subprocess.DEVNULL, stderr=subprocess.STDOUT)))
    for mode, process in processes:
        code = process.wait(timeout=70)
        report = OUT / (mode + '.json')
        print(mode, 'exit=', code, report.read_text() if report.exists() else 'MISSING REPORT', flush=True)
finally:
    for _, process in processes:
        if process.poll() is None:
            process.terminate()

reports = {mode: json.loads((OUT / (mode + '.json')).read_text()) for mode, _ in processes}
assert reports['extra']['error'] == 'Room is full (3 players).', reports['extra']
assert reports['host']['players'] >= 2
assert reports['host']['role'] == 'Navigator'
assert reports['gunner']['phase'] == 'Disconnected'
assert reports['host']['shots'] > 0
if disconnect:
    assert reports['host']['phase'] == 'Disconnected'
else:
    assert reports['host']['phase'] == 'Outbound'
    assert reports['host']['kills'] >= 2
    assert reports['host']['bulletKills'] > 0
    assert not reports['host']['grenade']
    assert reports['host']['hp'] == reports['gunner']['hp']
    assert reports['driver']['phase'] == 'Disconnected'
    assert reports['host']['rounds'] == reports['gunner']['rounds']
    assert reports['host']['reserve'] == reports['gunner']['reserve']
    hp = reports['host']['position']; cp = reports['gunner']['position']
    assert sum((hp[k] - cp[k])**2 for k in ('x', 'y', 'z')) < 1
    assert hp['x']**2 + hp['z']**2 > 100
if impact:
    for mode in ('host', 'driver', 'gunner'):
        assert reports[mode]['collisionSequence'] == 1, reports[mode]
        assert reports[mode]['hp'] == 47, reports[mode]
print('LAN ASSERTIONS PASSED', flush=True)
