#!/usr/bin/env python3
"""Generate local placeholder radio voice assets using macOS speech synthesis."""
from pathlib import Path
import subprocess
root = Path(__file__).resolve().parents[1] / 'Assets/_DeadMile/Resources/Radio'
root.mkdir(parents=True, exist_ok=True)
phrases = {'available': 'Supply report. Ammunition confirmed at depot. Sector.',
           'destroyed': 'Supply report. Depot attacked. All supplies destroyed. Sector.',
           'threat': 'Infected activity is increasing near your route. Stay alert.',
           'available_end': 'Supplies are available. Plan your route.',
           'destroyed_end': 'Do not approach. Supplies are lost.'}
for letter in 'ABCDE':
    for number in range(1, 6):
        phrases[f'{letter}{number}'] = f'{letter}. {number}.'
for key, text in phrases.items():
    subprocess.run(['say', '-o', str(root / f'{key}.wav'), '--data-format=LEI16@22050', text], check=True)
print(f'Generated {len(phrases)} radio clips.')
