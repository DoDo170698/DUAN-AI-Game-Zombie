"""QA runs on a copy of the Windows build. The copy gets one extra test assembly; every assembly of the game stays as built.

  python -I tools/qa/qa.py prepare <build-folder> <copy>     copy a build to .tmp/qa/<copy>, compile tools/qa/agent into it
  python -I tools/qa/qa.py agent <copy>                      only compile the agent again
  python -I tools/qa/qa.py agent <copy> Assets/GameZombie/Tests/PlayMode     the same with the PlayMode tests in it, which then run inside the player:
                        suite <copy> tests --extra "-gz-language vi -qa-test GateWalk|RunFlow"
  python -I tools/qa/qa.py rules-of-today <copy> <new copy> [folder of a patch]  the same build with GameZombie.Sim compiled from Assets/, to measure rules before the next build
  python -I tools/qa/qa.py code-of-today <copy> <new copy> [folder of a patch]   the same with Host and Client too: tries the interface before the next build
  python -I tools/qa/qa.py twin <copy> <new copy>            the same build in a folder of another name, for example with spaces and accents
  python -I tools/qa/qa.py suite <copy> [a,b,c]              many checks in one start of the game: see SUITE
  python -I tools/qa/qa.py player <copy>                     started without any switch, as a player does (AC-02, AC-03, AC-15)
  python -I tools/qa/qa.py walk <copy> [--weapon rifle]      keyboard and mouse play the whole level (AC-03, AC-14, AC-31)
  python -I tools/qa/qa.py tour <copy>                       the game's own tour of every screen
  python -I tools/qa/qa.py film <copy>                       twenty seconds of a film (-gz-film): the match goes on by 1/60 s per picture, sound and journal too
  python -I tools/qa/qa.py bots <copy> --seeds 1-12          whole matches of six bots in one start, no window (AC-14, AC-17 to AC-20, AC-32)
                        [--variants file]                    the same seeds with other config values, for balance only
  python -I tools/qa/qa.py soak <copy> --seeds 1-3           five minutes in real time, one process per seed (AC-27)
  python -I tools/qa/qa.py memory <copy>                     thirty minutes in real time (AC-28)
  python -I tools/qa/qa.py together <file>                   several of these at the same time, one line each: output | arguments
  python -I tools/qa/qa.py perf <copy>                       one run of each view of AC-29, for reference; the gate is tools/perf-gate.py
  python -I tools/qa/qa.py rainroad <copy> [2|3]             a stage in the rain as the game starts it itself (-gz-road mua), three pictures, how bright they are
  python -I tools/qa/qa.py quiet <copy>                      ONE command, at most 35 minutes, for a machine with nothing else to do: AC-29 with three runs of each view, the same
                                                             views once in the tier Ultra, a full street dry and in the rain in both tiers, long pictures of the
                                                             first minute (cold and warm), AC-25 within 0.2 s, H-17, S-12
  python -I tools/qa/qa.py hitches <copy> [cold|warm]        only the long pictures of the first minute
  python -I tools/qa/qa.py net6 <copy> [50,2] [6]            one host and five guests at once over UDP on this machine: KB/s, packets, how far the pictures are apart;
                                                             50,2 = 50 ms one way and 2 % lost; --talk synth:-20 = everybody speaks all the time
  python -I tools/qa/qa.py voice <copy> [older copy]         two people in a room who hear each other: the switch, the microphone, distance, radio, muting, delay, and packets
                                                             that nobody honest sends (VC-02 to VC-04, VC-06, VC-08); somebody with the older copy is told why he does not get in
  python -I tools/qa/qa.py lamp <copy>                       L-32: how far the light on the gun is behind after a turn, and the grid it left in the picture (after rainroad)
  python -I tools/qa/qa.py config <copy>                     build 5: what this build is switched to and which numbers are not those of the code
  python -I tools/qa/qa.py trip <copy>                       build 5: a run of four stages from the menu with the keys, closed, started again and continued (CT-02)
  python -I tools/qa/qa.py trips <copy> --seeds 1-30         build 5: whole runs of six bots in the real scenes, no window (CT-03)
  python -I tools/qa/qa.py auto <copy> --seeds 2,9           build 5: whole runs as the game plays them itself (-gz-run), by its own clock and without the agent
  python -I tools/qa/qa.py trip2 <copy>                      build 5: a run in a room of two games on this machine: waiting for each other, the next stage for the guest, the host leaves
  python -I tools/qa/qa.py nights <copy> [upgrade,nights,daily,profile]  build 5.1: three kinds of night, the run of the day and the profile on the disk,
                                                             in eleven starts without any switch (RP-01, 04, 06 to 13, 15)
  python -I tools/qa/qa.py idle2 <copy>                      build 5.1: a room of two games: somebody comes late into a hard night, leaves the keyboard, a bot plays for him,
                                                             and he is sent away in the end (RP-05, RP-14, AFK)
  python -I tools/qa/qa.py host2 <copy>                      version 0.7: a room of two games outlives its host: he leaves the lobby, the next one leaves the match, and in the end
                                                             the whole program of the host stands still. Only on this machine; nothing goes to the Internet
  python -I tools/qa/qa.py code2 <copy>                      version 0.7: a room that is found by its code, over the REAL STUN and ntfy.sh (about fifteen short messages): a wrong code,
                                                             the right one, a host who hangs, the same code with the next host, the old one follows him there. Windows may ask
                                                             whether the game may use the network; whatever is answered, both games are on this machine
  python -I tools/qa/qa.py mean2 <copy>                      build 5.3: the same with a guest whose game was changed: the last command number there is, and packets full of noise
  python -I tools/qa/qa.py hordecalls <copy>                 PF-02: draw calls of the horde with all three kinds of special zombies
  python -I tools/qa/qa.py balance <copy> file.jsonl ...     finished matches against 04-game-design.md 11.2
  python -I tools/qa/qa.py assets                            every file in Assets/ against the ledger (AC-36)
  python -I tools/qa/qa.py sheet <copy> <run> [part of name] the pictures of a run on few sheets
  python -I tools/qa/qa.py compare <copy>/<run> <copy>/<run> [part]        the same views in two builds side by side, with brightness and colour
  python -I tools/qa/qa.py same <copy>/<run> <copy>/<run>    whether six bots played the same matches in two builds, seed by seed (RT-01)

Results: .tmp/qa/out/<copy>/<run>.json, .log, .jsonl and a folder of pictures. Exit code 0 = everything passed.
"""
import argparse
import collections
import contextlib
import ctypes
import glob
import hashlib
import importlib.util
import json
import os
import re
import secrets
import shlex
import shutil
import socket
import statistics
import struct
import subprocess
import sys
import threading
import time

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
QA = os.path.join(ROOT, '.tmp', 'qa')
AGENT = os.path.join(ROOT, 'tools', 'qa', 'agent')
# The Editor of this machine: the same three places as tools/_env.cmd.
UNITY = next((data for data in (os.path.join(os.path.dirname(exe), 'Data') for exe in (
    os.environ.get('UNITY_EXE', ''), r'D:\PNN-Unity\6000.6.6f1\Editor\Unity.exe',
    os.path.join(os.environ.get('ProgramFiles', ''), r'Unity\Hub\Editor\6000.6.6f1\Editor\Unity.exe'))) if os.path.isabs(data) and os.path.isdir(data)), '')
# InternalsVisibleTo of the game names this assembly; the build does not contain it.
AGENT_DLL = 'GameZombie.Tests.PlayMode.dll'
GAME_DLLS = ('GameZombie.Sim.dll', 'GameZombie.Host.dll', 'GameZombie.Net.dll', 'GameZombie.Client.dll')

# Order matters a little: the first match must be the one of the menu (AC-02).
SUITE = 'replay,ends,controls,revive,idle,toggles,hud,screens,credits,options,areas,fuzz'
LOG_TROUBLE = re.compile(r'exception|\berror\b|assert|crash|out of memory|could not|couldn.t|failed|missing|not supported|doesn.t have|unable to|invalid', re.I)
# Not trouble: our own lines, stack frames, the Direct3D debug layer that players do not have, effects that the build leaves out on purpose.
LOG_KNOWN = re.compile(r'^(UI tour|QA pass|QA FAIL)|UnityEngine\.Debug|D3D12 device|Failed to load .*winpix|"errors"|errorMessages|pressesWithoutFocus|'
                       r'info queue interface|stripped from the build|Crash Reporter|CrashHandler|crash.?dump', re.I)


def out_folder(copy):
    path = os.path.join(QA, 'out', copy)
    os.makedirs(path, exist_ok=True)
    return path


def sha(path):
    with open(path, 'rb') as file:
        return hashlib.sha256(file.read()).hexdigest()


def data_folder(copy):
    return os.path.join(QA, copy, 'DeadWayOut_Data')


# Copy, compile, inject ---------------------------------------------------------------------------

def link_or_copy(source, target):
    """The big files of a build are never changed here, so the copy shares them with it. After the next build into that folder it needs a new copy."""
    if os.path.getsize(source) < 8 << 20 or source.endswith('.dll'):
        return shutil.copy2(source, target)
    os.link(source, target)
    return target


def prepare(source, copy):
    source = os.path.abspath(source)
    target = os.path.join(QA, copy)
    if os.path.abspath(source) != os.path.abspath(target):
        if not os.path.exists(os.path.join(source, 'DeadWayOut.exe')):
            sys.exit('No DeadWayOut.exe in ' + source)
        shutil.rmtree(target, ignore_errors=True)
        shutil.copytree(source, target, ignore=shutil.ignore_patterns('*_BackUpThisFolder*', '*_BurstDebugInformation*', 'settings.json', 'profile.json', 'run.json', 'Anh'), copy_function=link_or_copy)
        with open(os.path.join(target, 'qa-source.json'), 'w', encoding='utf-8') as file:
            json.dump({'source': source, 'copied': time.strftime('%Y-%m-%d %H:%M:%S'),
                       'dlls': {name: sha(os.path.join(source, 'DeadWayOut_Data', 'Managed', name)) for name in GAME_DLLS if os.path.exists(os.path.join(source, 'DeadWayOut_Data', 'Managed', name))}}, file, indent=1)
    compile_agent(copy)
    inject(copy)
    for name in GAME_DLLS:
        same = not os.path.exists(os.path.join(source, 'DeadWayOut_Data', 'Managed', name)) or \
            sha(os.path.join(source, 'DeadWayOut_Data', 'Managed', name)) == sha(os.path.join(data_folder(copy), 'Managed', name))
        print(name, 'unchanged' if same else 'DIFFERS from the source')


def compiler():
    """The C# compiler. One that is installed with the system comes first: Unity's own lies on the disk everybody waits for while light is baked."""
    for home in (os.path.join(os.environ.get('ProgramFiles', ''), 'dotnet'), os.path.join(UNITY, 'DotNetSdk')):
        found = sorted(glob.glob(os.path.join(home, 'sdk', '*', 'Roslyn', 'bincore', 'csc.dll')), key=lambda path: [int(n) for n in re.findall(r'\d+', path.split(os.sep + 'sdk' + os.sep)[1].split(os.sep)[0])])
        if found and os.path.exists(os.path.join(home, 'dotnet.exe')) and int(re.findall(r'\d+', found[-1].split(os.sep + 'sdk' + os.sep)[1])[0]) >= 8:
            return os.path.join(home, 'dotnet.exe'), found[-1]
    sys.exit('No C# compiler found')


def compile_into(copy, dll, folder, options=()):
    """Every source below a folder becomes one assembly of the copy."""
    managed = os.path.join(data_folder(copy), 'Managed')
    dotnet, csc = compiler()
    response = os.path.join(QA, dll[:-4] + '-' + copy + '.rsp')
    target = os.path.join(managed, dll)
    # Never written in place: the file may be a hard link into another build.
    fresh_target = os.path.join(QA, 'obj', copy, dll)
    os.makedirs(os.path.dirname(fresh_target), exist_ok=True)
    lines = ['-nologo', '-target:library', '-langversion:9.0', '-nostdlib+', '-unsafe-', '-optimize+', '-debug-', '-deterministic+',
             '-nowarn:0618,1701,1702,0436,0649,0169', '"-out:' + fresh_target + '"'] + list(options)
    lines += ['"-r:' + os.path.join(managed, name) + '"' for name in sorted(os.listdir(managed)) if name.endswith('.dll') and name not in (AGENT_DLL, dll)]
    lines += ['"' + os.path.join(root, name) + '"' for root, _, names in sorted(os.walk(folder)) for name in sorted(names) if name.endswith('.cs')]
    with open(response, 'w', encoding='utf-8') as file:
        file.write('\n'.join(lines))
    result = subprocess.run([dotnet, csc, '-noconfig', '@' + response], capture_output=True, text=True, encoding='utf-8', errors='replace', env=environment())
    if result.returncode != 0:
        sys.exit(result.stdout + result.stderr)
    os.replace(fresh_target, target)


def compile_agent(copy, tests=None):
    """With a folder of PlayMode tests they become part of the agent, which runs them inside the player (scenario "tests")."""
    # Builds from before the roguelite slice know none of its types, and those before the runs neither boss nor guard nor stages.
    with open(os.path.join(data_folder(copy), 'Managed', 'GameZombie.Sim.dll'), 'rb') as file:
        names = file.read()
    options = ['-define:' + define for define, name in (('QA_ROGUE', b'CardOffers'), ('QA_RUN', b'BossSystem'), ('QA_NEXT', b'RunVariant'), ('QA_BEHIND', b'leftBehindWave'), ('QA_CABLE', b'CableAbility'), ('QA_CARDS24', b'LampSystem'), ('QA_JOBS', b'JobCards'), ('QA_WORDS', b'QuickWords'), ('QA_PAIRS', b'RunPairs')) if name in names]
    # Voices between the people of a room came after 5.1, codes for a room and the next host with 0.7. They live in another assembly.
    with open(os.path.join(data_folder(copy), 'Managed', 'GameZombie.Net.dll'), 'rb') as file:
        names = file.read()
    options += ['-define:' + define for define, name in (('QA_VOICE', b'VoicePacket'), ('QA_ONLINE', b'\0Succession\0')) if name in names]
    # Version 5.3: keys of one's own with a gamepad, and a second language.
    with open(os.path.join(data_folder(copy), 'Managed', 'GameZombie.Client.dll'), 'rb') as file:
        names = file.read()
    options += ['-define:' + define for define, name in (('QA_KEYS', b'\0KeyMap\0'), ('QA_LANG', b'\0GameLanguage\0'), ('QA_POSES', b'\0FallSinkOther\0'), ('QA_BUS', b'\0RescueBusTrack\0'), ('QA_FLINCH', b'\0ZombieFlinch\0'), ('QA_MOMENTS', b'\0MomentLog\0'), ('QA_CAPTIONS', b'SoundCaptionPanel'), ('QA_SIGHTCLICK', b'\0SightLatch\0')) if name in names]
    if tests:
        managed = os.path.join(data_folder(copy), 'Managed')
        nunit = glob.glob(os.path.join(ROOT, 'Library', 'PackageCache', 'com.unity.ext.nunit@*', 'net4*', '*', 'nunit.framework.dll'))
        for path in nunit[:1] + [os.path.join(ROOT, 'Library', 'ScriptAssemblies', 'UnityEngine.TestRunner.dll')]:
            shutil.copy2(path, managed)
        options += ['-define:QA_TESTS'] + ['"' + os.path.join(root, name) + '"' for root, _, names in os.walk(os.path.abspath(tests)) for name in names if name.endswith('.cs')]
    compile_into(copy, AGENT_DLL, AGENT, options)
    print('agent compiled against', copy + ', checks for:', ' '.join(o[len('-define:QA_'):] for o in options if o.startswith('-define:QA_')) or 'build 4')


def linked(source, copy, patch=None, parts=('Sim',)):
    """A second copy without using the disk: hard links, and own files for what differs. Its rules come from the sources of today,
    and from the files of a patch that is not merged yet. With Client the picture and the interface are new as well; that works only
    while no class stored in scenes and assets has changed its serialized fields. Without parts it is the same build elsewhere."""
    source, target = os.path.join(QA, source), os.path.join(QA, copy)
    shutil.rmtree(target, ignore_errors=True)
    own = {'ScriptingAssemblies.json', 'RuntimeInitializeOnLoads.json', AGENT_DLL, 'qa-source.json'} | set(GAME_DLLS)
    for root, _, names in os.walk(source):
        folder = os.path.join(target, os.path.relpath(root, source))
        os.makedirs(folder, exist_ok=True)
        for name in names:
            if name == 'settings.json':
                continue
            (shutil.copy2 if name in own else os.link)(os.path.join(root, name), os.path.join(folder, name))
    if not parts:
        print(copy, 'is', os.path.basename(source), 'once more')
        return
    newest, laid, compiled = 0, [], []
    for part in parts:
        folder = os.path.join(QA, 'src', copy, part)
        shutil.rmtree(folder, ignore_errors=True)
        shutil.copytree(os.path.join(ROOT, 'Assets', 'GameZombie', 'Scripts', part), folder)
        # A patch is laid out as Assets/GameZombie/Scripts is; a folder without these parts belongs to Sim.
        laid_out = bool(patch) and any(os.path.isdir(os.path.join(patch, name)) for name in ('Sim', 'Host', 'Net', 'Client'))
        over = os.path.join(patch, part) if laid_out else patch if part == 'Sim' else None
        for root, _, names in os.walk(over or os.devnull):
            for name in names:
                if name.endswith('.cs'):
                    path = os.path.relpath(os.path.join(root, name), over)
                    os.makedirs(os.path.dirname(os.path.join(folder, path)), exist_ok=True)
                    shutil.copy2(os.path.join(root, name), os.path.join(folder, path))
                    laid.append(part + '/' + path)
        dll = 'GameZombie.' + part + '.dll'
        compile_into(copy, dll, folder, ['-define:UNITY_STANDALONE_WIN;UNITY_STANDALONE;ENABLE_MONO;ENABLE_INPUT_SYSTEM;UNITY_6000_6_OR_NEWER'])
        compiled.append(dll)
        newest = max([newest] + [os.path.getmtime(os.path.join(root, name)) for root, _, names in os.walk(folder) for name in names if name.endswith('.cs')])
    with open(os.path.join(target, 'qa-source.json'), 'w', encoding='utf-8') as file:
        json.dump({'source': source, 'compiled by QA from Assets/GameZombie/Scripts': compiled, 'patched': laid, 'newestSource': time.strftime('%Y-%m-%d %H:%M:%S', time.localtime(newest)),
                   'copied': time.strftime('%Y-%m-%d %H:%M:%S')}, file, indent=1)
    print(copy, 'has new', ', '.join(compiled) + '; patched files:', ', '.join(laid) or 'none')
    compile_agent(copy)
    inject(copy)


def inject(copy):
    lists = os.path.join(data_folder(copy), 'ScriptingAssemblies.json')
    with open(lists, encoding='utf-8') as file:
        assemblies = json.load(file)
    if AGENT_DLL not in assemblies['names']:
        assemblies['names'].append(AGENT_DLL)
        assemblies['types'].append(16)
        with open(lists, 'w', encoding='utf-8') as file:
            json.dump(assemblies, file, separators=(',', ':'))
    starts = os.path.join(data_folder(copy), 'RuntimeInitializeOnLoads.json')
    with open(starts, encoding='utf-8') as file:
        loads = json.load(file)
    if not any(item['className'] == 'QaBoot' for item in loads['root']):
        loads['root'].append({'assemblyName': AGENT_DLL[:-4], 'nameSpace': 'GameZombie.Qa', 'className': 'QaBoot', 'methodName': 'Start', 'loadTypes': 0, 'isUnityClass': False})
        with open(starts, 'w', encoding='utf-8') as file:
            json.dump(loads, file, separators=(',', ':'))


# Running -----------------------------------------------------------------------------------------

def environment():
    env = dict(os.environ)
    temp = os.path.join(ROOT, '.tmp', 'sys')
    os.makedirs(temp, exist_ok=True)
    env['TEMP'] = env['TMP'] = temp
    env['DOTNET_CLI_HOME'] = temp
    env['DOTNET_CLI_TELEMETRY_OPTOUT'] = '1'
    return env


class MemoryCounters(ctypes.Structure):
    _fields_ = [('cb', ctypes.c_uint32), ('PageFaultCount', ctypes.c_uint32)] + [(name, ctypes.c_size_t) for name in (
        'PeakWorkingSetSize', 'WorkingSetSize', 'QuotaPeakPagedPoolUsage', 'QuotaPagedPoolUsage', 'QuotaPeakNonPagedPoolUsage', 'QuotaNonPagedPoolUsage',
        'PagefileUsage', 'PeakPagefileUsage', 'PrivateUsage')]


class Sockets(threading.Thread):
    """Which connections a process has, read from the tables of Windows five times a second. A match played alone needs none."""

    STATES = {1: 'closed', 2: 'listening', 3: 'calling', 4: 'called', 5: 'open', 6: 'closing', 7: 'closing', 8: 'closing', 9: 'closing', 10: 'closing', 11: 'closed', 12: 'closed'}
    # Address family, size of a row, offsets of the state, own address, own port, other address, other port, process.
    TCP = ((2, 24, 0, 4, 8, 12, 16, 20), (23, 56, 48, 0, 20, 24, 44, 52))
    UDP = ((2, 12, None, 0, 4, None, None, 8), (23, 28, None, 0, 20, None, None, 24))

    def __init__(self, process):
        super().__init__(daemon=True)
        self.process, self.began, self.looks, self.seen = process, time.time(), 0, {}

    @staticmethod
    def rows(protocol):
        api = ctypes.WinDLL('iphlpapi')
        call, kind = (api.GetExtendedTcpTable, 5) if protocol == 'TCP' else (api.GetExtendedUdpTable, 1)
        for family, size, state, near, near_port, far, far_port, owner in getattr(Sockets, protocol):
            length = ctypes.c_uint32(65536)
            for _ in range(4):
                table = ctypes.create_string_buffer(length.value)
                if call(table, ctypes.byref(length), False, family, kind, 0) == 0:
                    break
            else:
                continue
            count, first = struct.unpack_from('<I', table.raw, 0)[0], 4
            number = lambda at: struct.unpack_from('<I', table.raw, at)[0]
            port = lambda at: socket.ntohs(number(at) & 0xFFFF)
            address = lambda at: socket.inet_ntop(socket.AF_INET if family == 2 else socket.AF_INET6, table.raw[at:at + (4 if family == 2 else 16)])
            for at in range(first, first + count * size, size):
                yield number(at + owner), (protocol, None if state is None else Sockets.STATES.get(number(at + state), '?'), '%s:%d' % (address(at + near), port(at + near_port)),
                                           None if far is None else '%s:%d' % (address(at + far), port(at + far_port)))

    def run(self):
        while self.process.poll() is None:
            self.looks += 1
            for protocol in ('TCP', 'UDP'):
                for owner, row in self.rows(protocol):
                    if owner == self.process.pid:
                        self.seen.setdefault(row, round(time.time() - self.began, 1))
            time.sleep(0.2)

    def outside(self, online=False):
        """Connections with another machine. Nothing in the game uses TCP but a room with a code, which has its letters passed on over HTTPS."""
        return [row for row in self.seen if row[0] == 'TCP' and row[3] and not row[3].startswith(('0.0.0.0', '127.', ':::', '::1:', '::ffff:127.')) and not (online and row[3].endswith(':443'))]


class Run:
    def __init__(self, copy, name, args, limit, size=(1920, 1080), headless=False, report=None):
        folder = out_folder(copy)
        self.name, self.limit = name, limit
        self.log = os.path.join(folder, name + '.log')
        self.report = report or os.path.join(folder, name + '.json')
        self.shots = os.path.join(folder, name)
        for path in (self.log, self.report):
            if os.path.exists(path):
                os.remove(path)
        command = [os.path.join(QA, copy, 'DeadWayOut.exe'), '-logFile', self.log] + args
        # Without a graphics device the zombie renderer throws in every frame, so a run without a window still gets one.
        if headless:
            command += ['-batchmode']
        elif size:
            command += ['-screen-fullscreen', '0', '-screen-width', str(size[0]), '-screen-height', str(size[1])]
        else:
            # Unity remembers the window of the last start in the registry, and ours are windows. This is how tools/play.cmd starts.
            command += ['-monitor', '1', '-screen-fullscreen', '1', '-screen-width', '1920', '-screen-height', '1080']
        window = subprocess.STARTUPINFO()
        window.dwFlags |= subprocess.STARTF_USESHOWWINDOW
        window.wShowWindow = 4  # shown, but not in front of what the user is doing
        self.started = time.time()
        self.process = subprocess.Popen(command, env=environment(), startupinfo=window, cwd=os.path.join(QA, copy))
        self.code = None
        self.alone = not any(a in ('-gz-host', '-gz-join', '-gz-lan', '-gz-net-bench', '-qa-code') for a in args)
        # Only a room with a code may talk to a server, and only to pass letters on.
        self.online = any(a in ('-gz-online', '-qa-code') for a in args)
        self.sockets = Sockets(self.process)
        self.sockets.start()

    def sample(self):
        """What the process has claimed. Windows moves the working set to the disk when memory is short, but not this number."""
        counters = MemoryCounters()
        counters.cb = ctypes.sizeof(counters)
        if ctypes.WinDLL('psapi').GetProcessMemoryInfo(ctypes.c_void_p(int(self.process._handle)), ctypes.byref(counters), counters.cb):
            self.memory.append((time.time() - self.started, counters.PrivateUsage / 1048576, counters.WorkingSetSize / 1048576))

    def wait(self):
        self.code, self.memory = None, []
        while self.code is None:
            self.sample()
            left = self.limit - (time.time() - self.started)
            try:
                self.code = self.process.wait(max(0.5, min(10, left)))
            except subprocess.TimeoutExpired:
                if left <= 0:
                    self.process.kill()
                    self.process.wait()
                    self.code = 'killed after %d s' % self.limit
        self.seconds = time.time() - self.started
        return self

    def result(self):
        if not os.path.exists(self.report):
            return None
        with open(self.report, encoding='utf-8') as file:
            text = file.read()
        try:
            return json.loads(text)
        except ValueError:
            # A pair of numbers that the agent wrote as C# shows it, "(1920, 1080)". The file is put right for the other readers.
            text = re.sub(r'(": )(\([-\d., ]+\))', r'\1"\2"', text)
            data = json.loads(text)
            with open(self.report, 'w', encoding='utf-8') as file:
                file.write(text)
            return data

    def trouble(self):
        """Suspicious lines of the player log, each once."""
        found = collections.Counter()
        if os.path.exists(self.log):
            with open(self.log, encoding='utf-8', errors='replace') as file:
                for line in file:
                    line = line.strip()
                    if LOG_TROUBLE.search(line) and not LOG_KNOWN.search(line) and not line.startswith(('"', '{', '}')):
                        found[line[:300]] += 1
        return found


def show(run):
    """Prints a run and says whether it passed."""
    data = run.result()
    good = run.code == 0 and data is not None
    print('== %s: exit %s after %.0f s' % (run.name, run.code, run.seconds))
    if data is None:
        print('   no report; end of the log:')
        if os.path.exists(run.log):
            with open(run.log, encoding='utf-8', errors='replace') as file:
                print('   ' + '   '.join(file.readlines()[-15:]))
        return False
    if 'errors' in data:
        print('   errors in the log of the game: %s' % data['errors'])
        for message in data.get('errorMessages', [])[:5]:
            print('   !', message.strip().replace('\n', ' | ')[:400])
    good &= show_checks(data)
    good &= show_sockets(run)
    for line, count in run.trouble().most_common(12):
        print('   log %dx: %s' % (count, line))
    return good


def show_sockets(run):
    """AC-35 and the promise of the guide: whoever plays alone needs no network, and nothing goes to anybody else."""
    run.sockets.join(2)
    seen, outside = run.sockets.seen, run.sockets.outside(run.online)
    with open(run.log[:-4] + '.sockets.json', 'w', encoding='utf-8') as file:
        json.dump({'alone': run.alone, 'looks': run.sockets.looks, 'seen': [list(row) + [at] for row, at in seen.items()], 'outside': outside}, file, ensure_ascii=False)
    text = '; '.join('%s %s %s%s from second %s' % (row[0], row[1] or '', row[2], ' -> ' + row[3] if row[3] else '', at) for row, at in list(seen.items())[:8])
    print('   sockets, looked at %d times: %s' % (run.sockets.looks, text or 'none'))
    if outside:
        print('   FAIL [network] a connection with another machine: %s' % outside[:5])
    return not outside


def show_checks(data):
    if 'checks' not in data:
        return True
    for name, part in data['scenarios'].items():
        print('   %-9s %3s passed, %2s failed, %s errors, %.0f s%s' % (name, part.get('passed', '-'), part.get('failed', '-'), part.get('errors', '-'), part.get('seconds', 0), '' if part.get('completed') else ', NOT COMPLETED'))
    for check in data['checks']:
        if not check['ok']:
            print('   FAIL [%s] %s: %s | %s' % (check['ac'], check['scenario'], check['what'], json.dumps(check['evidence'], ensure_ascii=False)[:900]))
    return data['failed'] == 0


def fresh(path):
    if os.path.exists(path):
        os.remove(path)
    return path


def agent_run(copy, scenarios, name, limit, extra=(), size=(1920, 1080), headless=False, flags=('-gz-uitour',)):
    """One start of the game that runs all given scenarios."""
    folder = out_folder(copy)
    args = ['-qa', scenarios, '-qa-out', os.path.join(folder, name + '.json')] + list(flags)
    if not headless:
        args += ['-qa-shots', os.path.join(folder, name)]
    if flags and 'bots' not in scenarios.split(','):
        args += ['-gz-log', fresh(os.path.join(folder, name + '.jsonl'))]
    return Run(copy, name, args + list(extra), limit, size, headless)


def monitored(copy, name, args, limit, size=(1920, 1080), headless=False):
    """The game plays by itself; the agent only watches and writes <name>-monitor.json."""
    folder = out_folder(copy)
    fresh(os.path.join(folder, name + '-monitor.json'))
    args = args + ['-gz-report', os.path.join(folder, name + '.json'), '-gz-log', fresh(os.path.join(folder, name + '.jsonl')), '-qa', 'monitor', '-qa-out', os.path.join(folder, name + '-monitor.json')]
    return Run(copy, name, args, limit, size, headless)


def show_monitor(copy, name):
    path = os.path.join(out_folder(copy), name + '-monitor.json')
    if not os.path.exists(path):
        print('   no report of the monitor')
        return False
    with open(path, encoding='utf-8') as file:
        data = json.load(file)
    show_matches(data['scenarios']['monitor'].get('matches') or [])
    return show_checks(data)


def show_matches(matches):
    for m in matches:
        print('   seed %-20s %-4s %-9s %4.0f s, kills %3d, spawns %3d, alive max %3d, bot max %4.1f m, beyond leash %4.1f s, chaser still %4.1f s, warps %d, hit %2.0f %%, cycles %d%s' % (
            m['seed'], m['result'], m['reason'], m['seconds'], m['kills'], m['spawned'], m['maxAlive'], m['longestBotDistance'], m['longestBotBeyondLeashSeconds'],
            m['longestChaserStillSeconds'], m['botWarps'], m['botShotsHitPercent'], m['peakCycles'],
            '' if m['botInLineOfFirePercent'] < 0 else ', bot in the line of fire %.0f %%, player has %.0f %% of the kills' % (m['botInLineOfFirePercent'], m['killsOfPlayerPercent'])))
    print('   spawns looked at: %d (AC-17 wants at least 1000)' % sum(m['spawned'] for m in matches))


# Judging -----------------------------------------------------------------------------------------

def read_journal(path):
    """Events of a -gz-log file, split into matches."""
    matches = []
    with open(path, encoding='utf-8') as file:
        for line in file:
            if not line.endswith('\n'):
                break  # still being written
            event = json.loads(line)
            if event['event'] == 'matchStart' or not matches:
                matches.append([])
            matches[-1].append(event)
    return matches


NAMES = ['Tâm', 'Hạnh', 'Khoa', 'Bảy', 'Linh', 'Vinh']


def judge_replay(copy, name):
    """AC-26: the results screen against the log, both read as text."""
    folder = out_folder(copy)
    with open(os.path.join(folder, name + '.json'), encoding='utf-8') as file:
        rounds = json.load(file)['scenarios']['replay'].get('rounds', [])
    by_seed = {events[0]['seed']: events for events in read_journal(os.path.join(folder, name + '.jsonl'))}
    good = len(rounds) >= 6
    for index, seen in enumerate(rounds):
        events = by_seed.get(seen['seed'], [])
        texts = seen.get('screen')
        if not texts or not any(e['event'] == 'matchEnded' for e in events):
            print('   AC-26 round %d: no results screen or no match in the log' % index)
            good = False
            continue
        end = [e for e in events if e['event'] == 'matchEnded'][-1]
        wrong = []
        title = {'Won': 'ĐÃ THOÁT!', 'TeamDown': 'CẢ ĐỘI ĐÃ NGÃ XUỐNG', 'ZoneEmpty': 'XE ĐÃ ĐI MÀ KHÔNG CÓ AI'}[end['result'] if end['result'] == 'Won' else end['reason']]
        if texts[0] != title:
            wrong.append('title %r, log says %r' % (texts[0], title))
        kills = collections.Counter(e['by'] for e in events if e['event'] == 'zombieKilled')
        total = sum(kills.values())
        subtitle = '%d/6 người lên xe' % end['escaped'] if end['result'] == 'Won' else 'Zombie đã hạ: %d' % total
        if texts[1] != subtitle:
            wrong.append('subtitle %r, log says %r' % (texts[1], subtitle))
        dead = {e['survivor'] for e in events if e['event'] == 'survivorDied'}
        for who, label in enumerate(NAMES):
            at = next((i for i, text in enumerate(texts) if text in (label, label + ' (bạn)')), None)
            if at is None:
                wrong.append('no row for ' + label)
                continue
            expected = [str(kills[who]), str(sum(e['event'] == 'survivorDowned' and e['survivor'] == who for e in events)),
                        str(sum(e['event'] == 'reviveFinished' and e['by'] == who for e in events))]
            # Since the roguelite slice a title stands below the name, and a dash instead of cards nobody has.
            at = next((i for i in range(at + 1, at + 4) if all(text.isdigit() for text in texts[i:i + 3])), at + 1)
            if texts[at:at + 3] != expected:
                wrong.append('%s shows %s, log says %s' % (label, texts[at:at + 3], expected))
            fate = texts[at + 3]
            if who in dead and fate != 'Đã chết':
                wrong.append('%s died in the log, screen says %s' % (label, fate))
        seconds = int(end['t'])
        clock = 'Thời gian %d:%02d' % (seconds // 60, seconds % 60)
        if clock not in texts:
            wrong.append('no %r on the screen' % clock)
        if 'Mã trận %d' % end['seed'] not in texts:
            wrong.append('no seed on the screen')
        print('   AC-26 round %d: %s %s, %d kills: %s' % (index, end['result'], clock, total, 'matches the log' if not wrong else '; '.join(wrong)))
        good &= not wrong
    return good


def spread(values, digits=0):
    values = [v for v in values if v is not None]
    if not values:
        return '-'
    return '%.*f (%.*f to %.*f)' % (digits, statistics.mean(values), digits, min(values), digits, max(values))


FULL = {'Rifle': 180.0, 'Shotgun': 40.0}


def measure(events):
    """One finished match of the log as numbers."""
    by = collections.defaultdict(list)
    for event in events:
        by[event['event']].append(event)
    if not by['matchEnded']:
        return None
    last = by['matchEnded'][-1]
    end = last['t']
    radio = by['rescueActivated'][0]['t'] if by['rescueActivated'] else None
    holdout = by['rescueActivated'][0]['holdoutSeconds'] if by['rescueActivated'] else None
    opened = by['zoneOpened'][0]['t'] if by['zoneOpened'] else None
    kills = [e['t'] for e in by['zombieKilled']]
    route_end, holdout_end = radio or end, opened or end

    def reserve(t):
        # The regular line every 30 s may fall on the same moment; the last six lines are the newest.
        return [100 * e['reserve'] / FULL[e['weapon']] for e in [e for e in by['shotStats'] if e['t'] <= t + 0.05][-6:] if e['weapon'] in FULL]
    final = by['shotStats'][-6:]
    fired, hit = sum(e['fired'] for e in final), sum(e['hit'] for e in final)
    downs = [(e['t'], e['survivor']) for e in by['survivorDowned']]
    each = collections.Counter(e['by'] for e in by['zombieKilled'])
    return {
        'share': 100 * each[0] / len(kills) if kills else None, 'most': each[0] > max([each[i] for i in range(1, 6)] or [0]), 'own_downs': sum(who == 0 for _, who in downs),
        'seed': last['seed'], 'result': last['result'], 'reason': last['reason'], 'seconds': end, 'radio': radio, 'holdout': holdout,
        'gates': [e['t'] for e in by['gateActivated']], 'phase': 'route' if radio is None else 'boarding' if opened else 'holdout',
        'left': radio + holdout - end if radio is not None and last['result'] == 'Lost' and opened is None else None,
        'kills': len(kills), 'route': 60 * sum(t < route_end for t in kills) / route_end if route_end else None,
        'hold': 60 * sum(route_end <= t < holdout_end for t in kills) / (holdout_end - route_end) if radio is not None and holdout_end > route_end else None,
        'downs': downs, 'revives': len(by['reviveFinished']), 'died': [(e['t'], e['survivor']) for e in by['survivorDied']], 'escaped': last['escaped'],
        'cycles': sum(e['phase'] == 'Rest' for e in by['phaseChanged'] if e['t'] < route_end), 'warps': len(by['botWarped']),
        'reserve_radio': reserve(radio) if radio is not None else [], 'reserve_end': reserve(end), 'empty': sum(e['reserve'] + e['magazine'] == 0 for e in final),
        'hit': 100 * hit / fired if fired else None, 'medkits': len(by['medkitUsed']), 'ammo': sum(e['kind'] == 'AmmoBox' for e in by['itemPicked']),
        'waves': [(round(e['t']), e['count']) for e in by['hordeSpawned']], 'late': sum(e['reason'] == 'NoValidPoint' and e['longestWait'] > 10 for e in by['spawnDeferred']),
        'damage': sum(e['amount'] for e in by['damageTaken'])}


def mean(values):
    values = [v for v in values if v is not None]
    return statistics.mean(values) if values else None


def balance(paths, details=True):
    """Everything 04-game-design.md 11.2 asks for that the log can answer."""
    for path in paths:
        rows = [row for row in (measure(events) for events in read_journal(path)) if row]
        print('-- ' + os.path.basename(path))
        if not rows:
            print('   no finished match')
            continue
        won, lost = [r for r in rows if r['result'] == 'Won'], [r for r in rows if r['result'] == 'Lost']
        for r in rows if details else ():
            print('   seed %-3s %-4s %-9s %4.0f s in %-8s | gates %s radio %s | kills %3d, a minute %2.0f then %3.0f | downs %2d revives %2d deaths %d | reserve at the radio %s, at the end %s, empty %d | downs at %s | dead at %s%s' % (
                r['seed'], r['result'], r['reason'], r['seconds'], r['phase'], [round(g) for g in r['gates']], round(r['radio']) if r['radio'] is not None else '-', r['kills'], r['route'] or 0, r['hold'] or 0,
                len(r['downs']), r['revives'], len(r['died']), '%.0f %%' % mean(r['reserve_radio']) if r['reserve_radio'] else '-', '%.0f %%' % mean(r['reserve_end']) if r['reserve_end'] else '-', r['empty'],
                [round(t) for t, _ in r['downs']], [round(t) for t, _ in r['died']], ', %.0f s before the bus' % r['left'] if r['left'] is not None else ''))
        print('   matches %d, won %d = %.0f %% (CB-02 bots 30-50, CB-01 player 55-70)' % (len(rows), len(won), 100 * len(won) / len(rows)))
        print('   CB-03 won match 480-720 s: %s; lost: %s' % (spread([r['seconds'] for r in won]), spread([r['seconds'] for r in lost])))
        print('   radio at %s s; holdout %s s; lost on the route %d, in the holdout %d, at the bus %d' % (
            spread([r['radio'] for r in rows]), spread([r['holdout'] for r in rows]), *(sum(r['phase'] == phase for r in lost) for phase in ('route', 'holdout', 'boarding'))))
        print('   CB-05 kills a minute: route 25-45: %s; holdout 70-100: %s' % (spread([r['route'] for r in rows]), spread([r['hold'] for r in rows])))
        print('   CB-06 kills in a won match 330-460: %s' % spread([r['kills'] for r in won]))
        print('   CB-08 downs in a won match 3-8: %s; in a lost one: %s' % (spread([len(r['downs']) for r in won]), spread([len(r['downs']) for r in lost])))
        print('   CB-07 survivor 0, the player if there is one: %s %% of the kills (20-30), more than every bot in %d of %d matches (70 %%), downs %s (0-2)' % (
            spread([r['share'] for r in rows]), sum(r['most'] for r in rows), len(rows), spread([r['own_downs'] for r in rows], 1)))
        downs, revives = sum(len(r['downs']) for r in rows), sum(r['revives'] for r in rows)
        print('   CB-09 revived 65-85 %%: %.0f %% (%d of %d); in won matches %.0f %%' % (100 * revives / max(1, downs), revives, downs, 100 * sum(r['revives'] for r in won) / max(1, sum(len(r['downs']) for r in won))))
        print('   CB-10 reserve at the radio 30-60 %%: %s; at the end: %s; guns without a round at the end: %s of 6; ammo boxes taken: %s, medkits used: %s' % (
            spread([mean(r['reserve_radio']) for r in rows]), spread([mean(r['reserve_end']) for r in rows]), spread([r['empty'] for r in rows], 1), spread([r['ammo'] for r in rows], 1), spread([r['medkits'] for r in rows], 1)))
        print('   CB-11 full cycles before the radio 2-4: %s' % spread([r['cycles'] for r in rows], 1))
        print('   CB-12 hordes that waited more than 10 s for a place: %d of %d' % (sum(r['late'] for r in rows), sum(len(r['waves']) for r in rows)))
        print('   CB-16 warps up to 2: %s; hit rate %s %%; damage taken %s' % (spread([r['warps'] for r in rows], 1), spread([r['hit'] for r in rows]), spread([r['damage'] for r in rows])))
        print('   first down at %s s; lost matches ended %s s before the bus; escaped when won: %s' % (
            spread([r['downs'][0][0] if r['downs'] else None for r in rows]), spread([r['left'] for r in lost]), spread([r['escaped'] for r in won], 1)))


# AC-35 -------------------------------------------------------------------------------------------

def ledger_rows():
    """Every row of the ledger as a dictionary."""
    rows, header = [], None
    with open(os.path.join(ROOT, 'THIRD_PARTY_ASSETS.md'), encoding='utf-8') as file:
        for line in file:
            if not line.startswith('|'):
                header = None
                continue
            cells = [cell.strip().replace('\\|', '|') for cell in re.split(r'(?<!\\)\|', line.strip())[1:-1]]
            if header is None:
                header = cells
            elif 'ID' in header and not all(re.fullmatch(':?-+:?', cell) for cell in cells):
                rows.append(dict(zip(header, cells)))
    return rows


def judge_credits(copy, shown):
    """AC-35: the ledger is the source, the screen is what the player sees."""
    wanted = [row for row in ledger_rows() if row.get('Trạng thái') == 'Được dùng' and row.get('Bắt buộc ghi công') == 'Có']
    lines = list(dict.fromkeys(row['Dòng ghi công'] for row in wanted))
    missing = [line for line in lines if line not in shown]
    print('   AC-35: %d rows of the ledger demand a credit, %d different lines, %d lines on the screen, missing: %d' % (len(wanted), len(lines), len(shown), len(missing)))
    for line in missing:
        print('      missing: ' + line[:200])
    folder = os.path.join(QA, copy, 'Licenses')
    texts = sorted(os.path.relpath(os.path.join(at, name), folder) for at, _, names in os.walk(folder) for name in names)
    print('   licence texts beside the game: ' + (', '.join(texts) or 'NONE'))
    need = {os.path.basename(row['Bằng chứng'].rstrip('/')) for row in wanted if re.search('MIT|OFL', row['Giấy phép'])}
    without = sorted(need - {text.split(os.sep)[0] for text in texts})
    if without:
        print('   no licence text for ' + ', '.join(without))
    return not missing and not without


# AC-36 -------------------------------------------------------------------------------------------

def assets():
    ledger = os.path.join(ROOT, 'THIRD_PARTY_ASSETS.md')
    with open(ledger, encoding='utf-8') as file:
        text = file.read()
    own = ('.cs', '.asmdef', '.uss', '.uxml', '.tss', '.unity', '.asset', '.prefab', '.mat', '.meta', '.inputactions', '.shader', '.hlsl', '.shadergraph', '.md', '.txt',
           '.lighting', '.renderTexture', '.controller', '.anim', '.json', '.compute', '.shadervariants', '.preset', '.mixer', '.physicMaterial', '.physicsMaterial', '.playable', '.asmref')
    unknown, count = collections.defaultdict(list), 0
    for folder, _, files in os.walk(os.path.join(ROOT, 'Assets')):
        for name in files:
            if name.endswith(own) or name.startswith('.'):
                continue
            count += 1
            path = os.path.relpath(os.path.join(folder, name), ROOT).replace('\\', '/')
            stem = os.path.splitext(name)[0]
            if name in text or stem in text or path in text:
                continue
            unknown[os.path.dirname(path)].append(name)
    print('files that are not our own code or scenes: %d; not named in the ledger by file name: %d' % (count, sum(map(len, unknown.values()))))
    for folder, names in sorted(unknown.items()):
        in_text = [part for part in folder.split('/') if part in text and part not in ('Assets', 'GameZombie', 'Art')]
        print('   %s: %d (%s) ledger mentions the folder: %s' % (folder, len(names), ', '.join(sorted(names)[:4]), in_text or 'NO'))
    remote = subprocess.run(['git', '-C', ROOT, 'remote', '-v'], capture_output=True, text=True).stdout.strip()
    print('git remote:', remote or 'none')


def sheet(copy, run, part='', columns=4, rows=4, width=640):
    from PIL import Image, ImageDraw
    folder = os.path.join(out_folder(copy), run)
    names = sorted(n for n in os.listdir(folder) if n.endswith('.png') and part in n)
    light = []
    for number in range(0, len(names), columns * rows):
        page = names[number:number + columns * rows]
        high = width * 9 // 16
        picture = Image.new('RGB', (columns * width, (len(page) + columns - 1) // columns * (high + 18)), (24, 24, 24))
        draw = ImageDraw.Draw(picture)
        for index, name in enumerate(page):
            with Image.open(os.path.join(folder, name)) as shot:
                shot = shot.convert('RGB')
                gray = shot.convert('L').histogram()
                light.append((sum(v * n for v, n in enumerate(gray)) / sum(gray), 100 * sum(gray[:13]) / sum(gray), 100 * sum(gray[250:]) / sum(gray), name[:-4]))
                shot.thumbnail((width, high))
                x, y = index % columns * width, index // columns * (high + 18)
                picture.paste(shot, (x, y + 18))
                draw.text((x + 4, y + 3), name[:-4], fill=(255, 255, 160))
        path = os.path.join(out_folder(copy), '%s-sheet%s-%d.jpg' % (run, '-' + part if part else '', number // (columns * rows) + 1))
        picture.save(path, quality=88)
        print(path, len(page))
    print('mean brightness 0-255 | nearly black | burnt out, darkest first')
    for mean_light, black, white, name in sorted(light)[:14]:
        print('   %5.1f | %3.0f %% | %3.0f %% | %s' % (mean_light, black, white, name))
    if light:
        print('   all %d pictures: %.1f on average' % (len(light), sum(l[0] for l in light) / len(light)))


def compare(first, second, part='', width=640, rows=5):
    """The same views in two builds, side by side: <copy>/<run> of the older and of the newer one."""
    import numpy
    from PIL import Image, ImageDraw
    folders = [os.path.join(QA, 'out', path) for path in (first, second)]
    names = sorted(n for n in os.listdir(folders[0]) if n.endswith('.png') and part in n and os.path.exists(os.path.join(folders[1], n)))
    high, table = width * 9 // 16, []
    for number in range(0, len(names), rows * 2):
        page = names[number:number + rows * 2]
        picture = Image.new('RGB', (4 * width, (len(page) + 1) // 2 * (high + 18)), (24, 24, 24))
        draw = ImageDraw.Draw(picture)
        for index, name in enumerate(page):
            figures = []
            for side, folder in enumerate(folders):
                with Image.open(os.path.join(folder, name)) as shot:
                    shot = shot.convert('RGB').resize((width, high))
                pixels = numpy.asarray(shot, dtype=numpy.float32)
                light = pixels @ numpy.array([0.299, 0.587, 0.114], dtype=numpy.float32)
                strongest = pixels.max(axis=2)
                colour = numpy.where(strongest > 0, 1 - pixels.min(axis=2) / numpy.maximum(strongest, 1), 0)
                figures += [light.mean(), 100 * (light < 13).mean(), 100 * (light > 250).mean(), 100 * colour.mean()]
                x, y = (index % 2 * 2 + side) * width, index // 2 * (high + 18)
                picture.paste(shot, (x, y + 18))
                draw.text((x + 4, y + 3), ('before ' if side == 0 else 'after ') + name[:-4], fill=(255, 255, 160))
            table.append((name[:-4], figures))
        path = os.path.join(os.path.dirname(folders[1]), 'compare%s-%d.jpg' % ('-' + part if part else '', number // (rows * 2) + 1))
        picture.save(path, quality=88)
        print(path, len(page))
    if table:
        mean_of = [sum(f[i] for _, f in table) / len(table) for i in range(8)]
        print('%d pairs, before and after: brightness %.1f %.1f | nearly black %.1f %.1f %% | burnt out %.2f %.2f %% | saturation %.0f %.0f %%' % (
            len(table), mean_of[0], mean_of[4], mean_of[1], mean_of[5], mean_of[2], mean_of[6], mean_of[3], mean_of[7]))
        for name, f in sorted(table, key=lambda row: row[1][4])[:12]:
            print('   darkest now %-22s brightness %5.1f %5.1f | nearly black %3.0f %3.0f %% | burnt out %4.1f %4.1f %%' % (name, f[0], f[4], f[1], f[5], f[2], f[6]))
        for name, f in sorted(table, key=lambda row: -row[1][6])[:6]:
            print('   most burnt out %-19s brightness %5.1f %5.1f | burnt out %4.1f %4.1f %%' % (name, f[0], f[4], f[2], f[6]))


def same_matches(first, second):
    """RT-01: every event of every match goes into one number, without the events that only the roguelite rules know."""
    def read(name):
        copy, run = name.split('/')
        with open(os.path.join(out_folder(copy), run + '.json'), encoding='utf-8') as file:
            return {(v['name'] if len(data) > 1 else '', m['seed']): m for data in [json.load(file)['scenarios']['bots']['variants']] for v in data for m in v['matches']}
    one, two = read(first), read(second)
    both = [key for key in one if key in two]
    different = [key for key in both if one[key]['hash'] != two[key]['hash']]
    for key in different:
        a, b = one[key], two[key]
        print('   seed %s differs: %s %.0f s, %d kills, %d spawns against %s %.0f s, %d kills, %d spawns' % (key[1], a['result'], a['seconds'], a['kills'], a['spawned'], b['result'], b['seconds'], b['kills'], b['spawned']))
    print('%d of %d matches are the same in both, won %d and %d' % (len(both) - len(different), len(both), sum(one[k]['result'] == 'Won' for k in both), sum(two[k]['result'] == 'Won' for k in both)))
    return bool(both) and not different


PSO_CACHE = os.path.join(ROOT, '.tmp', 'sys', 'DeadWayOut', 'Dead Way Out', 'dx12_pso_cache_lib.bin')


def forget(folder):
    """Takes the files of a folder out of the memory in which Windows keeps what was read, so that the next start reads from the disk.
    Opening a file without buffering does that, as long as nobody else has it open. Nothing is read or written here."""
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    kernel.CreateFileW.restype = ctypes.c_void_p
    kernel.CreateFileW.argtypes = [ctypes.c_wchar_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p]
    kernel.CloseHandle.argtypes = [ctypes.c_void_p]
    count = 0
    for root, _, names in os.walk(folder):
        for name in names:
            handle = kernel.CreateFileW(os.path.join(root, name), 0x80000000, 7, None, 3, 0x20000000, None)
            if handle not in (None, ctypes.c_void_p(-1).value):
                kernel.CloseHandle(handle)
                count += 1
    return count


def hitches(copy, seed, seconds, cold, weapon='rifle', name=None):
    """The first minute of a player who goes straight on: every picture that took longer than 0.1 s, and after what. A cold start has
    neither the files of the build in memory nor the shader pipelines of earlier runs; those are put back afterwards."""
    name = name or ('cold' if cold else 'warm') + '-' + str(seed)
    aside = PSO_CACHE + '.qa-aside'
    if cold:
        if os.path.exists(PSO_CACHE):
            os.replace(PSO_CACHE, aside)
        print('   %d files are read from the disk again' % forget(os.path.join(QA, copy)))
    try:
        run = monitored(copy, name, ['-gz-walkthrough', '-gz-seed', str(seed), '-gz-weapon', weapon, '-qa-stop', str(seconds)], seconds + 300).wait()
    finally:
        if cold and os.path.exists(aside):
            os.replace(aside, PSO_CACHE)
    path = os.path.join(out_folder(copy), name + '-monitor.json')
    if not os.path.exists(path):
        print('== %s: exit %s after %.0f s, no report' % (name, run.code, run.seconds))
        return None
    with open(path, encoding='utf-8') as file:
        data = json.load(file)
    match = (data['scenarios']['monitor'].get('matches') or [{}])[-1]
    found = [(float(h.split(' s: ')[0]), int(h.split(' s: ')[1].split(' ms')[0]), h.split(' after ')[1]) for h in match.get('hitches', [])]
    print('== %s: exit %s after %.0f s, %.0f s of the match, %d pictures' % (name, run.code, run.seconds, match.get('seconds', 0), match.get('pictures', 0)))
    print('   longer than 0.1 s: %d, together %.1f s, longest %d ms' % (len(found), sum(h[1] for h in found) / 1000, max([h[1] for h in found] or [0])))
    for t, length, after in sorted(found, key=lambda h: -h[1])[:12]:
        print('      %6.1f s  %5d ms  after %s' % (t, length, after))
    return found


class Busy:
    """What else keeps the processor at work, in percent of the whole machine."""
    def __init__(self):
        self.last = self.read()

    @staticmethod
    def read():
        idle, kernel, user = ctypes.c_uint64(), ctypes.c_uint64(), ctypes.c_uint64()
        ctypes.WinDLL('kernel32').GetSystemTimes(ctypes.byref(idle), ctypes.byref(kernel), ctypes.byref(user))
        return idle.value, kernel.value + user.value

    def percent(self):
        now = self.read()
        idle, total = now[0] - self.last[0], now[1] - self.last[1]
        self.last = now
        return 100 * (1 - idle / total) if total else 0


def calm(busy, percent=18, patience=60):
    """Waits until the processor has little else to do, a minute at most."""
    until = time.time() + patience
    busy.percent()
    while True:
        time.sleep(4)
        load = busy.percent()
        if load <= percent or time.time() > until:
            if load > percent:
                print('   the processor is still %.0f %% busy with other things' % load, flush=True)
            return


def heavy():
    """Programs that make a measurement of speed worthless."""
    text = subprocess.run(['tasklist', '/fo', 'csv', '/nh'], capture_output=True, text=True, encoding='utf-8', errors='replace').stdout
    names = [line.split('","')[0].strip('"') for line in text.splitlines()]
    return sorted({n for n in names if re.match(r'(Unity|blender|ffmpeg|GameZombie|UnityShaderCompiler|dotnet)\b', n, re.I)})


def perf_run(view, report, quality='high', seconds=70):
    """One measured run of the untouched build, exactly as section 5.1 of the requirements wants it."""
    exe = os.path.join(ROOT, 'Builds', 'Windows', 'DeadWayOut.exe')
    window = ['-screen-fullscreen', '0', '-screen-width', '1920', '-screen-height', '1080']
    code = subprocess.run([exe, '-logFile', report[:-5] + '.log', '-gz-perf', '-gz-view', view, '-gz-seed', '1', '-gz-duration', str(seconds), '-gz-quality', quality, '-gz-report', report] + window).returncode
    r = json.load(open(report, encoding='utf-8-sig')) if os.path.exists(report) else {}
    print('   %s %s: exit %s, %s' % (os.path.basename(report)[:-5], quality, code, ', '.join('%s %s' % (k, round(r[k], 2) if isinstance(r[k], float) else r[k]) for k in (
        'valid', 'invalidReason', 'renderScale', 'avgFps', 'low1PercentFps', 'cpuMsAvg', 'cpuRenderThreadMsAvg', 'gpuMsAvg', 'simMsAvg', 'drawCalls', 'droppedTicks', 'otherCpuPercentAvg') if k in r)), flush=True)
    return r


def quiet(copy, minutes=35):
    """Everything that is only true on a machine with nothing else to do, in one go. AC-29 runs in the untouched build."""
    began = time.time()
    left = lambda: minutes * 60 - (time.time() - began)
    busy = Busy()
    time.sleep(5)
    load, others = busy.percent(), heavy()
    print('before: processor %.0f %% busy, running: %s' % (load, ', '.join(others) or 'nothing heavy'))
    if load > 25 or any(re.match('Unity.exe|blender|ffmpeg|GameZombie', n, re.I) for n in others):
        print('   THE MACHINE IS NOT QUIET: these numbers decide nothing')
    good = True
    # What the milestone hangs on comes first: AC-29, three views, three runs each. The view at the holdout never counted before 5.1: it leads.
    target = os.path.join(ROOT, '.tmp', 'perf-build', copy)
    shutil.rmtree(target, ignore_errors=True)
    os.makedirs(os.path.join(target, 'ultra'))
    views, longest, hopeless = ('holdout', 'horde-close', 'market-wide'), 100, set()
    for number in range(1, 5):
        for view in views:
            # A fourth round only for a view in which a run did not count.
            counted = sum(json.load(open(p, encoding='utf-8-sig')).get('valid', False) for p in glob.glob(os.path.join(target, view + '-?.json')))
            if number == 4 and counted >= 3 or view in hopeless:
                continue
            if left() < longest:
                print('   no time left for %s-%d' % (view, number))
                continue
            calm(busy)
            since = time.time()
            r = perf_run(view, os.path.join(target, '%s-%d.json' % (view, number)))
            longest = max(longest, time.time() - since)
            if r.get('invalidReason') in ('corpses', 'zombieCount', 'zombiesWithin10m', 'teamInView', 'matchPhase'):
                # The match itself does not show what the view asks for; the same seed will not do so the next time either.
                hopeless.add(view)
                print('   %s can not count in this build: %s, on average %s corpses, %s zombies within 10 m' % (view, r['invalidReason'], r.get('corpsesAvg'), r.get('zombiesWithin10mAvg')), flush=True)
    gate = subprocess.run([sys.executable, '-I', os.path.join(ROOT, 'tools', 'perf-gate.py'), target], capture_output=True, text=True, encoding='utf-8')
    print(gate.stdout + gate.stderr)
    print('-- %.1f minutes used' % ((time.time() - began) / 60))
    # The views of AC-29 lie in Level_M1. The eight streets of a run are measured since 5.5, which dressed them all.
    with open(os.path.join(data_folder(copy), 'Managed', 'GameZombie.Sim.dll'), 'rb') as file:
        if b'RunPairs' in file.read():
            run = agent_run(copy, 'streets', 'streets', 600, ['-gz-quality', 'high']).wait()
            good &= show(run)
            for row in ((run.result() or {}).get('scenarios') or {}).get('streets', {}).get('streets', []) if isinstance((run.result() or {}).get('scenarios'), dict) else []:
                print('   ' + json.dumps(row, ensure_ascii=False)[:220])
            print('-- %.1f minutes used' % ((time.time() - began) / 60))
    good &= show(agent_run(copy, 'rainspeed', 'rainspeed', 600).wait())
    print('-- %.1f minutes used' % ((time.time() - began) / 60))
    cold = hitches(copy, 1, 75, True)
    warm = hitches(copy, 1, 75, False)
    if cold is not None and warm is not None:
        slow = [h for h in warm if h[1] > 250]
        print('   pictures over 250 ms: cold %d, warm %d. What is left when warm is the game and not the disk.' % (sum(h[1] > 250 for h in cold), len(slow)))
        good &= not slow
    print('-- %.1f minutes used' % ((time.time() - began) / 60))
    run = agent_run(copy, 'controls,list', 'quiet', 900).wait()
    good &= show(run)
    for check in (run.result() or {}).get('checks', []):
        if 'within 0.2 s' in check['what'] or 'H-17' in check['what'] or 'S-12' in check['what']:
            print('   %s %s %s' % ('ok  ' if check['ok'] else 'FAIL', check['what'], json.dumps(check['evidence'], ensure_ascii=False)[:120]))
    print('-- %.1f minutes used' % ((time.time() - began) / 60))
    # Not a criterion, so it comes last: a card of 6 GB starts in High, but its owner may choose Ultra in the options.
    for view in views:
        if left() < longest:
            print('   no time left for %s in ultra' % view)
            continue
        r = perf_run(view, os.path.join(target, 'ultra', view + '-1.json'), 'ultra')
        slow = r.get('avgFps', 0) < 60 or r.get('low1PercentFps', 0) < 45
        print('   %s ultra, for the report only: %s' % (view, 'UNDER 60 / 45' if slow else 'at least 60 / 45'))
    print('-- %.1f minutes in all' % ((time.time() - began) / 60))
    return good and gate.returncode == 0


def brightness(path):
    """Mean of a picture from 0 to 1, the share of white and of black in percent."""
    import numpy as np
    from PIL import Image
    with Image.open(path) as picture:
        rgb = np.asarray(picture.convert('RGB'), dtype=np.float32) / 255
    return float(rgb.mean()), 100 * float((rgb.min(axis=2) > 0.98).mean()), 100 * float((rgb.max(axis=2) < 0.02).mean())


def rain_road(copy, stage=2, extra=()):
    """The rain as the game itself starts it from the command line, without the agent. It was once a white picture from edge to edge."""
    folder = os.path.join(out_folder(copy), 'rainroad')
    shutil.rmtree(folder, ignore_errors=True)
    report = os.path.join(out_folder(copy), 'rainroad.json')
    # It takes pictures after 10, 55 and 100 seconds.
    run = Run(copy, 'rainroad', ['-gz-autoplay', '-gz-stage', str(stage), '-gz-seed', '1', '-gz-duration', '104', '-gz-shots', folder, '-gz-report', report] + (list(extra) or ['-gz-road', 'mua']), 400, report=report).wait()
    good = show(run)
    pictures = sorted(glob.glob(os.path.join(folder, '*.png')))
    for path in pictures:
        mean, white, black = brightness(path)
        fine = 0.05 <= mean <= 0.6 and white < 15
        good &= fine
        print('   %s %s: mean %.3f (0.05 to 0.6), white %.1f %% (under 15), black %.1f %%' % ('ok  ' if fine else 'FAIL', os.path.basename(path), mean, white, black))
    if len(pictures) < 3:
        print('   FAIL only %d pictures of 3' % len(pictures))
    return good and len(pictures) >= 3


def free_memory():
    """Megabytes that Windows can still give away without the page file."""
    class Status(ctypes.Structure):
        _fields_ = [('length', ctypes.c_uint32), ('load', ctypes.c_uint32)] + [(n, ctypes.c_uint64) for n in ('total', 'available', 'totalPage', 'availablePage', 'totalVirtual', 'availableVirtual', 'extended')]
    status = Status()
    status.length = ctypes.sizeof(status)
    ctypes.WinDLL('kernel32').GlobalMemoryStatusEx(ctypes.byref(status))
    return status.available / 1048576


def voices():
    """tools/qa/voice.py, which python -I does not find by itself."""
    spec = importlib.util.spec_from_file_location('voice', os.path.join(ROOT, 'tools', 'qa', 'voice.py'))
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


def net6(copy, seconds, line, people, port=27040, talk=None):
    """A host and five guests of the built game on this machine, over UDP on 127.0.0.1, in the measuring mode of the game: 150 zombies with
    the eight special ones, the guests walk and shoot. The guests draw nothing, or this machine could not hold six games."""
    name = 'net%d%s%s' % (people, 'v' if talk else '', '-' + line.replace(',', '-') if line else '')
    table = lambda number: os.path.join(out_folder(copy), '%s-%d.voices.csv' % (name, number))
    print('   %.0f MB of memory free before the start' % free_memory())
    poor = ['-gz-net-sim', line] if line else []

    def start(number, time_of, extra, headless):
        report = os.path.join(out_folder(copy), '%s-%d.json' % (name, number))
        args = ['-gz-net-bench', '-gz-duration', str(time_of), '-gz-report', fresh(report), '-gz-name', 'May %d' % number, '-gz-quality', 'low', '-qa', 'beside', '-qa-fps', '60',
                '-qa-out', os.path.join(out_folder(copy), '%s-%d-agent.json' % (name, number))]
        if talk:
            args += ['-gz-voice-wav', talk, '-gz-voice-log', fresh(table(number))]
        return Run(copy, '%s-%d' % (name, number), args + extra + poor, seconds + 420, (640, 360), headless=headless, report=report)

    # The host leaves last, or its guests would report a closed room.
    runs = [start(1, seconds + 30, ['-gz-host', str(port), '-gz-players', str(people)], False)]
    for _ in range(180):
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as probe:
            try:
                probe.bind(('127.0.0.1', port))
            except OSError:
                break
        time.sleep(1)
    for number in range(2, people + 1):
        time.sleep(3)
        runs.append(start(number, seconds, ['-gz-join', '127.0.0.1:%d' % port], True))
        print('   %.0f MB of memory free with %d games' % (free_memory(), number), flush=True)
    good = True
    for run in runs:
        run.wait()
        r = run.result()
        good &= run.code == 0 and r is not None
        print('== %s: exit %s after %.0f s, most memory %.0f MB' % (run.name, run.code, run.seconds, max([m[1] for m in run.memory] or [0])))
        for text, count in run.trouble().most_common(5):
            print('   log %dx: %s' % (count, text))
        if r:
            print('   ' + ', '.join('%s %s' % (k, round(v, 1) if isinstance(v, float) else v) for k, v in r.items() if k != 'note'))
    guests = [run.result() for run in runs[1:] if run.result()]
    host = runs[0].result()
    if guests and host:
        most = max(g['receivedKBps'] for g in guests)
        print('   down to a guest: %.1f KB/s on average (worst guest %.1f), worst second %.1f; up from a guest %.1f; up from the host %.1f; largest packet %d of 1200 bytes; packets thrown away by the host %d' % (
            statistics.mean(g['receivedKBps'] for g in guests), most, max(g['worstReceivedKBps'] for g in guests), max(g['sentKBps'] for g in guests), host['sentKBps'], host['largestPacketBytes'], host['droppedPackets']))
        good &= host['peers'] == people - 1 and max(g['worstReceivedKBps'] for g in guests) <= 64 and host['largestPacketBytes'] <= 1200
    script = next((p for p in (os.path.join(ROOT, 'tools', 'net-compare.py'), os.path.join(ROOT, '.tmp', 'ws', 'net', 'tools', 'net-compare.py')) if os.path.exists(p)), None)
    traces = [os.path.join(out_folder(copy), '%s-%d.positions.csv' % (name, n)) for n in range(1, people + 1)]
    if script and all(os.path.exists(p) for p in traces):
        print(subprocess.run([sys.executable, '-I', script] + traces, capture_output=True, text=True, encoding='utf-8').stdout.replace(out_folder(copy) + os.sep, ''))
    good &= same_words([os.path.join(out_folder(copy), '%s-%d-agent.json' % (name, n)) for n in range(1, people + 1)])
    if talk:
        reader = voices()
        tables = {'game %d' % n: reader.read(table(n)) for n in range(1, people + 1) if os.path.exists(table(n))}
        # A line that is made poor on purpose has its own way to go, once from the mouth to the host and once more from there to the ear.
        slow, lossy = (float(v) for v in line.split(',')) if line else (0.0, 0.0)
        good &= reader.show_ways(tables, 0.2 + 2 * slow / 1000, gone_most=0.01 + 2.4 * lossy / 100)
        reader.show_distances(tables)
    return good


def same_words(reports, most=60):
    """Do the teammates, the ward, the radio and the boss say the same on every machine of the room? Like SixMachinesHearTheSameLines: nine of
    ten lines of the host within a second of each other, and nothing else. Only for the time in which that machine was there."""
    said = {}
    for number, path in enumerate(reports, 1):
        if os.path.exists(path):
            with open(path, encoding='utf-8') as file:
                parts = json.load(file).get('scenarios', {}).get('beside', {})
            if 'said' in parts:
                said[number] = [(int(line.split(',')[0]), line.split(',')[3], line) for line in parts['said']]
    if len(said) < 2 or not said.get(1):
        print('   what the characters say was not written down by these games')
        return len(said) == 0
    host, good = said.pop(1), True
    for number, lines in sorted(said.items()):
        if not lines:
            print('   FAIL game %d has heard nobody speak, the host %d lines' % (number, len(host)))
            good = False
            continue
        # The first seconds after somebody came in and the last before he left belong to nobody.
        since, until = lines[0][0] + 120, lines[-1][0]
        there, mine = [l for l in host if since <= l[0] <= until], [l for l in lines if since <= l[0] <= until]
        near = lambda line, others: any(line[1] == o[1] and abs(line[0] - o[0]) <= most for o in others)
        same = [near(line, lines) for line in there]
        more = [line for line in mine if not near(line, host)]
        share = sum(same) / max(1, len(same))
        fine = len(there) >= 5 and share >= 0.9 and len(mine) <= 1.1 * len(there) + 1
        good &= fine
        print('   %s the characters of game %d say the same as on the host: %d of %d lines = %.0f %%, %d others%s' % ('ok  ' if fine else 'FAIL', number, sum(same), len(there), 100 * share, len(more),
              '' if fine else '; only on the host: ' + ' | '.join(l[2] for l, s in zip(there, same) if not s)[:300] + '; only here: ' + ' | '.join(l[2] for l in more)[:300]))
    return good


def voice2(copy, older, extra, port=27080):
    """Two people in a room who hear each other (tools/qa/agent/QaVoice.cs), with tools/qa/voice.py on the wire between them. With an older
    copy somebody with that version knocks at the door as well."""
    folder = out_folder(copy)
    print('   %.0f MB of memory free before the start' % free_memory())
    signal = os.path.join(folder, 'voice-signal')
    clean = lambda: [os.remove(old) for old in glob.glob(signal + '.*') + [os.path.join(QA, c, n) for c in (copy, older) if c for n in ('settings.json', 'profile.json')] if os.path.exists(old)]
    clean()
    table = lambda who: fresh(os.path.join(folder, 'voice-' + who + '.csv'))

    def start(where, who, more, name=None):
        name = name or 'voice-' + who
        begin = ['-qa', who, '-qa-out', os.path.join(folder, name + '.json'), '-qa-shots', os.path.join(folder, name), '-qa-signal', signal, '-gz-quality', 'low', '-qa-limit', '900']
        run = Run(where, name, begin + more + extra, 1000, (1280, 720), report=os.path.join(folder, name + '.json'))
        return run

    def opened(host):
        until = time.time() + 400
        while time.time() < until and not os.path.exists(signal + '.open') and host.process.poll() is None:
            time.sleep(0.5)
        return os.path.exists(signal + '.open')

    good = True
    reader = voices()
    tables = {who: table(who) for who in ('speaking', 'hearing')}
    host = start(copy, 'speaking', ['-gz-host', str(port), '-gz-name', 'May 1', '-gz-voice-wav', 'synth:-25', '-gz-voice-log', tables['speaking']])
    if opened(host):
        relay = reader.Relay(port + 1, port, signal + '.phase')
        relay.start()
        guest = start(copy, 'hearing', ['-gz-join', '127.0.0.1:%d' % (port + 1), '-gz-name', 'May 2', '-gz-voice-log', tables['hearing']])
        for run in (host, guest):
            run.wait()
        relay.close()
        for run in (host, guest):
            good &= show(run)
        with open(os.path.join(folder, 'voice-wire.json'), 'w', encoding='utf-8') as file:
            json.dump({'phases': relay.phases, 'counts': relay.counts, 'voices': relay.voices}, file)
        if all(os.path.exists(p) for p in tables.values()):
            good &= reader.judge(relay, tables['hearing'], tables['speaking'])
        else:
            print('   FAIL there is no table of what was heard')
            good = False
    else:
        print('   FAIL the host has opened no room')
        host.wait()
        good = show(host) and False
    if older:
        clean()
        host = start(copy, 'refusing', ['-gz-host', str(port), '-gz-name', 'May 1'])
        if opened(host):
            guest = start(older, 'turnedaway', ['-gz-join', '127.0.0.1:%d' % port, '-gz-name', 'May 2'])
            guest.wait()
            good &= show(guest)
        host.wait()
        good &= show(host)
    clean()
    return good


def lamp(copy, limit, extra, size):
    """The light on the gun after a turn, and the grid that the picture had while the light lagged behind (tools/qa/agent/QaLamp.cs, tools/qa/grid.py)."""
    run = agent_run(copy, 'lamp', 'lamp', limit, extra, size).wait()
    good = show(run)
    # The first picture of a turn shows what has just come into sight, before anything is known of it. Nobody can see that.
    pictures = [p for p in sorted(glob.glob(os.path.join(out_folder(copy), 'lamp', '*.png'))) if not p.endswith('-00.png')] + sorted(glob.glob(os.path.join(out_folder(copy), 'rainroad', '*.png')))
    result = subprocess.run([sys.executable, '-X', 'utf8', '-I', os.path.join(ROOT, 'tools', 'qa', 'grid.py')] + pictures, capture_output=True, text=True, encoding='utf-8')
    print('   ' + (result.stdout + result.stderr).strip().replace('\n', '\n   '))
    return good and result.returncode == 0 and len(pictures) >= 30


def per_seat(extra):
    """Arguments for the host and for his guest. What stands behind "--guest" is for the guest alone, for example another language."""
    if '--guest' not in extra:
        return extra, extra
    at = extra.index('--guest')
    return extra[:at], extra[at + 1:]


def trip2(copy, extra, port=27050):
    """Two games of this machine in one room play a run: the host with a window, the guest without one."""
    folder = out_folder(copy)
    print('   %.0f MB of memory free before the start' % free_memory())
    # A run that the host has kept from playing alone: the room must leave it as it is. "trip" has left one of this build behind.
    kept, spare = os.path.join(QA, copy, 'run.json'), os.path.join(folder, 'kept-run.json')
    mark = open(spare, encoding='utf-8').read() if os.path.exists(spare) else None
    if mark:
        shutil.copy2(spare, kept)
    signal = os.path.join(folder, 'trip2-signal')
    for old in glob.glob(signal + '.*'):
        os.remove(old)
    args = lambda who, more: ['-qa', who, '-qa-out', os.path.join(folder, 'trip2-' + who + '.json'), '-qa-shots', os.path.join(folder, 'trip2-' + who), '-qa-signal', signal, '-gz-quality', 'low', '-qa-limit', '1400'] + more + per_seat(extra)[who == 'visiting']
    host = Run(copy, 'trip2-hosting', args('hosting', ['-gz-host', str(port), '-gz-players', '2', '-gz-name', 'May 1']), 1500, (1280, 720), report=os.path.join(folder, 'trip2-hosting.json'))
    for _ in range(180):
        with socket.socket(socket.AF_INET, socket.SOCK_DGRAM) as probe:
            try:
                probe.bind(('127.0.0.1', port))
            except OSError:
                break
        time.sleep(1)
    guest = Run(copy, 'trip2-visiting', args('visiting', ['-gz-join', '127.0.0.1:%d' % port, '-gz-name', 'May 2']), 1500, (1280, 720), report=os.path.join(folder, 'trip2-visiting.json'))
    good = True
    for run in (host, guest):
        run.wait()
    for run in (host, guest):
        good &= show(run)
        print('   ' + json.dumps({k: v for part in (run.result() or {}).get('scenarios', {}).values() for k, v in part.items()}, ensure_ascii=False)[:1500])
    same = mark is None or os.path.exists(kept) and open(kept, encoding='utf-8').read() == mark
    print('   the run that the host had kept for himself is still there: %s' % (same if mark else 'not checked, "trip" has not run'))
    fresh(kept)
    return good and same


def idle2(copy, extra, port=27060):
    """Build 5.1 in a room of this machine: a host with a hard night, a guest who comes in the middle of it, leaves the keyboard and is sent
    away in the end (tools/qa/agent/QaIdle.cs)."""
    return host_and_guest(copy, extra, port, 'idle2', 'keeping', 'leaving', 1300)


def code2(copy, extra, port=27074):
    """Version 0.7: the guest knows nothing but the code of the room, and both find each other over the real servers (tools/qa/agent/QaHost.cs)."""
    return host_and_guest(copy, extra, port, 'code2', 'calling', 'typing', 1100, ''.join(secrets.choice('23456789BCFGHJKMNPQRSTVXZ') for _ in range(8)))


def host_and_guest(copy, extra, port, name, keeps, comes, limit, code=None):
    """Two games in a room of this machine, each with a scenario of its own. The guest starts when the host says so, and joins him by his address or
    finds him by himself with a code."""
    folder = out_folder(copy)
    print('   %.0f MB of memory free before the start' % free_memory())
    signal = os.path.join(folder, name + '-signal')
    for old in glob.glob(signal + '.*'):
        os.remove(old)

    def start(who, more):
        begin = ['-qa', who, '-qa-out', os.path.join(folder, name + '-' + who + '.json'), '-qa-shots', os.path.join(folder, name + '-' + who), '-qa-signal', signal, '-gz-quality', 'low', '-qa-limit', str(limit)]
        return Run(copy, name + '-' + who, begin + more + per_seat(extra)[who != keeps], limit + 100, (1280, 720), report=os.path.join(folder, name + '-' + who + '.json'))

    host = start(keeps, ['-gz-host', str(port), '-gz-name', 'May 1'] + (['-gz-online', code] if code else []))
    until = time.time() + 400
    while time.time() < until and not os.path.exists(signal + '.started') and host.process.poll() is None:
        time.sleep(1)
    if not os.path.exists(signal + '.started'):
        print('   the host was not ready, so no guest was started')
        host.wait()
        show(host)
        return False
    guest = start(comes, (['-qa-code', code] if code else ['-gz-join', '127.0.0.1:%d' % port]) + ['-gz-name', 'May 2'])
    good = True
    for run in (host, guest):
        run.wait()
    for run in (host, guest):
        good &= show(run)
        print('   ' + json.dumps({k: v for part in (run.result() or {}).get('scenarios', {}).values() for k, v in part.items()}, ensure_ascii=False)[:1500])
    return good


REPLAY_FILES = ('profile.json', 'profile.json.tmp', 'profile.bad.json', 'run.json', 'run-daily.json', 'settings.json', 'profile.json.qa', 'daily.qa', 'run-daily.qa')


# settings.json and run.json as build 5 wrote them: one setting less, and a run in the older format with the numbers of older rules.
# Bit 1 and bit 2: the helmet and the speaker are known. Bit 0 belongs to no zombie and is dropped.
SETTINGS_5 = """{
  "mouseSensitivity": 1.35,
  "masterVolume": 55,
  "speechVolume": 90,
  "subtitles": true,
  "teamTalk": "full",
  "ownTalk": true,
  "micMode": "off",
  "micDevice": "",
  "micThreshold": 30,
  "micHintShown": false,
  "reduceFlashes": false,
  "reduceCameraShake": false,
  "primaryWeapon": "rifle",
  "flashlight": true,
  "qualityTier": "medium",
  "brightness": 62,
  "reduceGore": false,
  "playerName": "Cô Ba",
  "lastAddress": "",
  "specialsLearned": 6
}
"""
RUN_5 = os.path.join(ROOT, '.tmp', 'qa', 'out', 'b5', 'kept-run.json')
# The same player in 5.1, where he has switched the microphone on. A run that this build has kept after its first stage.
SETTINGS_51 = SETTINGS_5.replace('"micMode": "off"', '"micMode": "hold"').replace('"micThreshold": 30', '"micThreshold": 35').replace('  "brightness": 62,', '  "motionBlur": true,\n  "brightness": 62,')
RUN_51 = os.path.join(ROOT, '.tmp', 'qa', 'out', 'b51', 'kept-run.json')
# The same player in 5.3: in English, five keys on other places, a gamepad set up his way, and he talks to the others.
SETTINGS_53 = (SETTINGS_51.replace('{\n', '{\n  "language": "en",\n', 1)
               .replace('  "masterVolume": 55,', '  "keys": "Forward=<Keyboard>/s;Back=<Keyboard>/w;Reload=<Keyboard>/k;Mark=<Mouse>/backButton",\n  "padSensitivity": 1.2,\n  "padInvertY": true,\n  "aimAssist": false,\n  "rumble": false,\n  "masterVolume": 55,')
               .replace('  "subtitles": true,', '  "voiceVolume": 80,\n  "subtitles": true,').replace('  "micHintShown": false,', '  "voiceToTeam": true,\n  "micHintShown": true,'))
RUN_53 = os.path.join(ROOT, '.tmp', 'qa', 'out', 'b53', 'kept-run.json')


def profile_text(rows='', **changed):
    """profile.json as build 5.1 writes it, with some values of our own."""
    values = dict({'format': 1, 'lastDifficulty': 1, 'wins': '[0, 0, 0]', 'helmetsKnocked': 0, 'speakersBroken': 0, 'headshots': 0, 'closeKills': 0, 'cardsSeen': 0}, **changed)
    return '{\n' + ''.join('  "%s": %s,\n' % pair for pair in values.items()) + '  "daily": [' + rows + ']\n}\n'


@contextlib.contextmanager
def held(path):
    """Somebody else has the file open and lets nobody near it."""
    kernel = ctypes.WinDLL('kernel32', use_last_error=True)
    kernel.CreateFileW.restype = ctypes.c_void_p
    kernel.CreateFileW.argtypes = [ctypes.c_wchar_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p, ctypes.c_uint32, ctypes.c_uint32, ctypes.c_void_p]
    kernel.CloseHandle.argtypes = [ctypes.c_void_p]
    handle = kernel.CreateFileW(path, 0x80000000, 0, None, 3, 0, None)
    if handle in (None, ctypes.c_void_p(-1).value):
        sys.exit('Cannot hold ' + path)
    try:
        yield
    finally:
        kernel.CloseHandle(handle)


def nights(copy, parts, limit, extra, size):
    """Build 5.1, the reasons to come back (roguelite-run/07-ly-do-quay-lai.md, section 5). Every start is one without a switch, or the game
    would keep the profile in memory. In between the files beside the game are laid out here and read afterwards."""
    home = os.path.join(QA, copy)
    beside = lambda name: os.path.join(home, name)
    good = True
    tag = '' if size in (None, (1920, 1080)) else '-%d' % size[0]

    def clean():
        for name in REPLAY_FILES:
            if os.path.exists(beside(name)):
                os.chmod(beside(name), 0o666)
                os.remove(beside(name))

    def text(name):
        if not os.path.exists(beside(name)):
            return None
        with open(beside(name), encoding='utf-8') as file:
            return file.read()

    def lay(name, content):
        with open(beside(name), 'w', encoding='utf-8', newline='') as file:
            file.write(content)

    def start(scenario, name=None, more=(), dies=False, flags=()):
        run = agent_run(copy, scenario, (name or scenario) + tag, limit, ['-qa-limit', str(int(limit - 60))] + list(more) + extra, size, flags=flags).wait()
        # Killed in the middle of the first stage, on purpose. What it has seen until then is in its report.
        if dies and run.code != 0 and run.result() and 'completed' not in run.result():
            print('   it has ended its own process, as it should (exit %s)' % run.code)
            run.code = 0
        elif dies:
            print('   it should have ended its own process')
            show(run)
            return False
        return show(run)

    def judge(what, ok, seen=''):
        print('   %s %s%s' % ('ok  ' if ok else 'FAIL', what, '' if ok else ': ' + str(seen)[:600]))
        return bool(ok)

    if 'upgrade' in parts:
        # Whoever has played build 5 puts the new one over it.
        clean()
        lay('settings.json', SETTINGS_5)
        with open(RUN_5, encoding='utf-8-sig') as file:
            lay('run.json', file.read())
        good &= start('profile', 'profile-upgrade', ['-qa-expect', 'upgrade'])
        good &= judge('the settings are still in the file, and no English has come into it', '"masterVolume": 55' in (text('settings.json') or '') and '"language": "en"' not in text('settings.json'), text('settings.json'))
        # And whoever has played 5.1.
        clean()
        lay('settings.json', SETTINGS_51)
        lay('profile.json', profile_text(wins='[1, 1, 0]', headshots=77, speakersBroken=3))
        with open(RUN_51, encoding='utf-8-sig') as file:
            lay('run.json', file.read())
        good &= start('profile', 'profile-from51', ['-qa-expect', 'from51'])
        kept, mine = text('settings.json') or '', text('profile.json') or ''
        good &= judge('the settings and the profile of 5.1 are still in the files, and no English has come into them', all(t in kept for t in ('"masterVolume": 55', '"micMode": "hold"', '"motionBlur": true')) and '"language": "en"' not in kept and '"headshots": 77' in mine, kept + mine)
        with open(os.path.join(data_folder(copy), 'Managed', 'GameZombie.Sim.dll'), 'rb') as file:
            cards24 = b'LampSystem' in file.read()
        if cards24:
            # And whoever has played 5.3 and was in the middle of the run of the day. Its days are those of Hanoi.
            clean()
            lay('settings.json', SETTINGS_53)
            day = lambda back: time.strftime('%Y%m%d', time.gmtime(time.time() + 7 * 3600 - back * 86400))
            row = '{ "day": %s, "version": 1, "score": %d, "stages": %d, "escaped": 0, "countered": 2, "downs": 3, "seconds": 800, "won": false, "closed": %s, "left": false }'
            # The cards that four challenges have opened, and he has looked at them: C02, C03, C05, C14.
            lay('profile.json', profile_text('\n    ' + row % (day(0), 900, 1, 'false') + ',\n    ' + row % (day(1), 3210, 3, 'true') + '\n  ', wins='[2, 1, 0]', helmetsKnocked=5, speakersBroken=3, headshots=120, closeKills=150, cardsSeen=1 << 11 | 1 << 12 | 1 << 14 | 1 << 6))
            # 5.3 writes a run like 5.1 does: same format 2, and RunCarry, RunVariant, SurvivorState and what writes them are the same code.
            print('   the run in the file is one that %s has kept' % ('5.3' if os.path.exists(RUN_53) else '5.1 (none of 5.3 at hand; the code that writes them is the same)'))
            with open(RUN_53 if os.path.exists(RUN_53) else RUN_51, encoding='utf-8-sig') as file:
                run = file.read()
            lay('run.json', run)
            lay('run-daily.json', run)
            good &= start('profile', 'profile-from53', ['-qa-expect', 'from53'])
            kept, mine = text('settings.json') or '', text('profile.json') or ''
            good &= judge('the settings and the profile of 5.3 are still in the files', all(t in kept for t in ('"language": "en"', 'Reload=<Keyboard>/k', '"voiceToTeam": true', '"rumble": false')) and '"score": 3210' in mine and '"headshots": 120' in mine, kept + mine)
    if 'jobs' in parts:
        # Build 5.5: a run that is won in a job opens its second card, and only a start without a switch writes that down.
        clean()
        good &= start('jobsfiles')
        mine = text('profile.json') or ''
        good &= judge('a run won as Bảy lies in profile.json', re.search(r'"jobWins": \[0, 0, 0, 1, 0, 0\]', mine), mine)
    if 'nights' in parts:
        clean()
        good &= start('nights')
        if judge('RP-15: the first start has left a profile', text('profile.json'), sorted(os.listdir(home))):
            good &= start('nightsagain')
        else:
            good = False
    if 'daily' in parts:
        clean()
        good &= start('daily', dies=True)
        mine = text('profile.json') or ''
        good &= judge('RP-09: after the crash the open row of the day is in the file', '"closed": false' in mine, mine)
        # Another player on the same day: three speakers have been broken since, so he has a card more.
        lay('profile.json', re.sub(r'"speakersBroken": \d+', '"speakersBroken": 3', mine))
        good &= start('dailyagain')
        good &= start('dailygoeson')
        rows = re.findall(r'\{ "day": (\d+)[^{}]*\}', text('profile.json') or '')
        good &= judge('RP-11: at the end the file has one row per day', rows and len(rows) == len(set(rows)), rows)
    if 'profile' in parts:
        half = '{\n  "format": 1,\n  "wins": [1, 2'
        row = '{ "day": 20270304, "version": 1, "score": 4321, "stages": 3, "escaped": 0, "countered": 4, "downs": 2, "seconds": 900, "won": false, "closed": true, "left": false }'
        whole = profile_text(wins='[0, 1, 0]', headshots=11)
        for kind, content in (('broken', half), ('partly', profile_text('\n    ' + row + ',\n    ' + row.replace('20270304', '20271399') + '\n  ', lastDifficulty=9, wins='[2, 0, 0]', speakersBroken=3, headshots='"many"')),
                              ('readonly', whole), ('locked', whole)):
            clean()
            lay('profile.json', content)
            if kind == 'readonly':
                os.chmod(beside('profile.json'), 0o444)
            with held(beside('profile.json')) if kind == 'locked' else contextlib.nullcontext():
                good &= start('profile', 'profile-' + kind, ['-qa-expect', kind])
            now = text('profile.json') or ''
            if kind == 'broken':
                good &= judge('RP-15 broken: the old file is kept to the letter, and the new one is whole', text('profile.bad.json') == half and '"lastDifficulty": 0' in now, now)
            elif kind == 'partly':
                good &= judge('RP-15 partly: what was right is still in the file', all(t in now for t in ('"wins": [2, 0, 0]', '"speakersBroken": 3', '"score": 4321', '"lastDifficulty": 0')), now)
            else:
                good &= judge('RP-15 %s: the file is untouched' % kind, now == whole, now)
        clean()
        lay('profile.json', whole)
        good &= start('profile', 'profile-auto', ['-qa-expect', 'auto'], flags=('-gz-uitour',))
        good &= judge('RP-15 auto: a start with an option of the automation leaves the file alone', text('profile.json') == whole, text('profile.json'))
        clean()
        good &= start('profile', 'profile-auto-none', ['-qa-expect', 'auto'], flags=('-gz-uitour',))
        good &= judge('RP-15 auto: and makes none', not any(os.path.exists(beside(n)) for n in ('profile.json', 'run.json', 'run-daily.json')), sorted(os.listdir(home)))
    clean()
    return good


def film(copy, seed, name, seconds, limit, extra):
    """Films a walkthrough and compares what was written with the time of the match: pictures / 60 = seconds of sound = seconds in the journal."""
    target = os.path.join(out_folder(copy), name)
    shutil.rmtree(target, ignore_errors=True)
    os.makedirs(target)
    run = agent_run(copy, 'film', name, limit, ['-gz-film', target, '-qa-film', str(seconds)] + extra, (1280, 720), flags=('-gz-walkthrough', '-gz-seed', seed)).wait()
    good = show(run)
    pictures, rest = 0, b''
    path = os.path.join(target, 'film.mjpeg')
    if not os.path.exists(path):
        print('   no film was written')
        return False
    size = os.path.getsize(path)
    with open(path, 'rb') as file:
        for block in iter(lambda: file.read(1 << 20), b''):
            data = rest + block
            pictures += data.count(b'\xff\xd8\xff')  # inside a picture FF is never followed by D8
            rest = data[-2:]
    with open(os.path.join(target, 'film.wav'), 'rb') as file:
        head = file.read(4096)
        sound = os.path.getsize(file.name)
    at = head.index(b'fmt ')
    per_second = struct.unpack_from('<I', head, at + 16)[0]
    heard = (sound - head.index(b'data') - 8) / per_second
    times = [json.loads(line).get('t', 0) for line in open(run.shots + '.jsonl', encoding='utf-8') if line.strip().startswith('{')]
    seen = next((check['evidence'] for check in (run.result() or {}).get('checks', []) if check['ac'] == 'film'), {})
    # The recorder starts a little before the clock of the match and stops with the program, so the ends differ by the time it takes to quit.
    end = seen.get('matchAtTheEnd', 0)
    print('   %d pictures = %.2f s of film (%.0f MB), %.2f s of sound; the match stood at %.2f s when the check ended, its last line in the journal is of second %.2f' % (pictures, pictures / 60, size / 1048576, heard, end, max(times or [0])))
    print('   check: %s' % json.dumps(seen, ensure_ascii=False))
    same = abs(pictures / 60 - heard) <= 0.1
    whole = end > 0 and max(times or [0]) <= pictures / 60 + 0.05 and pictures / 60 >= end - 0.05
    print('   sound as long as the pictures: %s; nothing in the journal is later than the film: %s' % (same, whole))
    os.remove(path)
    return good and same and whole


def seeds(text):
    result = []
    for part in text.split(','):
        low, _, high = part.partition('-')
        result += range(int(low), int(high or low) + 1)
    return result


def urgent():
    """Work that cannot wait until a queued turn is over: each line of .tmp/qa/urgent.txt, "output | arguments", is done once before the next step. Lines written meanwhile follow."""
    path = os.path.join(QA, 'urgent.txt')
    while os.path.exists(path):
        os.replace(path, path + '.done')
        with open(path + '.done', encoding='utf-8') as file:
            lines = [line.strip() for line in file if '|' in line]
        for line in lines:
            target, _, arguments = line.partition('|')
            with open(os.path.join(ROOT, target.strip()), 'w', encoding='utf-8') as output:
                subprocess.run([sys.executable, '-I', os.path.abspath(__file__)] + shlex.split(arguments), cwd=ROOT, stdout=output, stderr=subprocess.STDOUT)


def together(path):
    """Every line "output | arguments" of a file at the same time, for work in which only the result counts and not the speed."""
    with open(path, encoding='utf-8') as file:
        lines = [line.strip() for line in file if '|' in line]
    running = []
    for line in lines:
        target, _, arguments = line.partition('|')
        output = open(os.path.join(ROOT, target.strip()), 'w', encoding='utf-8')
        running.append((target.strip(), output, subprocess.Popen([sys.executable, '-I', os.path.abspath(__file__)] + shlex.split(arguments), cwd=ROOT, stdout=output, stderr=subprocess.STDOUT)))
        time.sleep(4)
    good = True
    for target, output, process in running:
        code = process.wait()
        output.close()
        print('%s: exit %s' % (target, code))
        good &= code == 0
    return good


def by_itself(copy, seed, name, limit, extra):
    """One run of six bots as -gz-run plays it, and how far each stage came."""
    name = '%s-%s' % (name, seed)
    journal = fresh(os.path.join(out_folder(copy), name + '.jsonl'))
    run = Run(copy, name, ['-gz-run', '-gz-seed', seed, '-gz-speed', '8', '-gz-log', journal, '-gz-report', os.path.join(out_folder(copy), name + '.json')] + list(extra), limit, (640, 360), headless=True).wait()
    good = show(run)
    if not os.path.exists(journal):
        print('   FAIL run %s has left no journal' % seed)
        return False
    with open(journal, encoding='utf-8-sig') as file:
        events = [json.loads(line) for line in file if line.strip().endswith('}')]
    stages = []
    for e in events:
        if e['event'] == 'stageStarted':
            stages.append(dict(start=e, seen={}))
        elif stages:
            stages[-1]['seen'].setdefault(e['event'], e)
    for n, stage in enumerate(stages, 1):
        seen = stage['seen']
        at = lambda key: '%.0f' % seen[key]['t'] if key in seen else '-'
        last = seen.get('stageEnded') or seen.get('matchEnded') or {}
        print('   run %s stage %d %s-%s doors %s: gate %s s, breaker %s s, safe door %s s, end %s s %s' % (
            seed, n, stage['start'].get('first'), stage['start'].get('second'), stage['start'].get('doors'), at('gateActivated'), at('stageHold'), at('safeDoorOpened'), '%.0f' % last['t'] if last else '-', last.get('result', '')))
        # The last stage has no gate and no breaker.
        if 'gateActivated' in seen and 'stageHold' not in seen and last.get('result') != 'Lost':
            print('   FAIL the gate was opened and nobody came to the breaker')
            good = False
    return good and bool(stages)


def language_of_windows():
    """What a first start should choose (Client/Settings/WindowsLanguage.cs), asked here once more without the game: Vietnamese where Windows speaks it, writes its
    dates or is set to Vietnam, and on a Windows that was left in English and in the United States while its clock is that of Hanoi; English elsewhere."""
    import winreg
    kernel, name = ctypes.windll.kernel32, ctypes.create_unicode_buffer(85)
    kernel.GetUserDefaultLocaleName(name, 85)
    country, words, formats = kernel.GetUserGeoID(16), kernel.GetUserDefaultUILanguage() & 0x3FF, name.value.lower()
    with winreg.OpenKey(winreg.HKEY_LOCAL_MACHINE, r'SYSTEM\CurrentControlSet\Control\TimeZoneInformation') as key:
        zone = winreg.QueryValueEx(key, 'TimeZoneKeyName')[0].split('\0')[0]
    as_it_came = words == 0x09 and (country < 0 or country in (244, 39070)) and (not formats or formats.split('-')[0] == 'en')
    vietnamese = words == 0x2A or country == 251 or formats.split('-')[0] == 'vi' or as_it_came and zone == 'SE Asia Standard Time'
    return 'vi' if vietnamese else 'en', 'Windows speaks %#x, country %d, formats of %s, clock of %s' % (words, country, name.value, zone)


def version53(copy, parts, limit, extra, size):
    """Version 5.3: keys of one's own and a second language. Every start is one without a switch, because settings.json is what this is about."""
    path = os.path.join(QA, copy, 'settings.json')
    good = True

    def start(scenario, name, more=()):
        return show(agent_run(copy, scenario, name, limit, ['-qa-limit', str(int(limit - 60))] + list(more) + extra, size, flags=()).wait())

    def judge(what, ok, seen=''):
        print('   %s %s%s' % ('ok  ' if ok else 'FAIL', what, '' if ok else ': ' + str(seen)[:600]))
        return bool(ok)

    def kept():
        if not os.path.exists(path):
            return ''
        with open(path, encoding='utf-8') as file:
            return file.read()

    def lay(content):
        fresh(path)
        if content is not None:
            with open(path, 'w', encoding='utf-8', newline='') as file:
                file.write(content)

    if 'keys' in parts:
        lay(SETTINGS_51)
        good &= start('rebind', 'rebind')
        text = kept()
        with open(os.path.join(data_folder(copy), 'Managed', 'GameZombie.Client.dll'), 'rb') as file:
            actions = 21 if b'\0QuickWheelLogic\0' in file.read() else 20
        good &= judge('the keys of %d actions lie in settings.json, and the rest is as it was' % actions, text.count('=<') == actions and '"masterVolume": 55' in text, text)
        good &= start('rebindagain', 'rebind-again')
        good &= judge('back to the defaults is in the file too', '=<' not in kept(), kept())
    if 'tongue' in parts:
        lay(SETTINGS_51)
        good &= start('tongue', 'tongue')
        good &= judge('the language that was chosen last lies in settings.json', '"language": "en"' in kept(), kept())
    if 'starts' in parts:
        first, why = language_of_windows()
        print('   ' + why + ': a first start has to be in ' + first)
        speaking = lambda name: SETTINGS_51.replace('{', '{ "language": "%s",' % name, 1)
        for name, content, wanted in (('first', None, first), ('from51', SETTINGS_51, 'vi'), ('english', speaking('en'), 'en'), ('odd', speaking('fr'), 'vi'), ('broken', '{ "language": ', 'vi'), ('asked', speaking('vi'), 'en')):
            lay(content)
            good &= start('tonguestart', 'start-' + name, ['-qa-kind', name, '-qa-expect', wanted] + (['-gz-language', 'en'] if name == 'asked' else []))
            after = kept()
            if name in ('from51', 'english', 'odd', 'asked'):
                good &= judge(name + ': the other settings are still in the file', all(part in after for part in ('"masterVolume": 55', '"micMode": "hold"', '"motionBlur": true')), after)
            if name == 'asked':
                good &= judge('the switch -gz-language is for one start and does not get into the file', '"language": "en"' not in after, after)
    fresh(path)
    return good


def main():
    sys.stdout.reconfigure(encoding='utf-8', errors='replace')
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument('action')
    parser.add_argument('rest', nargs='*')
    parser.add_argument('--seeds', default=None)
    parser.add_argument('--weapon', default=None)
    parser.add_argument('--size', default='1920x1080', help='window; full = the whole screen, as a person plays')
    parser.add_argument('--name', default=None)
    parser.add_argument('--minutes', type=float, default=None)
    parser.add_argument('--limit', type=float, default=None, help='seconds until the game is stopped')
    parser.add_argument('--variants', default=None, help='file with one variant per line: name | changed values | pace | who; see tools/qa/agent/QaBots.cs')
    parser.add_argument('--window', action='store_true', help='bots: with a picture')
    parser.add_argument('--parts', default=None, help='code-of-today: which assemblies, in the order they need each other; usually Sim,Host,Client')
    parser.add_argument('--talk', default=None, help='net6: everybody speaks all the time, for example synth:-20')
    parser.add_argument('--extra', default='', help='more arguments for the game, separated by spaces')
    options = parser.parse_args()
    if options.action in ('soak', 'tour', 'suite', 'walk'):
        urgent()
    size = None if options.size == 'full' else tuple(int(n) for n in options.size.split('x'))
    extra = options.extra.split()
    rest, action = options.rest, options.action
    copy = rest[0] if rest else None
    folder = out_folder(copy) if copy and action not in ('prepare', 'rules-of-today', 'code-of-today', 'twin', 'together', 'compare', 'same') else None
    good = True
    if action == 'prepare':
        prepare(rest[0], rest[1])
    elif action == 'together':
        good = together(rest[0])
    elif action == 'rules-of-today':
        linked(rest[0], rest[1], rest[2] if len(rest) > 2 else None)
    elif action == 'code-of-today':
        linked(rest[0], rest[1], rest[2] if len(rest) > 2 else None, parts=('Sim', 'Host', 'Client') if options.parts is None else tuple(options.parts.split(',')))
    elif action == 'twin':
        linked(rest[0], rest[1], parts=())
    elif action == 'agent':
        compile_agent(copy, rest[1] if len(rest) > 1 else None)
        inject(copy)
    elif action == 'assets':
        assets()
    elif action == 'sheet':
        sheet(copy, rest[1], rest[2] if len(rest) > 2 else '')
    elif action == 'compare':
        compare(rest[0], rest[1], rest[2] if len(rest) > 2 else '')
    elif action == 'same':
        good = same_matches(rest[0], rest[1])
    elif action == 'suite':
        scenarios = rest[1] if len(rest) > 1 else SUITE
        name = options.name or ('suite' if len(rest) < 2 else scenarios.replace(',', '-'))
        if options.size != '1920x1080':
            extra += ['-qa-sizes', options.size]  # only the size it was started with, as a player with a small screen has it
        # The PlayMode tests press the buttons of a player: with a switch of the automated modes the menu has no runs and nothing is kept.
        run = agent_run(copy, scenarios, name, options.limit or 3000, extra, size, **({'flags': ()} if scenarios == 'tests' else {})).wait()
        good = show(run)
        data = run.result()
        if data and 'replay' in data['scenarios']:
            good &= judge_replay(copy, name)
        if data and 'credits' in data['scenarios']:
            good &= judge_credits(copy, data['scenarios']['credits'].get('lines', []))
    elif action == 'player':
        settings = fresh(os.path.join(QA, copy, 'settings.json'))
        first = options.name or 'player'
        run = agent_run(copy, 'player', first, options.limit or 600, extra, size, flags=()).wait()
        good = show(run)
        print('   ' + json.dumps((run.result() or {}).get('scenarios', {}).get('player', {}), ensure_ascii=False)[:1200])
        damaged = '{\n  "mouseSensitivity": "fast",\n  "masterVolume": 500,\n  "reduceFlashes": true,\n  "primaryWeapon": "shotgun",\n  "qualityTier": "low",\n  "brightness": -2'
        for name in ('stored', 'damaged'):
            if name == 'damaged':
                with open(settings, 'w', encoding='utf-8') as file:
                    file.write(damaged)
            saved = open(settings, encoding='utf-8').read() if os.path.exists(settings) else None
            if name == 'stored' and saved:
                print('   the first start on this machine chose the tier %s' % json.loads(saved).get('qualityTier'))
            run = agent_run(copy, 'stored', first + '-' + name, options.limit or 300, extra, size, flags=()).wait()
            good &= show(run)
            seen = (run.result() or {}).get('scenarios', {}).get('stored', {})
            print('   ' + json.dumps(seen, ensure_ascii=False)[:900])
            if name == 'stored':
                same = saved is not None and seen.get('settings') == saved
                print('   the second start has the settings of the first one: %s' % same)
                good &= same
        # The file of somebody who played build 4, with nothing left at its default. What build 5 added is missing in it.
        old = {'mouseSensitivity': 1.7, 'masterVolume': 35, 'micMode': 'off', 'micDevice': '', 'micThreshold': 44, 'micHintShown': True, 'reduceFlashes': True, 'reduceCameraShake': True, 'primaryWeapon': 'shotgun',
               'flashlight': False, 'qualityTier': 'low', 'brightness': 65, 'reduceGore': True, 'playerName': 'Khách 4', 'lastAddress': '192.168.1.20', 'specialsLearned': 6}
        with open(settings, 'w', encoding='utf-8') as file:
            json.dump(old, file, ensure_ascii=False, indent=2)
        run = agent_run(copy, 'stored', first + '-old', options.limit or 300, extra, size, flags=()).wait()
        good &= show(run)
        seen = json.loads((run.result() or {}).get('scenarios', {}).get('stored', {}).get('settings') or '{}')
        lost = {key: [value, seen.get(key)] for key, value in old.items() if seen.get(key) != value}
        print('   settings of build 4 that were not kept: %s; new since then: %s' % (lost or 'none', {key: value for key, value in seen.items() if key not in old}))
        good &= bool(seen) and not lost
        fresh(settings)
    elif action == 'config':
        # Without a switch of the tour, or the menu would offer no runs.
        name = options.name or 'config'
        run = agent_run(copy, 'config', name, options.limit or 400, extra, size, flags=()).wait()
        good = show(run)
        seen = (run.result() or {}).get('scenarios', {}).get('config', {})
        for key, value in seen.get('switches', {}).items():
            print('   %-22s %s' % (key, ', '.join(value) if isinstance(value, list) else value))
        print('   scenes: ' + ', '.join(seen.get('scenes', [])))
        print('   %s numbers, not as in the code: %d' % (seen.get('numbers'), len(seen.get('not as in the code', []))))
        for line in seen.get('not as in the code', []):
            print('      ' + line)
    elif action == 'trip':
        # As a player starts it: settings.json and run.json lie beside the game.
        files = [os.path.join(QA, copy, name) for name in ('settings.json', 'run.json', 'run.json.qa')]
        for path in files:
            fresh(path)
        name = options.name or 'trip'
        for scenario in ('trip', 'tripagain'):
            log = ['-gz-log', fresh(os.path.join(folder, name + ('' if scenario == 'trip' else '-again') + '.jsonl'))]
            run = agent_run(copy, scenario, name if scenario == 'trip' else name + '-again', options.limit or 1800, log + ['-qa-limit', '1700'] + extra, size, flags=()).wait()
            good &= show(run)
            if scenario == 'trip' and os.path.exists(files[2]):
                shutil.copy2(files[2], os.path.join(folder, 'kept-run.json'))
        for path in files:
            fresh(path)
    elif action == 'trips':
        name = options.name or 'trips'
        # Not <name>.jsonl, which is the journal of the game itself.
        journal = fresh(os.path.join(folder, name + '-runs.jsonl'))
        run = agent_run(copy, 'trips', name, options.limit or 7000, ['-qa-seeds', options.seeds or '1-30', '-qa-journal', journal, '-qa-limit', '6900'] + extra, (640, 360), headless=not options.window).wait()
        good = show(run)
        print('   ' + json.dumps({k: v for k, v in (run.result() or {}).get('scenarios', {}).get('trips', {}).items()}, ensure_ascii=False)[:900])
        if os.path.exists(journal):
            sys.stdout.flush()
            good &= subprocess.run([sys.executable, '-I', os.path.join(ROOT, 'tools', 'qa', 'trips.py'), journal, '--runs', '--kinds'], cwd=ROOT).returncode == 0
    elif action == 'auto':
        # Whole runs by the game's own clock and its own Update, without the agent: what is stepped by hand can hide or invent things.
        for seed in (options.seeds or '2').split(','):
            good &= by_itself(copy, seed, options.name or 'auto', options.limit or 600, extra)
    elif action == 'trip2':
        good = trip2(copy, extra)
    elif action == 'idle2':
        good = idle2(copy, extra)
    elif action == 'host2':
        good = host_and_guest(copy, extra, 27070, 'host2', 'handing', 'inheriting', 1100)
    elif action == 'code2':
        good = code2(copy, extra)
    elif action == 'mean2':
        good = host_and_guest(copy, extra, 27064, 'mean2', 'robbed', 'mean', 420)
    elif action == 'nights':
        good = nights(copy, (rest[1] if len(rest) > 1 else 'upgrade,nights,daily,profile').split(','), options.limit or 1800, extra, size)
    elif action == 'version53':
        good = version53(copy, (rest[1] if len(rest) > 1 else 'keys,tongue,starts').split(','), options.limit or 1500, extra, size)
    elif action == 'walk':
        seed = options.seeds or '1'
        name = options.name or 'walk-' + (options.weapon or 'rifle') + '-' + seed
        args = ['-gz-walkthrough', '-gz-seed', seed, '-gz-shots', os.path.join(folder, name)] + (['-gz-weapon', options.weapon] if options.weapon else [])
        run = monitored(copy, name, args + extra, options.limit or 1000, size).wait()
        good = show(run)
        print('   ' + json.dumps({k: v for k, v in (run.result() or {}).items() if k != 'reached'}, ensure_ascii=False)[:1500])
        good &= show_monitor(copy, name)
        balance([os.path.join(folder, name + '.jsonl')])
    elif action == 'film':
        good = film(copy, options.seeds or '5', options.name or 'film', (options.minutes or 1 / 3) * 60, options.limit or 900, extra)
    elif action == 'tour':
        seed = options.seeds or '1'
        name = options.name or 'tour-' + seed
        run = Run(copy, name, ['-gz-uitour', '-gz-seed', seed, '-gz-shots', os.path.join(folder, name), '-gz-report', os.path.join(folder, name + '.json')] + extra, options.limit or 1300, size).wait()
        good = show(run)
        data = run.result() or {}
        print('   passed %d, failed %s, results %s' % (len(data.get('passed', [])), data.get('failed'), data.get('results')))
    elif action == 'bots':
        name = options.name or 'bots'
        for old in os.listdir(folder):
            if old.startswith(name + '-') and old.endswith('.jsonl'):
                os.remove(os.path.join(folder, old))
        args = ['-qa-seeds', options.seeds or '1-12', '-qa-journal', os.path.join(folder, name), '-qa-limit', '7000'] + (['-qa-variants', os.path.abspath(options.variants)] if options.variants else [])
        run = agent_run(copy, 'bots', name, options.limit or 7000, args + extra, (640, 360), headless=not options.window).wait()
        good = show(run)
        for variant in (run.result() or {}).get('scenarios', {}).get('bots', {}).get('variants', []):
            print('-- %s | %s | pace %s | who %s' % (variant['name'], variant['set'], variant['pace'], variant['idle']))
            show_matches(variant['matches'])
        if run.result() and '"rogue"' in open(run.report, encoding='utf-8').read():
            sys.stdout.flush()
            subprocess.run([sys.executable, '-I', os.path.join(ROOT, 'tools', 'qa', 'rogue.py'), run.report, '--cards'], cwd=ROOT)
        balance(sorted(os.path.join(folder, f) for f in os.listdir(folder) if f.startswith(name + '-') and f.endswith('.jsonl')))
    elif action in ('soak', 'memory'):
        minutes = options.minutes or (30 if action == 'memory' else 5)
        names = [action + '-' + str(seed) for seed in seeds(options.seeds or ('1' if action == 'memory' else '1-3'))]
        # Our own watcher keeps lists of its own, so it stays away when the memory is measured.
        start = (lambda name, args: Run(copy, name, args + ['-gz-report', os.path.join(folder, name + '.json')], minutes * 60 + 600, size)) if action == 'memory' else \
            (lambda name, args: monitored(copy, name, args, minutes * 60 + 400, size))
        runs = [start(name, ['-gz-autoplay', '-gz-seed', name.split('-')[1], '-gz-duration', str(int(minutes * 60))] + extra) for name in names]
        for run in runs:
            run.wait()
        for run in runs:
            good &= show(run) and (action == 'memory' or show_monitor(copy, run.name))
            report = run.result()
            if not report:
                continue
            samples = report['memory']
            print('   %.0f s, %d matches, %d errors' % (report['seconds'], report['matches'], report['errors']))
            print('   memory in MB (managed/process): ' + ', '.join('%d:%02d %.1f/%.0f' % (s['seconds'] // 60, s['seconds'] % 60, s['managedUsedBytes'] / 1048576, s['processUsedBytes'] / 1048576) for s in samples))
            if action == 'memory' and samples:
                # The clock of the game starts later than the process.
                late = run.seconds - report['seconds']
                private = [{'seconds': t - late, 'privateBytes': mb * 1048576, 'workingSetBytes': ws * 1048576} for t, mb, ws in run.memory if t >= late and t - late <= report['seconds']]
                print('   private bytes in MB: ' + ', '.join('%d %.0f' % (s['seconds'] // 60, s['privateBytes'] / 1048576) for s in private[::6]))
                with open(os.path.join(folder, run.name + '-process.json'), 'w', encoding='utf-8') as file:
                    json.dump(private, file)
                # The first match loads what later matches use again, so growth is also counted from its end (lead, 17:09).
                loaded = report['results'][0]['seconds'] + 60 if report['results'] else 300
                for key, values in (('managedUsedBytes', samples), ('privateBytes', private)):
                    values = [s for s in values if s[key] > 0]
                    if not values:
                        print('   AC-28 %s: not measured' % key)
                        good = False
                        continue
                    last = values[-1]['seconds']
                    at = lambda second: min(values, key=lambda s: abs(s['seconds'] - second))[key] / 1048576
                    mean_of = lambda low, high: statistics.mean([s[key] for s in values if low <= s['seconds'] <= high] or [min(values, key=lambda s: abs(s['seconds'] - low))[key]]) / 1048576
                    literal = 100 * (at(last) / at(300) - 1)
                    early, late_mean = mean_of(loaded, loaded + 240), mean_of(last - 240, last)
                    after = 100 * (late_mean / early - 1)
                    print('   AC-28 %s: minute 5 to the end %.1f to %.1f MB = %+.1f %%; four minutes after the first match (from %.0f s) to the last four minutes %.1f to %.1f MB = %+.1f %%' % (
                        key, at(300), at(last), literal, loaded, early, late_mean, after))
                    good &= after <= 10
    elif action == 'perf':
        target = os.path.join(folder, 'perf')
        os.makedirs(target, exist_ok=True)
        for view in rest[1:] or ('market-wide', 'horde-close', 'holdout'):
            path = os.path.join(target, view + '-1.json')
            run = Run(copy, 'perf-' + view, ['-gz-perf', '-gz-view', view, '-gz-seed', '1', '-gz-duration', '70', '-gz-quality', 'high', '-gz-report', fresh(path)] + extra, options.limit or 400, report=path).wait()
            good &= run.code == 0
            r = run.result() or {}
            print('== %s: exit %s after %.0f s' % (run.name, run.code, run.seconds))
            print('   ' + ', '.join('%s %s' % (k, round(r[k], 2) if isinstance(r[k], float) else r[k]) for k in (
                'valid', 'invalidReason', 'avgFps', 'low1PercentFps', 'avgFpsNoExternal', 'cpuMsAvg', 'cpuRenderThreadMsAvg', 'gpuMsAvg', 'simMsAvg', 'simMsMax', 'frameMsMax', 'minAliveZombies',
                'huntingZombiesAvg', 'drawCalls', 'triangles', 'gfxMemoryMB', 'gcAllocBytesPerFrame', 'droppedTicks', 'otherCpuPercentAvg', 'availableRamMBMin', 'renderScale', 'errors') if k in r))
            for line, count in run.trouble().most_common(6):
                print('   log %dx: %s' % (count, line))
    elif action == 'net6':
        good = net6(copy, int((options.minutes or 1.5) * 60), rest[1] if len(rest) > 1 else '', int(rest[2]) if len(rest) > 2 else 6, talk=options.talk)
    elif action == 'voice':
        good = voice2(copy, rest[1] if len(rest) > 1 else None, extra)
    elif action == 'lamp':
        good = lamp(copy, options.limit or 600, extra, size)
    elif action == 'hitches':
        for cold in ([True, False] if len(rest) < 2 else [rest[1] == 'cold']):
            good &= hitches(copy, options.seeds or '1', (options.minutes or 1.25) * 60, cold, options.weapon or 'rifle', options.name) is not None
    elif action == 'rainroad':
        good = rain_road(copy, int(rest[1]) if len(rest) > 1 else 2, extra)
    elif action == 'quiet':
        good = quiet(copy, options.minutes or 35)
    elif action == 'hordecalls':
        name = options.name or 'hordecalls'
        run = Run(copy, name, ['-gz-perf', '-gz-view', 'horde-close', '-gz-seed', options.seeds or '1', '-gz-duration', '70', '-gz-quality', 'high', '-gz-report', fresh(os.path.join(folder, name + '-perf.json')),
                               '-gz-shots', os.path.join(folder, name), '-qa', 'hordecalls', '-qa-out', os.path.join(folder, name + '.json')] + extra, options.limit or 400).wait()
        good = show(run)
        print('   ' + json.dumps((run.result() or {}).get('scenarios', {}).get('hordecalls', {}), ensure_ascii=False)[:600])
    elif action == 'balance':
        balance([p if os.path.exists(p) else os.path.join(folder, p) for p in rest[1:]])
    else:
        parser.error('unknown action ' + action)
    print('PASS' if good else 'FAIL')
    return 0 if good else 1


if __name__ == '__main__':
    sys.exit(main())
