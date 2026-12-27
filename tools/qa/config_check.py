"""So mọi con số trong Assets/GameZombie/Config/*.asset với giá trị mặc định trong mã của cùng dự án. Không cần Unity.

  python -X utf8 -I tools/qa/config_check.py [thư mục dự án]        mặc định: dự án chứa tệp này
      --all-on         cũng báo hỏng khi một khóa của bản đầy đủ đang tắt (dùng ngay trước khi dựng player)
      --allow a,b      cho phép thêm vài chỗ lệch có chủ ý, ví dụ --allow Run.safeAmmoShare
      --list           in cả tên các trường mà asset chưa có hoặc mã đã bỏ

Asset sinh trước khi mã đổi số vẫn giữ số cũ, và Unity lấy số trong asset. Lệch ngoài các khóa bật là lỗi.
Mã thoát: 0 đạt; 1 có chỗ lệch ngoài danh sách, hoặc CFG_Match trỏ sai; 2 không so được (mã không biên dịch, thiếu thư mục).
Cần .NET SDK (đã có trên máy); tệp tạm nằm trong .tmp/qa/config-check của dự án chứa tệp này.
"""
import argparse
import fnmatch
import glob
import hashlib
import os
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
# Khóa bật: đường dẫn, giá trị được phép trong asset, và tên để đọc.
SWITCHES = [('Boss.enabled', '1', 'trùm Bầu Sô'), ('Run.enabled', '1', 'chuyến đi bốn chặng'), ('Specials.Guard.maxAlive', '1', 'Ông Gác (1 con)')] + [
    ('Cards.cards.C0%d.enabled' % n, '1', 'thẻ C0%d' % n) for n in range(2, 7)]
# Khóa của 5.4 và 5.5: chỉ đòi khi mã của dự án đã có tên đó.
LATER = [('Cards.cards.%s.enabled' % c, '1', 'thẻ ' + c) for c in ('C09', 'C10', 'C11', 'C16', 'D3', 'D4', 'D6', 'D7', 'D8')] + [('Roguelite.jobs', '1', 'nghề'), ('Run.morePairs', '1', 'tám cặp bản đồ')]
# Lớp cấu hình thuần của phần hiển thị: không kéo theo gì khác nên biên dịch cùng được.
CLIENT = ['Client/Config/HudConfig.cs', 'Client/Config/GameFeelConfig.cs', 'Client/Audio/Barks/BarkIds.cs', 'Client/Audio/Barks/BarkConfig.cs']
PROJECT = '''<Project Sdk="Microsoft.NET.Sdk"><PropertyGroup><OutputType>Exe</OutputType><TargetFramework>net8.0</TargetFramework><LangVersion>9.0</LangVersion>
<Nullable>disable</Nullable><ImplicitUsings>disable</ImplicitUsings><EnableDefaultCompileItems>false</EnableDefaultCompileItems><AssemblyName>ConfigCheck</AssemblyName>
<GenerateAssemblyInfo>false</GenerateAssemblyInfo><InvariantGlobalization>true</InvariantGlobalization><TreatWarningsAsErrors>false</TreatWarningsAsErrors><WarningLevel>0</WarningLevel><NoWarn>$(NoWarn);CS0649;CS0169;CS0414;CS0618</NoWarn></PropertyGroup>
<ItemGroup>%s</ItemGroup></Project>
'''


def environment():
    """Mọi cache của dotnet nằm trong dự án."""
    env = dict(os.environ)
    cache, temp = os.path.join(ROOT, '.cache'), os.path.join(ROOT, '.tmp', 'sys')
    for folder in (temp, os.path.join(cache, 'appdata')):
        os.makedirs(folder, exist_ok=True)
    env.update(NUGET_PACKAGES=os.path.join(cache, 'nuget'), DOTNET_CLI_HOME=os.path.join(cache, 'dotnet'), NUGET_HTTP_CACHE_PATH=os.path.join(cache, 'nuget-http'), TEMP=temp, TMP=temp,
               APPDATA=os.path.join(cache, 'appdata'), DOTNET_CLI_TELEMETRY_OPTOUT='1', DOTNET_NOLOGO='1', DOTNET_SKIP_FIRST_TIME_EXPERIENCE='1', DOTNET_GENERATE_ASPNET_CERTIFICATE='false', MSBUILDDISABLENODEREUSE='1')
    return env


def compiled(scripts, with_client):
    """Đường dẫn tới ConfigCheck.dll, hoặc các dòng lỗi biên dịch."""
    target = os.path.join(ROOT, '.tmp', 'qa', 'config-check', hashlib.sha1(scripts.lower().encode()).hexdigest()[:8])
    os.makedirs(target, exist_ok=True)
    sources = [os.path.join(scripts, 'Sim', '**', '*.cs'), os.path.join(HERE, 'config_check', '*.cs')]
    sources += [path for path in (os.path.join(scripts, *name.split('/')) for name in CLIENT) if with_client and os.path.isfile(path)]
    with open(os.path.join(target, 'ConfigCheck.csproj'), 'w', encoding='utf-8') as file:
        file.write(PROJECT % ''.join('<Compile Include="%s"/>' % s.replace('&', '&amp;') for s in sources))
    dll = os.path.join(target, 'bin', 'Release', 'net8.0', 'ConfigCheck.dll')
    if os.path.exists(dll):
        os.remove(dll)
    build = subprocess.run(['dotnet', 'build', 'ConfigCheck.csproj', '-c', 'Release', '-v', 'q', '-nologo', '-p:UseSharedCompilation=false'], cwd=target, env=environment(),
                           stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', errors='replace', timeout=600)
    if build.returncode == 0 and os.path.exists(dll):
        return dll, []
    return None, sorted({line.split(' [')[0].strip() for line in build.stdout.splitlines() if ' error ' in line}) or [build.stdout[-600:]]


def main():
    # The console of a child process has the code page of Windows, and the names of the nights are Vietnamese.
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('project', nargs='?', default=ROOT)
    parser.add_argument('--all-on', action='store_true')
    parser.add_argument('--allow', default='')
    parser.add_argument('--list', action='store_true')
    args = parser.parse_args()
    game = os.path.join(os.path.abspath(args.project), 'Assets', 'GameZombie')
    scripts, config = os.path.join(game, 'Scripts'), os.path.join(game, 'Config')
    if not glob.glob(os.path.join(scripts, 'Sim', 'Config', '*.cs')) or not glob.glob(os.path.join(config, 'CFG_*.asset')):
        print('KHÔNG SO ĐƯỢC: thiếu Scripts/Sim/Config hoặc Config/CFG_*.asset trong ' + game)
        return 2
    dll, errors = compiled(scripts, True)
    if dll is None:
        first = errors
        dll, errors = compiled(scripts, False)
        if dll is None:
            print('KHÔNG SO ĐƯỢC: mã luật chơi không biên dịch\n  ' + '\n  '.join(errors[:12]))
            return 2
        print('Bỏ qua cấu hình phần hiển thị (Hud, GameFeel, Barks), không biên dịch riêng được: ' + first[0][:200])
    run = subprocess.run(['dotnet', dll, config], env=environment(), stdout=subprocess.PIPE, stderr=subprocess.STDOUT, encoding='utf-8', errors='replace', timeout=120)
    lines = [line.split('\t') for line in run.stdout.splitlines() if line.strip()]
    found = lambda kind: [line[1:] for line in lines if line[0] == kind]
    if run.returncode or not found('same'):
        print('KHÔNG SO ĐƯỢC:\n' + run.stdout[-1500:])
        return 2

    known = {line[1] for line in lines if line[0] in ('diff', 'is') and len(line) > 1}
    SWITCHES.extend(switch for switch in LATER if switch[0] in known)
    allowed = {path: value for path, value, _ in SWITCHES}
    # Dịp nói mà asset cũ chưa có: BarkConfig.RuleOf lấy luật thiết kế trong mã, nên thiếu hàng không phải là lệch.
    speech = os.path.join(scripts, 'Client', 'Audio', 'Barks', 'BarkConfig.cs')
    falls_back = os.path.isfile(speech) and 'in Design)' in open(speech, encoding='utf-8-sig').read()
    extra = [name.strip() for name in args.allow.split(',') if name.strip()]
    differs, wrong = {path: (code, asset, file) for path, code, asset, file in found('diff')}, []
    for path, (code, asset, file) in differs.items():
        if falls_back and (path.startswith('Barks.rules.') and asset == '-' or path == 'Barks.rules.Count' and int(asset) < int(code)):
            continue
        if allowed.get(path) == asset or any(path == name or fnmatch.fnmatch(path, name) for name in extra):
            continue
        wrong.append('%s: mã %s, asset %s (%s.asset)' % (path, code, asset, file))
    broken = [line[0] for line in found('broken')]
    total = sum(int(line[2]) for line in found('same'))
    print('%s\nĐã so %d con số trong %d asset với mã; bỏ qua %s.' % (game, total, len(found('same')), ', '.join(line[0] for line in found('skip')) or 'không gì cả'))
    # Khóa đã bật trong mã thì asset không lệch: chỉ đọc giá trị cuối cùng.
    off = [name for path, value, name in SWITCHES if path not in differs and not default_is(found, path, value, lines)]
    on = [name for path, value, name in SWITCHES if name not in off]
    print('Khóa BẬT: %s\nKhóa TẮT: %s' % (', '.join(on) or 'không có', ', '.join(off) or 'không có'))
    old, new = found('old'), found('new')
    if new:
        print('%d trường mã có mà asset chưa có, sẽ lấy số trong mã: %s' % (len(new), ', '.join('%s.%s' % tuple(n) for n in (new if args.list else new[:6])) + ('' if args.list or len(new) <= 6 else ', ...')))
        print('  asset sinh trước khi mã đổi: %s' % ', '.join(sorted({n[0].split('.')[0] for n in new})))
    if old:
        print('%d trường asset có mà mã đã bỏ, không ai đọc: %s' % (len(old), ', '.join('%s.%s' % tuple(n) for n in (old if args.list else old[:6])) + ('' if args.list or len(old) <= 6 else ', ...')))
    for line in broken:
        print('  HỎNG  ' + line)
    for line in wrong:
        print('  LỆCH  ' + line)
    if args.all_on and off:
        print('  TẮT   ' + ', '.join(off))
    bad = len(broken) + len(wrong) + (len(off) if args.all_on else 0)
    print('KHÔNG ĐẠT: %d chỗ' % bad if bad else 'ĐẠT')
    return 1 if bad else 0


def default_is(found, path, value, lines):
    """Giá trị của một khóa khi mã và asset giống nhau."""
    return any(line[0] == 'is' and line[1] == path and line[2] == value for line in lines)


if __name__ == '__main__':
    sys.exit(main())
