"""Build the PhoneBox HTML from the user's existing icon set and the supplied FitGirl image."""

import argparse
import base64
import hashlib
import json
from pathlib import Path
import re


ROOT = Path(__file__).resolve().parents[2]


def build(previous, output):
    text = previous.read_text(encoding='utf-8')
    match = re.search(r'(?m)^\s*const ICONS = (\{.*\});$', text)
    if not match:
        raise ValueError('The previous PhoneBox panel does not contain its icon catalog.')
    icons = json.loads(match.group(1))
    image = (ROOT/'Web/assets/fitgirl-repacks.jpg').read_bytes()
    icons['fitgirl'] = 'data:image/jpeg;base64,' + base64.b64encode(image).decode('ascii')
    template = (Path(__file__).parent/'News.template.html').read_text(encoding='utf-8')
    if template.count('__ICONS__') != 1 or output.exists():
        raise ValueError('The template is invalid or the output already exists.')
    result = template.replace('__ICONS__', json.dumps(icons, ensure_ascii=False, separators=(',',':')))
    if len(result.encode()) > 180000:
        raise ValueError('The resulting PhoneBox HTML exceeds the expected limit.')
    output.write_text(result, encoding='utf-8')
    return {'html_sha256': hashlib.sha256(output.read_bytes()).hexdigest(), 'icon_count': len(icons)}


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--previous', type=Path, required=True)
    parser.add_argument('--output', type=Path, required=True)
    args = parser.parse_args()
    print(json.dumps(build(args.previous, args.output)))
