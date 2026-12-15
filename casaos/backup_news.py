#!/usr/bin/env python3
"""Write a verified, permission-restricted SQLite and catalog snapshot on Linux."""

import argparse
from contextlib import closing
from datetime import datetime, timezone
import fcntl
import hashlib
import json
import os
from pathlib import Path
import shutil
import sqlite3
import tempfile


def sha256(path):
    with path.open('rb') as stream:
        return hashlib.file_digest(stream, 'sha256').hexdigest()


def backup(database, catalog, lock, destination):
    os.umask(0o077)
    with lock.open('rb') as held, tempfile.TemporaryDirectory(prefix='.news-', dir=destination) as work:
        fcntl.flock(held, fcntl.LOCK_SH | fcntl.LOCK_NB)
        staging = Path(work)
        snapshot = staging / 'news.db'
        with closing(sqlite3.connect(database.resolve().as_uri() + '?mode=ro', uri=True, timeout=15)) as source, \
                closing(sqlite3.connect(snapshot)) as target:
            source.backup(target)
            if target.execute('PRAGMA integrity_check').fetchall() != [('ok',)]:
                raise ValueError('La instantánea de SQLite no pasó integrity_check.')
        shutil.copyfile(catalog, staging / 'catalog.json')
        sources = json.loads((staging / 'catalog.json').read_bytes())
        if not isinstance(sources, list):
            raise ValueError('Se esperaba un catálogo de fuentes.')
        now = datetime.now(timezone.utc)
        manifest = {
            'version': 1,
            'createdAt': now.isoformat(),
            'sha256': {name: sha256(staging / name) for name in ('news.db', 'catalog.json')},
        }
        (staging / 'manifest.json').write_text(json.dumps(manifest, indent=2) + '\n', encoding='utf-8')
        result = destination / now.strftime('household-news-%Y%m%dT%H%M%S%fZ')
        staging.rename(result)
    return result


if __name__ == '__main__':
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('destination', type=Path, help='Directorio privado existente, fuera de AppData')
    parser.add_argument('--database', type=Path, default=Path('/DATA/AppData/household/news-data/news.db'))
    parser.add_argument('--catalog', type=Path, default=Path('/home/elite/.local/share/household-news/private/catalog/catalog.json'))
    parser.add_argument('--lock', type=Path, default=Path('/home/elite/.local/share/household-news/private/catalog.lock'))
    args = parser.parse_args()
    print(backup(args.database, args.catalog, args.lock, args.destination))
