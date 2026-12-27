"""
Puts the English subtitles from english.txt into lines.json, as "en" right after "text".
    python -X utf8 -I tools/audio/voice/add_english.py [lines.json] [target]
Run it again after any change to either file: it keeps everything else in lines.json as it is. Exits with 1 when a line has no
English, when English names a line that is not there, or when a subtitle needs more than two lines of 42 letters.
"""
import io, json, os, sys

HERE = os.path.dirname(os.path.abspath(__file__))
MOST = 2 * 42


def read(path):
    english = {}
    for number, row in enumerate(io.open(path, encoding='utf-8').read().splitlines(), 1):
        if not row.strip():
            continue
        name, bar, text = row.partition('|')
        if not bar or not text.strip() or name in english:
            sys.exit(f'{path}:{number}: {row}')
        english[name] = text.strip()
    return english


def main():
    source = sys.argv[1] if len(sys.argv) > 1 else os.path.join(HERE, 'lines.json')
    target = sys.argv[2] if len(sys.argv) > 2 else source
    english = read(os.path.join(HERE, 'english.txt'))
    raw = io.open(source, encoding='utf-8', newline='').read()
    lines = json.loads(raw)
    wrong = [f'{line["id"]}: no English' for line in lines if line['id'] not in english]
    wrong += [f'{name}: not in {source}' for name in sorted(set(english) - {line['id'] for line in lines})]
    wrong += [f'{name}: {len(text)} letters' for name, text in english.items() if len(text) > MOST]
    out = []
    for line in lines:
        new = {}
        for key, value in line.items():
            if key != 'en':
                new[key] = value
            if key == 'text' and line['id'] in english:
                new['en'] = english[line['id']]
        out.append(new)
    # One line of the file for every line of speech, as it was.
    text = '[\n' + ',\n'.join(json.dumps(line, ensure_ascii=False) for line in out) + '\n]\n'
    io.open(target, 'w', encoding='utf-8', newline='').write(text.replace('\n', '\r\n') if '\r\n' in raw else text)
    print(f'{len(out)} lines, {sum("en" in line for line in out)} with English, longest {max(map(len, english.values()))} letters')
    for row in wrong:
        print('WRONG', row)
    return 1 if wrong else 0


if __name__ == '__main__':
    sys.exit(main())
