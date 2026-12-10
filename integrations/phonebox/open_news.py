"""Open the tapped Household News article on the PC and record it on the Beelink."""

import ipaddress
import json
import logging
import os
from pathlib import Path
import re
import subprocess
import sys
from urllib.parse import urlsplit


ROOT = Path(__file__).resolve().parent
SSH = Path(os.environ.get('SystemRoot', r'C:\Windows')) / 'System32/OpenSSH/ssh.exe'


def safe_url(value):
    if not isinstance(value, str) or len(value) > 2048:
        return None
    try:
        url = urlsplit(value)
        if url.scheme not in ('http', 'https') or not url.hostname or url.username or url.password or url.port not in (None, 80 if url.scheme == 'http' else 443):
            return None
        host = url.hostname.rstrip('.')
        if '.' not in host or host == 'localhost' or host.endswith(('.local', '.localhost')):
            return None
        try:
            ipaddress.ip_address(host)
            return None
        except ValueError:
            return value
    except ValueError:
        return None


def main():
    logging.basicConfig(filename=ROOT / 'open-news.log', level=logging.WARNING,
                        format='%(asctime)s %(levelname)s %(message)s', encoding='utf-8')
    try:
        if len(sys.argv) != 2 or not sys.argv[1].isascii() or not sys.argv[1].isdigit():
            raise ValueError('invalid slot')
        slot = int(sys.argv[1])
        if not 0 <= slot <= 0x0fffffff:
            raise ValueError('invalid slot')
        settings = json.loads((ROOT/'household-news.json').read_text(encoding='utf-8'))
        host, container = settings.get('sshHost'), settings.get('container')
        if not isinstance(host, str) or not re.fullmatch(r'[A-Za-z0-9_][A-Za-z0-9_.-]{0,63}@[A-Za-z0-9][A-Za-z0-9_.-]{0,127}', host):
            raise ValueError('invalid SSH host')
        if not isinstance(container, str) or not re.fullmatch(r'[A-Za-z0-9][A-Za-z0-9_.-]{0,127}', container):
            raise ValueError('invalid container')
        command = f'docker exec {container} dotnet Household.News.dll phonebox-open {slot}'
        result = subprocess.run([str(SSH), '-o', 'BatchMode=yes', '-o', 'ConnectTimeout=6', host, command],
                                check=True, capture_output=True, timeout=14, creationflags=getattr(subprocess, 'CREATE_NO_WINDOW', 0))
        if len(result.stdout) > 4096:
            raise ValueError('response too large')
        url = safe_url(json.loads(result.stdout).get('url'))
        if not url:
            raise ValueError('invalid article')
        os.startfile(url)  # user tap only; the OS chooses the PC's default browser
        return 0
    except (OSError, ValueError, TypeError, subprocess.SubprocessError) as error:
        logging.warning('Article was not opened (%s)', type(error).__name__)
        return 1


if __name__ == '__main__':
    sys.exit(main())
