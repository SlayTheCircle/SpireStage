#!/usr/bin/env python3
"""Simple whole-run smoke player. Every choice is explicit; no debug recovery.

This checks ordinary protocol paths, not strong strategy. Exit 0 means either
victory or ordinary defeat, 1 means failure/timeout. Use a dedicated host.
"""
import argparse
import json
import sys
import time
from client import Client
from run_configuration import add_run_arguments, matches_run, requested_run


def log(message):
    print(message, file=sys.stderr, flush=True)


def choose_pending(c, state):
    if state.get('card_select'):
        choice = state['card_select']
        count = max(choice['min'], min(1, choice['max']))
        c.rpc('select_cards', {'cards': [x['uid'] for x in choice['options'][:count]]})
    elif state.get('bundle_select'):
        c.rpc('select_bundle', {'index': 0})
    elif state.get('card_reward'):
        c.rpc('pick_reward_card', {'card': state['card_reward']['cards'][0]['uid']})
    else:
        return False
    return True


def combat_step(c):
    r = c.rpc('get_combat', allow_error=True)
    if r.get('type') != 'combat' or r.get('phase') != 'Play':
        time.sleep(.1)
        return
    enemies = [x for x in r['enemies'] if x.get('targetable', x['hp'] > 0)]
    hand = [x for x in r['hand'] if x.get('can_play') and (enemies or x['target_type'] != 'AnyEnemy')]
    if not hand:
        c.rpc('end_turn', allow_error=True)
        return
    incoming = sum(i.get('total_damage', i.get('damage', 0)) for e in enemies for i in e.get('intents', []) or [])
    defend = next((x for x in hand if x['type'] == 'Skill' and x['stats'].get('block')), None)
    attack = next((x for x in hand if x['type'] == 'Attack'), None)
    card = defend if incoming > r['block'] and defend else attack or hand[0]
    args = {'card': card['uid']}
    if card['target_type'] == 'AnyEnemy':
        args['target'] = enemies[0]['uid']
    result = c.rpc('play_card', args, allow_error=True)
    if result.get('type') == 'error':
        log(result['message'])
        time.sleep(.1)  # next iteration reads a fresh state before any next action


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument('--port', type=int, default=9871)
    parser.add_argument('--seed', default='smoke-1')
    parser.add_argument('--character', default='Ironclad')
    add_run_arguments(parser)
    parser.add_argument('--lang', default='zhs')
    parser.add_argument('--max-floors', type=int, default=100)
    parser.add_argument('--log')
    args = parser.parse_args()
    run = requested_run(parser, args)
    c = Client(args.port, args.log)
    started = time.monotonic()
    floors = 0
    last_progress = started
    previous = None
    try:
        c.rpc('start_run', {'character': args.character, 'seed': args.seed,
                           **run, 'lang': args.lang})
        while floors < args.max_floors and time.monotonic() - started < 1500:
            r = c.rpc('get_state')
            if not matches_run(r.get('run'), run):
                raise RuntimeError(f"native run does not match requested {run}: {r.get('run')}")
            if r.get('game_over'):
                print(json.dumps({'result': 'victory' if r['game_over']['victory'] else 'defeat',
                                  'seed': r['run']['seed'], 'run': r['run'], 'act': r['act'], 'floor': r['floor'],
                                  'player': r['player'], 'elapsed_s': round(time.monotonic() - started, 1)}, ensure_ascii=False))
                c.rpc('quit', {'code': 0})
                return 0
            signature = json.dumps(r, sort_keys=True)
            if signature != previous:
                previous = signature
                last_progress = time.monotonic()
            elif time.monotonic() - last_progress > 90:
                raise TimeoutError('unchanged state for 90s; report instead of force-leaving')
            if choose_pending(c, r):
                continue
            if r.get('rewards_screen'):
                screen = r['rewards_screen']
                choices = [x for x in screen['rewards'] if x.get('enabled') and not x.get('skipped') and x.get('can_take', True)]
                if choices:
                    reward = choices[0]
                    if reward['type'] == 'CardReward':
                        c.rpc('pick_reward_card', {'card': reward['cards'][0]['uid'], 'reward_index': reward['index']})
                    c.rpc('take_reward', {'index': reward['index']})
                elif screen.get('can_proceed', True):
                    c.rpc('proceed' if screen['complete'] else 'skip_rewards')
                else:
                    time.sleep(.1)
                continue
            if r.get('crystal_sphere'):
                grid = r['crystal_sphere']
                if grid['can_proceed']:
                    c.rpc('crystal_proceed')
                elif grid['remaining']:
                    c.rpc('crystal_set_tool', {'tool': 'Big'})
                    cell = next(x for x in grid['cells'] if x['hidden'])
                    c.rpc('crystal_click', {'x': cell['x'], 'y': cell['y']})
                else:
                    time.sleep(.1)
                continue
            if r['status'] == 'map':
                m = c.rpc('get_map')
                if not m['travelable'] or not r['can_travel']:
                    time.sleep(.1)
                    continue
                point = next((x for x in m['travelable'] if x['type'] == 'Monster'), m['travelable'][0])
                c.rpc('travel', {'col': point['col'], 'row': point['row']})
                floors += 1
                continue
            if r.get('event'):
                event = r['event']
                if event['finished']:
                    c.rpc('leave')
                elif (event.get('dialogue') or {}).get('has_more'):
                    c.rpc('advance_dialogue')
                else:
                    option = next((x for x in event['options'] if x['enabled']), None)
                    if option:
                        c.rpc('choose_event', {'option_index': option['index']})
                    else:
                        time.sleep(.1)
                continue
            if r['combat_in_progress']:
                combat_step(c)
                continue
            if r.get('shop'):
                c.rpc('leave')
                continue
            if r.get('rest_site'):
                if r['can_travel']:
                    c.rpc('leave')
                else:
                    option = next(x for x in r['rest_site']['options'] if x['enabled'])
                    c.rpc('rest_option', {'index': option['index']})
                continue
            if r.get('treasure'):
                treasure = r['treasure']
                if not treasure['opened']:
                    c.rpc('treasure_open', allow_error=True)
                else:
                    relic = next((x for x in treasure['relics'] if x['enabled']), None)
                    if relic:
                        c.rpc('treasure_claim_relic', {'index': relic['index']})
                    elif r['can_travel']:
                        c.rpc('leave')
                    else:
                        time.sleep(.1)
                continue
            if r['status'] == 'unsupported_screen':
                raise RuntimeError('unsupported screen: ' + str(r.get('overlay_type')))
            time.sleep(.1)
        raise TimeoutError('run time/floor limit reached')
    except (RuntimeError, TimeoutError, OSError) as exc:
        log(str(exc))
        try:
            c.rpc('quit', {'code': 1}, allow_error=True)
        except (RuntimeError, OSError):
            pass
        return 1
    finally:
        c.close()


if __name__ == '__main__':
    sys.exit(main())
