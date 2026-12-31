"""Build the Gregorian fields and integral cardinal rules from CLDR JSON 48.

From the repository root run python3 tools/unicode/generate_locales.py CORE DATES NUMBERS
with the extracted package directories of cldr-core, cldr-dates-full and cldr-numbers-full 48.0.0.
The generated data is included in the package even when .NET's ICU support is off.
"""
import json
from pathlib import Path
import re
import sys

core, dates, numbers = map(Path, sys.argv[1:])
for package in (core, dates, numbers):
    if json.loads((package / 'package.json').read_text())['version'] != '48.0.0':
        raise ValueError(f'Expected CLDR 48.0.0 in {package}')


def supplemental(key, file=None):
    return json.loads((core / 'supplemental' / ((file or key) + '.json')).read_text())['supplemental'][key]


def literal(s):
    return json.dumps(s, ensure_ascii=False).replace('\u2028', '\\u2028').replace('\u2029', '\\u2029')


def group(values):
    groups = {}
    for k, v in sorted(values.items()):
        groups.setdefault(v, []).append(k)
    return groups


def cases(rows, indent='        '):
    for value, labels in group(rows).items():
        for k in range(0, len(labels), 8):
            piece = ' or '.join(map(literal, labels[k:k+8]))
            yield indent + piece + (' or' if k + 8 < len(labels) else f' => {value},')


def method(name, rows, fallback='null', kind='string?'):
    return [f'    internal static {kind} {name}(string tag) => tag switch', '    {',
            *cases(rows), f'        _ => {fallback},', '    };', '']


def pattern(value):
    # Keep Gregorian years unambiguous. Month names in a heading use the stand-alone form.
    if isinstance(value, dict):
        value = value['_value']
    def field(match):
        token = match.group()
        return {'E': 'dddd', 'c': 'dddd', 'G': '', 'y': 'yyyy', 'Y': 'yyyy', 'L': 'M' * len(token),
                'B': 'tt', 'a': 'tt', 'K': 'h'}.get(token[0], token)
    return re.sub(r"'[^']*'|([a-zA-Z])\1*", field, value).replace('\u202f', ' ').replace('  ', ' ').strip()


def unless(value, derived):
    """A pattern, or nothing where UiDateFormats derives the same one."""
    return '' if value == derived else value


def seconds(time):
    # The seconds follow the minutes after what separates those from the hours.
    return re.sub(r'(.)mm', r'\1mm\1ss', time, count=1)


def join(parts, char='|'):
    assert all(char not in item for item in parts)
    return char.join(parts)


def names(parent, width, form='stand-alone'):
    values = list(parent[form][width].values())
    assert len(values) in (7, 12)
    return join(values, '~')


labels, patterns, numeric, fields_of = {}, {}, {}, {}
for path in sorted((dates / 'main').glob('*/ca-gregorian.json')):
    tag = path.parent.name
    source = json.loads(path.read_text())['main'][tag]['dates']['calendars']['gregorian']
    months, days = source['months'], source['days']
    period = source['dayPeriods']['format']['abbreviated']
    mn = [names(months, key) for key in ('wide', 'abbreviated')]
    form = [names(months, key, 'format') for key in ('wide', 'abbreviated')]
    fields = mn + [s if s != base else '' for s, base in zip(form, mn)]
    fields += [names(days, key) for key in ('wide', 'abbreviated', 'short', 'narrow')]
    labels[tag] = literal(join(fields + [period['am'], period['pm']]))
    df = source['dateFormats']
    available = source['dateTimeFormats']['availableFormats']
    keys = ('yMMMM', 'yMMMd', 'hm', 'Hm', 'MMMMd', 'MMMd', 'yMMM', 'hms', 'Hms')
    month, date, twelve, full, day, short_day, short_month, twelve_seconds, full_seconds = (
        pattern(available[key]) for key in keys)
    patterns[tag] = literal(join([pattern(df['full']), pattern(df['long']), month, date, twelve, full, day,
                                  unless(short_day, day.replace('MMMM', 'MMM')),
                                  unless(short_month, month.replace('MMMM', 'MMM')),
                                  # A 12-hour time says which half of the day it is.
                                  unless(twelve_seconds, seconds(twelve)) if 't' in twelve_seconds else '',
                                  unless(full_seconds, seconds(full))]))
    numeric[tag] = literal(pattern(df['short']))
    parts = json.loads(path.with_name('dateFields.json').read_text())['main'][tag]['dates']['fields']
    fields_of[tag] = literal(join([parts[key]['displayName']
                                   for key in ('year', 'month', 'day', 'hour', 'minute', 'dayperiod')]))

systems = supplemental('numberingSystems')
digits, separators, compact = {}, {}, {}


def sizes(number):
    """The digits in the last group and in the others: 33, 32 where they are counted in lakhs and crores."""
    groups = re.search(r'[#0,]+', number.split(';')[0]).group().split(',')
    return f'{len(groups[-1])}{len(groups[-2]) if len(groups) > 2 else len(groups[-1])}'


def percent(number):
    """NumberFormatInfo's PercentPositivePattern and PercentNegativePattern."""
    positive, _, negative = re.sub(r'[\u00a0\u202f]', ' ', re.sub(r'[#0,]+', 'n', number)).partition(';')
    return (f"{['n %', 'n%', '%n', '% n'].index(positive)}"
            f"{['-n %', '-n%', '-%n', '%-n', '%n-', 'n-%', 'n%-', '-% n', 'n %-', '% n-', '% -n'].index(negative or '-' + positive):x}")


def short_forms(formats):
    """The units of large numbers: '3:0K|6:0M', the power of ten a unit starts at, '/' and the one it counts where they
    differ, and what is written about the number, with the forms of a plural category after '~' where they differ."""
    units, previous = [], None
    for power in range(3, 15):
        forms = {key.split('-')[-1]: value.split(';')[0] for key, value in formats.items()
                 if key.startswith(f'1{"0" * power}-')}
        zeros = forms['other'].count('0')
        # A pattern without a unit writes the number itself.
        unit = power - zeros + 1 if forms['other'] != '0' else 0
        texts = {key: re.sub('0+', '0', value.replace("'", '')) for key, value in forms.items()}
        text = texts['other'] + ''.join(f'~{key}={value}' for key, value in texts.items()
                                       if value not in ('0', texts['other']))
        if (unit, text) != previous:
            units.append(f'{power}{f"/{unit}" if unit != power else ""}:{text}')
        previous = unit, text
    return join(units)


for path in sorted((numbers / 'main').glob('*/numbers.json')):
    tag = path.parent.name
    source = json.loads(path.read_text())['main'][tag]['numbers']
    system = source['defaultNumberingSystem']
    digits[tag] = literal(systems[system]['_digits'])
    symbols = source['symbols-numberSystem-' + system]
    kind = '-numberSystem-' + system
    separators[tag] = literal(join([symbols['decimal'], symbols['group'], symbols['minusSign'], symbols['percentSign'],
                                    sizes(source['decimalFormats' + kind]['standard'])
                                    + sizes(source['percentFormats' + kind]['standard'])
                                    + sizes(source['currencyFormats' + kind]['standard'])
                                    + percent(source['percentFormats' + kind]['standard'])
                                    + source['minimumGroupingDigits']]))
    compact[tag] = literal(short_forms(source['decimalFormats' + kind]['short']['decimalFormat']))

likely = supplemental('likelySubtags')
languages = {k.split('-')[0] for k in labels}
territories, scripts, rtl = {}, {}, {}
for tag, full in likely.items():
    lang, script, territory = full.split('-')
    if lang not in languages or tag.startswith('und') or tag.split('-')[0] != lang:
        continue
    if tag == lang or tag == f'{lang}-{script}':
        territories[tag] = literal(territory)
    if tag == lang or tag == f'{lang}-{territory}':
        scripts[tag] = literal(f'{lang}-{script}')
    if tag == lang and script in ('Arab', 'Hebr', 'Thaa', 'Nkoo', 'Syrc', 'Adlm', 'Rohg'):
        rtl[tag] = 'true'

week = {k: {'sun': '0', 'fri': '5', 'sat': '6'}[v] for k, v in supplemental('weekData')['firstDay'].items()
        if v != 'mon' and '-' not in k}
twelve = {k: 'true' if v['_preferred'] in ('h', 'K') else 'false'
          for k, v in supplemental('timeData').items() if '-' in k or v['_preferred'] in ('h', 'K')}
header = ['// <auto-generated/>', '// Unicode CLDR 48.0.0, Unicode-3.0. See tools/unicode/generate_locales.py.',
          '#nullable enable', '', 'namespace Fuju;', '', 'internal static partial class LocaleData', '{']
data = header + method('Names', labels) + method('Patterns', patterns) + method('Numeric', numeric)
data += method('Digits', {tag: value for tag, value in digits.items()
                          if '-' not in tag or value != digits.get(tag.rsplit('-', 1)[0])})
data += method('Fields', {tag: value for tag, value in fields_of.items()
                         if '-' not in tag or value != fields_of.get(tag.rsplit('-', 1)[0])})
for name, rows in ('Separators', separators), ('Compact', compact):
    data += method(name, {tag: value for tag, value in rows.items()
                          if '-' not in tag or value != rows.get(tag.rsplit('-', 1)[0])})
data += method('Territory', territories) + method('Script', scripts) + method('RtlLanguage', rtl, 'false', 'bool')
data += method('FirstDay', week, '1', 'int') + method('TwelveHours', twelve, 'null', 'bool?')


def comparison(text):
    # The generator accepts integer quantities. There is no decimal fraction or compact exponent.
    operand, test, ranges = re.fullmatch(r'([niftev](?: % \d+)?) (!?=) ([\d.,]+)', text).groups()
    if operand[0] not in 'ni':
        return any(contains(0, part) for part in ranges.split(',')) == (test == '=')
    expression = 'n' + operand[1:]
    options = [part if '..' not in part else '>= ' + part.replace('..', ' and <= ') for part in ranges.split(',')]
    return f"{expression} is {'not ' if test == '!=' else ''}({' or '.join(options)})"


def contains(n, part):
    bounds = part.split('..')
    return int(bounds[0]) <= n <= int(bounds[-1])


def condition(rule):
    terms = []
    for term in rule.split('@')[0].strip().split(' or '):
        tests = [comparison(test) for test in term.split(' and ')]
        if False in tests:
            continue
        rest = [test for test in tests if test is not True]
        if not rest:
            return 'true'
        terms.append(' && '.join(rest))
    return ' || '.join(terms)


rules = {}
for tag, entries in supplemental('plurals-type-cardinal', 'plurals').items():
    expression = ''
    for key, rule in entries.items():
        if key.endswith('-other'):
            continue
        if test := condition(rule):
            expression += test + ' ? ' + literal(key.split('-')[-1]) + ' : '
    if expression:
        rules[tag] = expression + '"other"'
data.extend(['    internal static string Cardinal(string tag, long n) => tag switch', '    {',
             *cases(rules), '        _ => "other",', '    };', '}', ''])
Path('src/Fuju/Localization/LocaleData.g.cs').write_text('\n'.join(data), encoding='utf-8')
