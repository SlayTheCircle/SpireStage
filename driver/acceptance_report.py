"""Evidence-based result classification and incremental batch reports."""
import json
import re
from run_configuration import matches_run


def protocol_rows(path):
    if not path.exists():
        return []
    rows = []
    for index, line in enumerate(path.read_text().splitlines(), 1):
        if not line.strip():
            continue
        try:
            rows.append(json.loads(line))
        except json.JSONDecodeError:
            rows.append({'request': {'cmd': 'unknown'}, 'response': None,
                         'transport_error': f'incomplete/invalid protocol log at line {index}'})
    return rows


def classify(phase, directory, returncode, timed_out, host_exit, *, expected_run=None):
    rows = protocol_rows(directory / 'protocol.jsonl')
    errors = [r for r in rows if (r.get('response') or {}).get('type') == 'error' or r.get('transport_error')]
    metadata = {'exit_code': returncode, 'requests': len(rows), 'protocol_errors': len(errors),
                'recovery_requests': sum(r['request']['cmd'].startswith('debug_') or r['request']['cmd'] in ('load_checkpoint', 'give_rewards') for r in rows)}
    native_game_over = None
    last = {}
    if rows:
        last = next((r['response'] for r in reversed(rows) if (r.get('response') or {}).get('type') == 'state'), {})
        metadata['last_state'] = {k: last.get(k) for k in ('status', 'act', 'floor', 'overlay_type')}
        metadata['run'] = last.get('run')
        native_game_over = last.get('game_over')
    result_file = directory / 'result.json'
    if phase == 'mechanics' and result_file.exists():
        metadata.update(json.loads(result_file.read_text()))
    output = (directory / 'driver.log').read_text() if (directory / 'driver.log').exists() else ''
    if phase == 'ordinary':
        for line in output.splitlines():
            if line.startswith('{'):
                result = json.loads(line)
                native_result = ('victory' if native_game_over.get('victory') else 'defeat') if native_game_over else None
                if (native_result and result.get('result') == native_result
                        and (expected_run is None or result.get('run') == last.get('run'))):
                    metadata['game_result'] = {k: result.get(k) for k in ('result', 'seed', 'run', 'act', 'floor', 'elapsed_s')}
    fixture_passed = metadata.get('passed', False)
    metadata['passed'] = False
    if phase == 'ordinary' and metadata['recovery_requests']:
        category = 'driver_error'
    elif host_exit not in (None, 0):
        category = 'host_crash'
    elif timed_out:
        category = 'timeout'
    elif errors:
        # Only attribute ownership when the response stack supplies a frame.
        stack = (errors[-1].get('response') or {}).get('stack_trace', '')
        frame = re.search(r'\bat (Sts2Harness|(?:Dehya|Navia|Charlotte|Cyno|Ayaka|Linnea|Varka)Mod)\.', stack)
        category = ('harness_error' if frame[1] == 'Sts2Harness' else 'mod_error') if frame else 'unclassified_failure'
        metadata['failed_request'] = errors[-1]
    elif phase == 'ordinary' and expected_run is not None and any(
            not matches_run((row.get('response') or {}).get('run'), expected_run)
            for row in rows if (row.get('response') or {}).get('type') == 'state'):
        category = 'driver_error'
        metadata['error'] = f'native run does not match requested {expected_run}'
    elif returncode == 0 and (fixture_passed or phase == 'ordinary' and metadata.get('game_result')):
        category = 'pass'
        metadata['passed'] = True
    elif 'unsupported screen:' in output or 'run time/floor limit reached' in output:
        category = 'driver_limit'
    elif 'unchanged state for 90s' in output:
        category = 'stalled'
    else:
        category = 'check_failure' if phase == 'mechanics' and result_file.exists() else 'unclassified_failure'
    metadata['category'] = category
    metadata['passed'] = category == 'pass'
    return metadata


def write_report(directory, report):
    # Persist after every character, so interruption retains completed evidence.
    temporary = directory / 'report.json.tmp'
    temporary.write_text(json.dumps(report, ensure_ascii=False, indent=2) + '\n')
    temporary.replace(directory / 'report.json')
    versions = sorted({x['ping']['game_version'] for x in report['characters'] if x.get('ping')})
    lines = ['# Character acceptance', '', f"Status: {report['status']}",
             f"Game: {', '.join(versions) or 'not observed'}; seed prefix: {report.get('seed_prefix', '')}",
             f"Ordinary run: {report.get('ordinary_run', {})}; isolated character mechanics: Standard A0.",
             'Exact installed package manifests and DLL/PCK hashes: report.json.', '',
             '| Character | Mechanics | Ordinary | Host exit | Result |',
             '|---|---|---|---|---|']
    completed = {x['character']: x for x in report['characters']}
    for character in report.get('requested_characters', list(completed)):
        item = completed.get(character, {'character': character, 'category': 'not_run'})
        phases = item.get('phases', {})
        ordinary = phases.get('ordinary', {})
        outcome = ordinary.get('game_result')
        label = ordinary.get('category', 'not_run')
        if outcome:
            label += f" / {outcome['result']} A{outcome['act']} F{outcome['floor']}"
        cells = [f"[{item['character']}]({item['character']}/)", phases.get('mechanics', {}).get('category', 'not_run'),
                 label, str(item.get('host', {}).get('exit_code')),
                 item['category']]
        lines.append('| ' + ' | '.join(cells) + ' |')
    lines += ['', 'Each character has host.log, separate mechanics/ordinary protocol.jsonl and driver.log.',
              'Mechanics use explicit debug fixtures. Ordinary victory or defeat can pass; no recovery is allowed.',
              'Host crashes/timeouts and check failures retain unknown ownership unless a response stack attributes it.',
              'This is a baseline regression, not exhaustive card coverage or a balance evaluation.', '']
    (directory / 'report.md').write_text('\n'.join(lines))
