"""Publish the two checked-in packages as one rolling GitHub release, then update main/repo.json."""
import hashlib
import io
import json
import os
import re
import subprocess
import sys
import tempfile
import time
import zipfile
from pathlib import Path

REPO = 'MWangLF/corruption'
EDITIONS = {
    'Corruption': ('main', 'latest.zip'),
    'CorruptionCompat': ('compat', 'latest-compat.zip'),
}
LISTING = Path('repo.json')
TAG = 'latest'


def run(*args, data=None):
    return subprocess.check_output(args, input=data)


def api(path, update=None):
    args = ['gh', 'api', f'repos/{REPO}/{path}']
    if update is not None:
        args.extend(['-X', 'PATCH', '--input', '-'])
    return json.loads(run(*args, data=None if update is None else json.dumps(update).encode()))


def require(ok, message):
    if not ok:
        raise ValueError(message)


def version(text):
    require(re.fullmatch(r'[0-9]+(?:\.[0-9]+){3}', text), f'Invalid version: {text}')
    return tuple(map(int, text.split('.')))


def package(name, row, directory):
    branch, filename = EDITIONS[name]
    ref = 'HEAD' if branch == 'main' else 'refs/remotes/origin/compat'
    commit = run('git', 'rev-parse', ref).decode().strip()
    number = run('git', 'show', f'{commit}:version.txt').decode().strip()
    require(version(number) >= version(row['AssemblyVersion']), f'{branch}: version would go backwards')
    data = run('git', 'show', f'{commit}:latest.zip')
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        files = z.namelist()
        require(len(set(files)) == len(files) and z.testzip() is None, f'{branch}: damaged ZIP')
        require(all('/' not in f and '\\' not in f and (f.endswith(('.dll', '.xml', '.pdb')) or
                    f in ('balance.json', name + '.json', name + '.deps.json')) for f in files),
                f'{branch}: unexpected package contents')
        require({name + '.dll', 'balance.json', 'Corruption.Core.dll'} <= set(files) and
                not any(n != name and n + '.dll' in files for n in EDITIONS), f'{branch}: wrong DLL')
        manifest = json.loads(z.read(name + '.json'))
        deps = json.loads(z.read(name + '.deps.json'))['libraries']
        require(manifest['InternalName'] == name and manifest['AssemblyVersion'] == number and
                f'{name}/{number}' in deps, f'{branch}: version or internal name mismatch')
    path = directory / filename
    path.write_bytes(data)
    return path, manifest, hashlib.sha256(data).hexdigest(), commit


def assets(release):
    return {a['name']: a for a in release['assets']}


def matches(asset, digest):
    return asset and asset['state'] == 'uploaded' and asset['digest'] == 'sha256:' + digest


def update_asset(path, digest, current):
    if matches(current, digest):
        return
    # Upload and verify the replacement before retiring a working download.
    pending = path.with_name('pending-' + path.name)
    path.rename(pending)
    run('gh', 'release', 'upload', TAG, pending, '--clobber')
    staged = assets(api('releases/tags/latest'))[pending.name]
    require(matches(staged, digest), f'Bad upload: {pending.name}')
    if current:
        api('releases/assets/' + str(current['id']), {'name': 'previous-' + path.name})
    try:
        api('releases/assets/' + str(staged['id']), {'name': path.name})
    except Exception:
        if current and path.name not in assets(api('releases/tags/latest')):
            api('releases/assets/' + str(current['id']), {'name': path.name})
        raise


def notes(packages, before):
    lines = ['两个正式下载项目共用角色存档，请只启用一版。', '']
    for name, (path, meta, digest, commit) in packages.items():
        lines.append(f"- **{meta['Name']}** {meta['AssemblyVersion']} · [{path.name}]({meta['DownloadLinkInstall']}) · [源码](https://github.com/{REPO}/tree/{commit})")
    lines.extend(['', f'[卫月订阅地址](https://raw.githubusercontent.com/{REPO}/main/repo.json)', '',
                  '<!-- downloads-before: ' + json.dumps(before, sort_keys=True) + ' -->'])
    return '\n'.join(lines)


def publish(packages, rows, directory):
    for name, (branch, _) in EDITIONS.items():
        require(api('git/ref/heads/' + branch)['object']['sha'] == packages[name][3], f'Stale {branch} checkout')
    releases = api('releases?per_page=100')
    release = next((r for r in releases if r['tag_name'] == TAG), None)
    main_sha = packages['Corruption'][3]
    if not release:
        before = {n: sum(a['download_count'] for r in releases if not r['draft'] for a in r['assets']
                         if a['name'].startswith(n + '-') and a['name'].endswith('.zip')) for n in EDITIONS}
        title = directory / 'title.txt'
        title.write_text('Corruption（中文版 / 适配版）', encoding='utf-8')
        body = directory / 'notes.md'
        body.write_text(notes(packages, before), encoding='utf-8')
        run('gh', 'release', 'create', TAG, *(p[0] for p in packages.values()), '--target', main_sha,
            '--title', title.read_text(encoding='utf-8'), '--notes-file', body, '--latest')
        release = api('releases/tags/latest')
    require(not release['draft'] and not release['prerelease'] and not release['immutable'], 'Unexpected release state')
    marker = re.search(r'<!-- downloads-before: (\{.*?\}) -->', release['body'])
    require(marker, 'Unrecognized latest release, refusing to overwrite')
    before = json.loads(marker[1])
    current = assets(release)
    for name, (path, _, digest, _) in packages.items():
        old = current.get(path.name)
        if old and not matches(old, digest):
            before[name] += old['download_count']
        update_asset(path, digest, old)

    verified = assets(api('releases/tags/latest'))
    for name, (path, _, digest, _) in packages.items():
        require(matches(verified.get(path.name), digest), f'Unverified: {path.name}')
        rows[name]['DownloadCount'] = max(int(rows[name].get('DownloadCount', 0)),
                                         before[name] + verified[path.name]['download_count'])
    body = notes(packages, before)
    if release['body'].strip() != body:
        api('releases/' + str(release['id']), {'body': body})
        if api('git/ref/tags/latest')['object']['sha'] != main_sha:
            api('git/refs/tags/latest', {'sha': main_sha, 'force': False})
    for path, *_ in packages.values():
        previous = verified.get('previous-' + path.name)
        if previous:
            run('gh', 'api', '-X', 'DELETE', f"repos/{REPO}/releases/assets/{previous['id']}")


def main(directory):
    os.environ.update(GH_HOST='github.com', GH_REPO='github.com/' + REPO, GH_PROMPT_DISABLED='1')
    listing = json.loads(LISTING.read_bytes())
    rows = {r['InternalName']: r for r in listing}
    require(len(listing) == 2 and rows.keys() == EDITIONS.keys(), 'Expected two separate installer entries')
    packages = {name: package(name, row, directory) for name, row in rows.items()}
    for name, (path, meta, digest, _) in packages.items():
        row = rows[name]
        number = meta['AssemblyVersion']
        url = f'https://github.com/{REPO}/releases/download/latest/{path.name}?v={number}&sha={digest[:12]}'
        if row.get('DownloadLinkInstall') != url:
            row['LastUpdate'] = int(time.time())
            if row['AssemblyVersion'] != number:
                row['Changelog'] = meta.get('Changelog', f'更新至 {number}。详情请查看 /corr changelog。')
        for field in ('Author', 'Name', 'AssemblyVersion', 'Description', 'Punchline', 'Tags', 'IconUrl',
                      'RepoUrl', 'DalamudApiLevel', 'ApplicableVersion'):
            row[field] = meta[field]
        row['DownloadLinkInstall'] = row['DownloadLinkUpdate'] = url
        meta['DownloadLinkInstall'] = url
        print(name, number, digest, flush=True)
    if sys.argv[1:] == ['--check']:
        return
    require(not sys.argv[1:], 'Use --check for validation only')
    publish(packages, rows, directory)
    LISTING.write_text(json.dumps(listing, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')


if __name__ == '__main__':
    with tempfile.TemporaryDirectory() as temp:
        main(Path(temp))
