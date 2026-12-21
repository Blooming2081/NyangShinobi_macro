#!/usr/bin/env python3
"""Check the complete image inventory, stable IDs, source hashes and active paths."""
from __future__ import annotations

import argparse
from collections import Counter, defaultdict
import csv
import hashlib
import json
from pathlib import Path
import struct
import zipfile

ROOT = Path(__file__).resolve().parents[1]


def validate(root: Path, source_zip: Path | None = None) -> tuple[list[str], dict]:
    problems = []
    def require(condition, message):
        if not condition:
            problems.append(message)
    def load(name):
        return json.loads((root / name).read_text('utf-8-sig'))
    try:
        manifest = load('data/asset_manifest.v0.1.json')
        catalog = load('data/screen_catalog.v0.1.json')
        audit = load('data/asset_path_map.v0.1.json')
        entries = manifest['assets']
        mappings = audit['mappings']
        by_path = {e['path']: e for e in entries}
        require(len(by_path) == len(entries), 'duplicate manifest path')
        require(len({e['path'].casefold() for e in entries}) == len(entries), 'Windows case collision')
        require(len({e['templateId'] for e in entries}) == len(entries), 'duplicate stable templateId')
        require(len({e['oldPath'] for e in mappings}) == len(mappings), 'duplicate source mapping')
        require({e['newPath'] for e in mappings} == set(by_path), 'mapping/manifest path mismatch')
        require(len(mappings) == len(entries), 'mapping count mismatch')
        included = {e['path'] for e in entries if e['included']}
        actual = {p.relative_to(root).as_posix() for p in (root/'assets').rglob('*') if p.is_file() and p.suffix.lower() == '.png'}
        require(included == actual, f'missing/unregistered images: missing={sorted(included-actual)}, extra={sorted(actual-included)}')
        templates = 0
        full_screens = 0
        for entry in entries:
            relative = entry['path']
            target = (root/relative).resolve()
            require((root/'assets').resolve() in target.parents, f'path outside assets: {relative}')
            matching = entry.get('matchingTemplate', False)
            if matching:
                templates += 1
                require(entry['included'] and entry['status'] == 'required' and entry['role'] != 'full_screen_reference', f'reference is matchable: {relative}')
            if not entry['included']:
                continue
            if entry['role'] == 'full_screen_reference':
                full_screens += 1
                require(not matching, f'full screen enabled for matching: {relative}')
            if not target.is_file():
                continue
            data = target.read_bytes()
            require(len(data) == entry['sizeBytes'] and hashlib.sha256(data).hexdigest() == entry['sha256'], f'asset bytes changed: {relative}')
            require(data[:8] == b'\x89PNG\r\n\x1a\n', f'not a PNG: {relative}')
            width, height = struct.unpack('>II', data[16:24])
            require((width, height) == (entry['width'], entry['height']), f'dimension metadata mismatch: {relative}')
            require(not any(k in entry for k in ['sampleKey', 'sampleRef']), 'package-only field in manifest')
            require(entry.get('displayName') and '/' not in entry['displayName'].replace(' / ', ''), f'invalid displayName: {relative}')
            if (width, height) == (480, 1320):
                require(entry['role'] == 'full_screen_reference' and not matching, f'full frame: {relative}')
            require(not matching or entry['role'] not in ('candidate', 'reference'), f'unverified: {relative}')
            require(bool(entry['templateId'].strip()), f'empty template id: {relative}')
            if '/인법/' in relative or entry['role'] == 'skill':
                folder = catalog['priorityFolders'].get(entry.get('rank'))
                require(entry['role'] == 'skill' and folder and relative.startswith(folder + '/') and
                        entry.get('variant') in ('card', 'icon'), f'invalid skill: {relative}')
        hashes = defaultdict(list)
        for mapping in mappings:
            entry = by_path[mapping['newPath']]
            require(mapping['sizeBytes'] == entry['sizeBytes'], f'mapping size mismatch: {entry["path"]}')
            if mapping['verification'] == 'user_edited_reference':
                require(entry['role'] == 'full_screen_reference' and not entry['matchingTemplate'] and
                        mapping['sha256Before'] != mapping['sha256After'], f'invalid edited reference: {entry["path"]}')
            else:
                require(mapping['sha256Before'] == mapping['sha256After'], f'unexpected edit: {entry["path"]}')
            require(mapping['sha256After'] == entry['sha256'], f'pre/post SHA mismatch: {mapping["oldPath"]}')
            require(mapping['templateId'] == entry['templateId'], f'ID changed: {mapping["oldPath"]}')
            if mapping['origin'] == 'existing':
                require(mapping['templateId'] == mapping['oldPath'], f'legacy stable ID changed: {mapping["oldPath"]}')
            if entry['included']:
                hashes[entry['sha256']].append(entry['path'])
            if mapping['verification'] == 'ambiguous':
                require(Path(mapping['oldPath']).name == Path(mapping['newPath']).name, 'ambiguous image was renamed')
        duplicates = {key: sorted(paths) for key, paths in hashes.items() if len(paths) > 1}
        declared = {e['sha256']: sorted(e['paths']) for e in audit['intentionalDuplicates']}
        require(not duplicates and not declared, 'duplicate image hash')
        require(manifest['counts'] == dict(Counter(e['status'] for e in entries)), 'status count mismatch')
        summary = dict(includedImages=len(included), matchingTemplates=templates, fullScreenReferences=full_screens,
                       unavailableImages=len(entries)-len(included))
        require(manifest['inventoryCounts'] == summary, 'inventory count mismatch')
        require(audit['summary'] == dict(originalIncluded=sum(m['origin']=='existing' for m in mappings),
                newPhotos=sum(m['origin']=='photo' for m in mappings), totalIncluded=len(included),
                matchingTemplates=templates, fullScreenReferences=full_screens, unavailable=len(entries)-len(included)), 'source count mismatch')
        require({e['path'] for e in catalog['screenElements']} == set(by_path), 'catalog inventory mismatch')
        require(len(catalog['screenElements']) == len(entries), 'duplicate catalog entries')
        for element in catalog['screenElements']:
            other = by_path[element['path']]
            for key in ('templateId','screenId','status','role','matchingTemplate','displayName','mode'):
                require(element[key] == other[key], f'catalog {key} mismatch: {element["path"]}')
        if (root/'data/workflows.v0.1.json').is_file():
            def strings(value):
                if isinstance(value, str): yield value
                elif isinstance(value, dict):
                    for v in value.values(): yield from strings(v)
                elif isinstance(value, list):
                    for v in value: yield from strings(v)
            for value in strings(load('data/workflows.v0.1.json')):
                if value.startswith('assets/'):
                    require(value in included and (root/value).is_file(), f'workflow path missing: {value}')
            workflows = load('data/workflows.v0.1.json')
            for feature in (workflows['mission'], workflows['mirror'], workflows['nekoNinja'],
                            workflows['mission']['doubleReward'], workflows['globalInterrupts']['dateChange']):
                require(feature['enabled'] is False and feature['unavailableOutcome'] == 'NeedsUserAction',
                        'unverified workflow enabled')
            for step in workflows['mission']['steps']:
                if step['id'] in ('M07', 'M10'):
                    require(step['action'] == 'registered_priority_only' and
                            step['onEmpty'] == step['onNoMatch'] == 'NeedsUserAction', 'unsafe skill fallback')
            selection = [s for s in workflows['mission']['steps'] if s['id'] in ('M07', 'M10')]
            require([s['id'] for s in selection] == ['M07', 'M10'], 'missing mission skill gate')
            mirror = [s for s in workflows['mirror']['steps'] if s['id'] == 'R07']
            require(len(mirror) == 1 and mirror[0]['onEmpty'] == mirror[0]['onNoMatch'] == 'NeedsUserAction',
                    'unsafe mirror skill fallback')
            settings = load('data/settings.default.v0.1.json')['mission']
            priorities = settings['skillPriorities']
            require(set(priorities) == set(catalog['priorityFolders']) == {'lower','upper','extreme'}, 'rank mismatch')
            for rank, ordered in priorities.items():
                eligible = {e['templateId'] for e in entries if e['role'] == 'skill' and
                            e['rank'] == rank and e['matchingTemplate'] and e['included']}
                require(isinstance(ordered, list) and len(ordered) == len(set(ordered)) and
                        set(ordered) <= eligible, f'unregistered priority: {rank}')
            ids = {e['templateId'] for e in entries if e['included']}
            for case in catalog['referenceCases']:
                require({case['referenceId'], *case['compareWith']} <= ids, f'unknown case reference: {case["id"]}')
            for rule in catalog['criticalRules']:
                require(rule['enabled'] is False and rule['effect'] == 'NeedsUserAction',
                        f'unverified rule: {rule["id"]}')
        if (root/'data/asset_overview.v0.1.csv').is_file() or (root/'NyangShinobi.slnx').exists():
            with (root/'data/asset_overview.v0.1.csv').open(encoding='utf-8-sig', newline='') as stream:
                overview = list(csv.DictReader(stream))
            for row in overview:
                require(all(str(by_path[row['path']].get(k, '')) == v for k,v in row.items()), f'CSV mismatch: {row["path"]}')
            require(len(overview) == len(entries) and {e['path'] for e in overview} == set(by_path), 'CSV overview mismatch')
        if source_zip is not None:
            archive_info = manifest['sourceArchives'][0]
            require(hashlib.sha256(source_zip.read_bytes()).hexdigest() == archive_info['sha256'], 'source ZIP changed')
            with zipfile.ZipFile(source_zip) as archive:
                images = {e.filename for e in archive.infolist() if not e.is_dir() and e.filename.lower().endswith('.png')}
                photos = {m['oldPath'].split('!',1)[1]:m for m in mappings if m['origin']=='photo'}
                require(images == set(photos), 'source ZIP omissions')
                for name in images & set(photos):
                    require(hashlib.sha256(archive.read(name)).hexdigest() == photos[name]['sha256Before'], f'source photo changed: {name}')
        summary['duplicateGroups'] = len(duplicates)
        summary['uniqueImageHashes'] = len(hashes)
        return problems, summary
    except (OSError, ValueError, KeyError, TypeError, struct.error) as error:
        return problems+[str(error)], {}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--root', type=Path, default=ROOT)
    parser.add_argument('--source-zip', type=Path)
    args = parser.parse_args()
    problems, summary = validate(args.root.resolve(), args.source_zip)
    if problems:
        print('FAILED:', *problems, sep='\n - ')
        return 1
    print('PASS: '+json.dumps(summary, ensure_ascii=False))
    return 0


if __name__ == '__main__':
    raise SystemExit(main())
