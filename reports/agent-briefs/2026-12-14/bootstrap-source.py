"""Recreate only this package's exact, shallow/sparse baseline; no network access."""
import hashlib
import json
import os
import re
import subprocess
import zlib
from pathlib import Path, PurePosixPath

PACKAGE = Path(__file__).resolve().parent
SOURCE = PACKAGE / 'source'
META = json.loads((PACKAGE / 'SOURCE-BASELINE.json').read_text(encoding='utf-8'))
ENV = {key: value for key, value in os.environ.items() if not key.startswith('GIT_')}

def git(*args, data=None):
    result = subprocess.run(['git', '-C', str(SOURCE), *args], input=data,
                            capture_output=True, check=True, env=ENV)
    return result.stdout.decode('utf-8').strip()

def safe_path(relative):
    parts = PurePosixPath(relative).parts
    assert parts and not relative.startswith('/') and '..' not in parts and '\\' not in relative
    return SOURCE.joinpath(*parts)

assert SOURCE.is_dir() and not (SOURCE / '.git').exists(), 'Use a fresh extracted package/source, not an existing checkout.'
for entry in META['files']:
    if not entry['materialized']:
        continue
    path = safe_path(entry['path'])
    assert path.is_file() and not path.is_symlink(), entry['path']
    data = path.read_bytes()
    assert hashlib.sha256(data).hexdigest() == entry['sha256'], entry['path']
    assert hashlib.sha1(b'blob ' + str(len(data)).encode('ascii') + b'\0' + data).hexdigest() == entry['oid']
git('-c', 'init.templateDir=', 'init', '-q')
gitdir = SOURCE / '.git'
for key, value in {
    'core.autocrlf': 'false', 'core.fsmonitor': 'false', 'commit.gpgsign': 'false',
    'user.name': META['author_name'], 'user.email': META['author_email'],
    'core.hooksPath': str(gitdir / 'disabled-hooks'),
}.items():
    git('config', key, value)
(gitdir / 'disabled-hooks').mkdir()

def write_object(oid, kind, data):
    assert re.fullmatch('[0-9a-f]{40}', oid) and kind in ('commit', 'tree', 'tag', 'blob')
    raw = kind.encode('ascii') + b' ' + str(len(data)).encode('ascii') + b'\0' + data
    assert hashlib.sha1(raw).hexdigest() == oid
    target = gitdir / 'objects' / oid[:2] / oid[2:]
    target.parent.mkdir(parents=True, exist_ok=True)
    if not target.exists():
        target.write_bytes(zlib.compress(raw))

for entry in META['seed_objects']:
    write_object(entry['oid'], entry['type'], (PACKAGE / entry['payload']).read_bytes())
for entry in META['files']:
    if entry['materialized']:
        write_object(entry['oid'], 'blob', safe_path(entry['path']).read_bytes())
(gitdir / 'shallow').write_text(META['shallow_boundary'] + '\n', encoding='ascii')
git('update-ref', 'refs/heads/' + META['task_branch'], META['baseline_commit'])
git('symbolic-ref', 'HEAD', 'refs/heads/' + META['task_branch'])
git('update-ref', 'refs/tags/v0.03.6', META['release_tag_object'])
git('read-tree', 'HEAD')
omitted = [entry['path'] for entry in META['files'] if not entry['materialized']]
if omitted:
    git('update-index', '--skip-worktree', '-z', '--stdin',
        data=('\0'.join(omitted) + '\0').encode('utf-8'))
assert git('status', '--porcelain', '--untracked-files=all') == '', 'Unexpected sparse checkout status.'
assert git('rev-parse', 'HEAD') == META['baseline_commit']
# Omitted historical blobs are deliberate. Prime the cache-tree from the exact
# supplied trees so ordinary commits can reuse unchanged omitted subtrees.
assert git('write-tree', '--missing-ok') == META['baseline_tree']
assert git('write-tree') == META['baseline_tree']
assert git('rev-parse', 'v0.03.6^{}') == META['shallow_boundary']
print('EXACT_SOURCE_BASELINE_OK ' + META['baseline_commit'])
print('SHALLOW_SPARSE_TREE_OK ' + META['baseline_tree'])
print('Materialized files:', sum(entry['materialized'] for entry in META['files']))
print('Omitted historical/report blobs:', len(omitted), '(skip-worktree; not a full archival clone)')
print('No remote configured or contacted. Work only on HANDOVER.md allowed paths.')
