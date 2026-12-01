#!/usr/bin/env python3
"""Capture deterministic protocol checkpoints from an already running test host.

Usage: python3 driver/capture_baseline.py OUTPUT.json
Starts an Ironclad run, exercises room/combat/selection operations, then quits
that host. Only use a dedicated acceptance runtime, never a personal game.
The exact 13-checkpoint refactor comparison used this script at commit 2d388fc;
current input adapters add dialogue/readiness operations to newer captures.
"""
import json,socket,time,pathlib,sys
out=pathlib.Path(sys.argv[1]);records=[]
s=socket.create_connection(('127.0.0.1',9871),timeout=10);s.settimeout(130);f=s.makefile('r')
def rpc(cmd,args=None):
 req={'cmd':cmd,'args':args or {}};s.sendall((json.dumps(req)+'\n').encode());res=json.loads(f.readline());records.append({'request':req,'response':res});return res
try:
 rpc('ping');r=rpc('start_run',{'character':'ironclad','seed':'refactor-baseline-20261006','ascension':0,'lang':'zhs'})
 assert r['type']=='state',r
 for _ in range(60):
  r=rpc('get_state')
  if r.get('card_select'):
   cs=r['card_select'];rpc('select_cards',{'cards':','.join(str(x['uid']) for x in cs['options'][:max(cs['min'],1)])})
  elif r.get('event'):
   event=r['event']
   if event.get('finished'):break
   if (event.get('dialogue') or {}).get('has_more'):
    rpc('advance_dialogue')
   else:
    options=[x for x in event['options'] if x.get('enabled',True)]
    if options:rpc('choose_event',{'option_index':options[0]['index']})
    else:time.sleep(.05)
  else:break
 rpc('leave');m=rpc('get_map');p=next((p for p in m['travelable'] if p['type']=='Monster'),m['travelable'][0]);rpc('travel',{'col':p['col'],'row':p['row']})
 for _ in range(80):
  r=rpc('get_combat')
  if r.get('phase')=='Play':break
  time.sleep(.15)
 assert r.get('phase')=='Play',r
 # Stable checkpoints rather than scheduling-dependent startup polls.
 card=next(x for x in r['hand'] if x['can_play'] and x['type']=='Attack');rpc('play_card',{'card':card['uid'],'target':r['enemies'][0]['uid']});rpc('end_turn');rpc('get_combat');rpc('abandon');rpc('quit')
finally:
 out.write_text(json.dumps(records,ensure_ascii=False,indent=2));s.close()
print('captured',len(records),'requests ->',out)
