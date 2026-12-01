#!/usr/bin/env python3
"""Real-host rule regressions; debug commands create fixtures, never prove a run victory.

Protects second-Boss progression, native ancient healing, and Winged Boots travel.
Usage: python3 driver/acceptance_rules.py LOG.jsonl
"""
import math
import sys
import time
from client import Client

import argparse

parser = argparse.ArgumentParser(description=__doc__)
parser.add_argument('log', nargs='?', help='optional full protocol trace')
parser.add_argument('--port', type=int, default=9871)
args = parser.parse_args()
c = Client(args.port, log_path=args.log)
def debug(command):return c.rpc('debug_console',{'command':command})
def settle_event():
    for _ in range(30):
        r=c.rpc('get_state')
        if r.get('bundle_select'):
            c.rpc('select_bundle',{'index':0})
        elif r.get('card_reward'):
            c.rpc('pick_reward_card',{'skip':True})
        elif r.get('card_select'):
            cs=r['card_select'];c.rpc('select_cards',{'cards':','.join(str(x['uid']) for x in cs['options'][:max(1,cs['min'])])})
        elif r.get('rewards_screen'):
            c.rpc('skip_rewards')
        elif r.get('event'):
            if r['event'].get('finished'):return
            if (r['event'].get('dialogue') or {}).get('has_more'):
                c.rpc('advance_dialogue')
            else:
                options=[x for x in r['event']['options'] if x.get('enabled',True)]
                if not options:
                    time.sleep(.05)
                    continue
                pick=next((x for x in options if 'SAND_CASTLE' in x.get('id','')),options[0]);c.rpc('choose_event',{'option_index':pick['index']})
        else:return
    raise AssertionError('event did not finish')
def combat():return c.wait('get_combat',lambda r:r.get('phase')=='Play')
def finish_boss():
    for _ in range(12):
        debug('kill all')
        def settled(r):
            if r.get('rewards_screen'):return True
            combat=c.rpc('get_combat',allow_error=True)
            return combat.get('phase')=='Play'
        r=c.wait('get_state',settled)
        if r.get('rewards_screen'):break
        gc=c.rpc('get_combat',allow_error=True)
        if not any(e.get('hp',0)>0 for e in gc.get('enemies',[])):
            c.rpc('end_turn')
            c.wait('get_combat',lambda r:r.get('phase')=='Play' and any(e.get('hp',0)>0 for e in r.get('enemies',[])))
    assert r.get('rewards_screen'),r
    if any(x.get('enabled') and not x.get('skipped') for x in r['rewards_screen']['rewards']):
        assert c.rpc('proceed',allow_error=True)['type']=='error','must explicitly handle rewards'
    c.rpc('skip_rewards')

try:
    for ascension in (0,2):
        c.rpc('start_run',{'character':'ironclad','seed':f'rules-heal-{ascension}','ascension':ascension,'lang':'zhs'})
        settle_event();c.rpc('leave')
        m=c.rpc('get_map');boss=next(x for x in m['nodes'] if x['type']=='Boss')
        c.rpc('debug_travel',{'col':boss['col'],'row':boss['row']});combat();debug('damage 40 0')
        finish_boss()
        hp=c.rpc('get_state')['player']
        r=c.wait('get_state',lambda r:r.get('act')==2 and r.get('can_travel'))
        assert r['player']['hp']==hp['hp'],('unexpected early heal',r)
        m=c.rpc('get_map');assert len(m['travelable'])==1 and m['travelable'][0]['type']=='Ancient',m['travelable']
        p=m['travelable'][0];r=c.rpc('travel',{'col':p['col'],'row':p['row']})
        expected=hp['max_hp'] if ascension==0 else hp['hp']+math.ceil((hp['max_hp']-hp['hp'])*.8)
        assert r['player']['hp']==expected,(hp,r['player'],expected)
        settle_event();c.rpc('leave')
        m=c.rpc('get_map');p=next((p for p in m['travelable'] if p['type']=='Monster'),m['travelable'][0]);c.rpc('travel',{'col':p['col'],'row':p['row']});combat()
        debug('kill all');c.wait('get_state',lambda r:bool(r.get('rewards_screen')));c.rpc('skip_rewards')
        debug('relic add winged_boots');m=c.rpc('get_map');current=m['current'];node=next(n for n in m['nodes'] if n['col']==current['col'] and n['row']==current['row'])
        extras=[n for n in m['travelable'] if f"{n['col']},{n['row']}" not in node['children']]
        assert extras,'fixture must offer a non-child next-row node'
        p=extras[0];r=c.rpc('travel',{'col':p['col'],'row':p['row']})
        assert next(x for x in r['player']['relics'] if x['id']=='RELIC.WINGED_BOOTS')['counter']==2
        c.rpc('abandon')
        print('PASS native healing and free travel A'+str(ascension),flush=True)
    c.rpc('start_run',{'character':'ironclad','seed':'rules-double-boss','ascension':10,'lang':'zhs'})
    settle_event();debug('act 3');m=c.rpc('get_map');bosses=sorted([n for n in m['nodes'] if n['type']=='Boss'],key=lambda n:n['row']);assert len(bosses)==2
    p=bosses[0];c.rpc('debug_travel',{'col':p['col'],'row':p['row']});combat();finish_boss()
    r=c.wait('get_state',lambda r:r.get('room_type')=='Map' and r.get('can_travel'));assert not r.get('game_over'),r
    m=c.rpc('get_map');assert any(p['col']==bosses[1]['col'] and p['row']==bosses[1]['row'] for p in m['travelable']),m
    p=bosses[1];c.rpc('travel',{'col':p['col'],'row':p['row']});combat();finish_boss()
    r=c.wait('get_state',lambda r:r.get('room_type')=='Event');assert r['act']==3 and r.get('event'),r
    print('PASS A10 requires both Bosses before Architect',flush=True)
    c.rpc('abandon');c.rpc('quit')
finally:
    try:c.rpc('quit',allow_error=True)
    except (OSError,RuntimeError):pass
    c.close()
