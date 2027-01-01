"""Maintain one rolling release per edition and a shared main/repo.json."""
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
    'Corruption': ('main', 'latest'),
    'CorruptionCompat': ('compat', 'compat'),
}
LISTING = Path('repo.json')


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


def allowed_file(entry, name):
    normalized = entry.replace('\\', '/')
    if not normalized or normalized.startswith('/') or ':' in normalized or '..' in normalized.split('/'):
        return False
    if '/' not in normalized:
        return normalized.endswith(('.dll', '.xml', '.pdb')) or normalized in ('balance.json', name + '.json', name + '.deps.json')
    folder, _, filename = normalized.partition('/')
    return folder == 'sounds' and '/' not in filename and (filename.endswith('.wav') or filename == 'CREDITS.txt')


def package(name, row, directory):
    branch, _ = EDITIONS[name]
    ref = 'HEAD' if branch == 'main' else 'refs/remotes/origin/compat'
    commit = run('git', 'rev-parse', ref).decode().strip()
    number = run('git', 'show', f'{commit}:version.txt').decode().strip()
    require(version(number) >= version(row['AssemblyVersion']), f'{branch}: version would go backwards')
    data = run('git', 'show', f'{commit}:latest.zip')
    with zipfile.ZipFile(io.BytesIO(data)) as z:
        files = z.namelist()
        require(len(set(files)) == len(files) and z.testzip() is None, f'{branch}: damaged ZIP')
        require(all(allowed_file(f, name) for f in files),
                f'{branch}: unexpected package contents')
        require({name + '.dll', 'balance.json', 'Corruption.Core.dll'} <= set(files) and
                not any(n != name and n + '.dll' in files for n in EDITIONS), f'{branch}: wrong DLL')
        manifest = json.loads(z.read(name + '.json'))
        deps = json.loads(z.read(name + '.deps.json'))['libraries']
        require(manifest['InternalName'] == name and manifest['AssemblyVersion'] == number and
                f'{name}/{number}' in deps, f'{branch}: version or internal name mismatch')
    path = directory / name / 'latest.zip'
    path.parent.mkdir()
    path.write_bytes(data)
    return path, manifest, hashlib.sha256(data).hexdigest(), commit


def assets(release):
    return {a['name']: a for a in release['assets']}


def matches(asset, digest):
    return asset and asset['state'] == 'uploaded' and asset['digest'] == 'sha256:' + digest


def update_asset(tag, path, digest, current):
    # Upload and verify the replacement before retiring a working download.
    pending = path.with_name('pending-' + path.name)
    path.rename(pending)
    run('gh', 'release', 'upload', tag, pending, '--clobber')
    staged = assets(api('releases/tags/' + tag))[pending.name]
    require(matches(staged, digest), f'Bad upload: {pending.name}')
    if current:
        api('releases/assets/' + str(current['id']), {'name': 'previous-' + path.name})
    try:
        api('releases/assets/' + str(staged['id']), {'name': path.name})
    except Exception:
        if current and path.name not in assets(api('releases/tags/' + tag)):
            api('releases/assets/' + str(current['id']), {'name': path.name})
        raise


def notes(name, meta, commit, before):
    if name == 'Corruption':
        edition = '纯汉化版'
        description = '纯汉化版保留上游玩法，原生支持 Slappy & Grabby 与 Cummy 联动。'
    else:
        edition = '适配版'
        description = '适配版保留 Cummy 联动，支持 Slappy 的痕迹、滴落和清理同步。'
    return '\n'.join([
        description + '两版共用角色存档，请只启用一版。', '',
        f"[下载 latest.zip]({meta['DownloadLinkInstall']}) · [{edition}源码](https://github.com/{REPO}/tree/{commit}) · "
        f'[卫月订阅](https://raw.githubusercontent.com/{REPO}/main/repo.json)', '',
        '<!-- downloads-before: ' + json.dumps({name: before}) + ' -->',
    ])


def publish_edition(name, package_info, row, release):
    branch, tag = EDITIONS[name]
    path, meta, digest, commit = package_info
    require(api('git/ref/heads/' + branch)['object']['sha'] == commit, f'Stale {branch} checkout')
    title = f"{meta['Name']} {meta['AssemblyVersion']}"
    if release is None:
        before = int(row.get('DownloadCount') or 0)
        body = path.with_name('notes.md')
        body.write_text(notes(name, meta, commit, before), encoding='utf-8')
        title_file = path.with_name('title.txt')
        title_file.write_text(title, encoding='utf-8')
        run('gh', 'release', 'create', tag, path, '--target', commit, '--title', title_file.read_text(encoding='utf-8'),
            '--notes-file', body, '--latest=true' if branch == 'main' else '--latest=false')
        release = api('releases/tags/' + tag)

    require(release['tag_name'] == tag and not release['draft'] and not release['prerelease']
            and not release['immutable'], f'Unexpected release state: {tag}')
    marker = re.search(r'<!-- downloads-before: (\{.*?\}) -->', release['body'] or '')
    require(marker, f'Unrecognized release: {tag}')
    history = json.loads(marker[1])
    require(name in history and type(history[name]) is int and history[name] >= 0, f'Invalid counter for {name}')
    before = history[name]
    current = assets(release).get(path.name)
    replacing = not matches(current, digest)
    if replacing:
        if current:
            before += current['download_count']
        update_asset(tag, path, digest, current)

    verified = assets(api('releases/tags/' + tag))
    require(matches(verified.get(path.name), digest), f'Unverified: {tag}/{path.name}')
    row['DownloadCount'] = max(int(row.get('DownloadCount') or 0), before + verified[path.name]['download_count'])
    # A listing-only commit must not move either tag or change the other edition's release notes.
    source = api('git/ref/tags/' + tag)['object']['sha']
    if replacing and source != commit:
        api('git/refs/tags/' + tag, {'sha': commit, 'force': False})
        source = commit
    body = notes(name, meta, source, before)
    if release['body'].strip() != body or release['name'] != title:
        api('releases/' + str(release['id']), {'name': title, 'body': body,
                                             'make_latest': 'true' if branch == 'main' else 'false'})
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
        _, tag = EDITIONS[name]
        url = f'https://github.com/{REPO}/releases/download/{tag}/{path.name}?v={number}&sha={digest[:12]}'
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
    releases = {r['tag_name']: r for r in api('releases?per_page=100')}
    for name, (_, tag) in EDITIONS.items():
        publish_edition(name, packages[name], rows[name], releases.get(tag))
    LISTING.write_text(json.dumps(listing, indent=2, ensure_ascii=False) + '\n', encoding='utf-8')


if __name__ == '__main__':
    with tempfile.TemporaryDirectory() as temp:
        main(Path(temp))
