#!/usr/bin/env python3
"""Prepare a private replacement beside staging. Never writes the live Compose or deploys."""

import argparse
import json
import os
from pathlib import Path
import re
import stat

import yaml


APP = Path('/var/lib/casaos/apps/household/docker-compose.yml')
ORIGINAL_SERVICES = {'household-api', 'household-front'}
NEWS_SERVICES = {'household-news-api', 'household-news-web'}


class ComposeLoader(yaml.SafeLoader):
    """Keep Compose's YAML 1.2 scalars, especially old unquoted clock settings."""


ComposeLoader.yaml_implicit_resolvers = {
    first: [
        row for row in resolvers if row[0] not in ('tag:yaml.org,2002:bool', 'tag:yaml.org,2002:int', 'tag:yaml.org,2002:timestamp')
    ]
    for first, resolvers in yaml.SafeLoader.yaml_implicit_resolvers.items()
}

ComposeLoader.add_implicit_resolver('tag:yaml.org,2002:bool', re.compile(r'^(?:true|True|TRUE|false|False|FALSE)$'), list('tTfF'))
ComposeLoader.add_implicit_resolver('tag:yaml.org,2002:int', re.compile(r'^[-+]?[0-9]+$'), list('-+0123456789'))
ComposeLoader.add_constructor('tag:yaml.org,2002:int', lambda loader, node: int(loader.construct_scalar(node), 10))


def load(path):
    if path.stat().st_size > 512 * 1024:
        raise ValueError('Compose muy grande para una preparación automática.')
    doc = yaml.load(path.read_text(encoding='utf-8-sig'), Loader=ComposeLoader)
    if not isinstance(doc, dict):
        raise ValueError('Se esperaba un documento Compose.')
    return doc


def environment(service):
    data = service.get('environment', {})
    if isinstance(data, dict):
        return dict(data)
    if not isinstance(data, list):
        raise ValueError('Formato environment no admitido.')
    result = {}
    for entry in data:
        if not isinstance(entry, str):
            raise ValueError('Variable de entorno no textual.')
        key, contains, value = entry.partition('=')
        if key in result:
            raise ValueError('Hay variables repetidas en el servicio.')
        result[key] = value if contains else None
    return result


def clean_api(config):
    env = environment(config)
    keys = [key for key in env if key.startswith(('MealTypeSettings__', 'MEAL_'))]
    # The published code maps DATABASE_PATH onto DatabaseSettings:DatabasePath.
    if env.get('DATABASE_PATH') == '/data/household.db' and env.get('DatabaseSettings__DatabasePath') == env['DATABASE_PATH']:
        keys.append('DatabaseSettings__DatabasePath')
    for key in keys:
        del env[key]
    if 'OPENAI_API_KEY' not in env or env['OPENAI_API_KEY'] is None:
        env['OPENAI_API_KEY'] = ''
    config['environment'] = env
    return sorted(keys)


def clean_front(config):
    env = environment(config)
    keys = []
    mask_openai_global(env, keys)
    if 'API_BASE_URL' in env and env['API_BASE_URL'] == '':
        keys.append('API_BASE_URL')  # Empty already falls back in the existing nginx image.
        del env['API_BASE_URL']
    config['environment'] = env
    return keys


def mask_openai_global(env, removed):
    # An explicit empty value blocks CasaOS from injecting its global credential.
    if env.get('OPENAI_API_KEY'):
        removed.append('OPENAI_API_KEY')
    env['OPENAI_API_KEY'] = ''


def assert_supported(doc):
    if doc.get('name', 'household') != 'household' or set(doc.get('services', {})) != ORIGINAL_SERVICES:
        raise ValueError('No coincide el proyecto Household de dos servicios.')
    if 'x-casaos' in doc and not isinstance(doc['x-casaos'], dict):
        raise ValueError('Los metadatos de la ficha de CasaOS no son un mapa.')
    if 'include' in doc or any('extends' in item or 'env_file' in item for item in doc['services'].values()):
        raise ValueError('El Compose tiene referencias externas. Revisarlas antes de materializar la sustitución.')


def prepare(original, fragment):
    assert_supported(original)
    if set(fragment.get('services', {})) != NEWS_SERVICES:
        raise ValueError('El fragmento no contiene exactamente los dos servicios de Noticias.')
    shared = 'household-net'
    if shared not in original.get('networks', {}) or any(
        shared not in original['services'][service].get('networks', {}) for service in ORIGINAL_SERVICES
    ):
        raise ValueError('El front y la API de Household deben estar conectados a household-net.')
    for key in ('services', 'networks', 'volumes'):
        target = original.setdefault(key, {})
        additions = dict(fragment[key])
        if key == 'networks' and additions.get(shared) == {}:
            del additions[shared]
        if target.keys() & additions.keys():
            raise ValueError('Colisión de un nombre existente en el Compose.')
        target.update(additions)
    removed = {key: cleaner(original['services'][key]) for key, cleaner in
               (('household-api', clean_api), ('household-front', clean_front))}
    return removed


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--source', required=True, type=Path)
    parser.add_argument('--output', required=True, type=Path)
    parser.add_argument('--fragment', type=Path, default=Path(__file__).with_name('news.compose.yml'))
    args = parser.parse_args()
    source, output = args.source.resolve(), args.output.resolve()

    if source == output or output == APP or output.parent == APP.parent or args.output.exists() or args.output.is_symlink():
        raise ValueError('El candidato necesita un archivo nuevo de staging distinto del Compose activo.')
    mode = output.parent.stat().st_mode
    if mode & (stat.S_IRWXG | stat.S_IRWXO) or output.parent.stat().st_uid != os.getuid():
        raise ValueError('El directorio de staging debe ser privado (0700) y pertenecer al usuario actual.')

    doc = load(source)
    removed = prepare(doc, load(args.fragment))
    fd = os.open(output, os.O_CREAT | os.O_EXCL | os.O_WRONLY, 0o600)
    with os.fdopen(fd, 'w', encoding='utf-8') as file:
        yaml.safe_dump(doc, file, allow_unicode=True, sort_keys=False, width=120)
    print(json.dumps({'candidato': str(output), 'servicios': sorted(doc['services']), 'claves_retiradas': removed}, ensure_ascii=False))


if __name__ == '__main__':
    try:
        main()
    except ValueError as exc:
        raise SystemExit(str(exc)) from None
    except (OSError, yaml.YAMLError, TypeError) as exc:
        # A YAML parse exception can include a line containing a real credential.
        raise SystemExit(f'No se preparó el Compose: {type(exc).__name__}.') from None
