"""End-to-end dry run of the real --live-grounded CLI. Fake HTTP model, no weights or real setup.
Raw rows and synthetic Named Setup are kept only in a fresh temporary directory. Serialize approved aggregates only.
"""
import argparse, json, os, subprocess, tempfile, threading, uuid
from http.server import BaseHTTPRequestHandler,ThreadingHTTPServer
from pathlib import Path
from blind_grounded import load_lines, prepare
from summarize import report

def run(dotnet,dll,*,candidate="grounded",control="typed",repeats=1):
    if candidate not in ("grounded","witness") or control not in (("canonical","typed","task-card","grounded") if candidate=="witness" else ("canonical","typed","task-card")) or repeats not in (1,2): raise ValueError("Invalid fixture comparison.")
    profiles=['ground-default','sun-default'];models=['mechanical-'+v for v in profiles]
    class Stub(BaseHTTPRequestHandler):
        def log_message(self,*_):pass
        def body(self,value):
            b=json.dumps(value).encode();self.send_response(200);self.send_header('Content-Type','application/json');self.send_header('Content-Length',str(len(b)));self.end_headers();self.wfile.write(b)
        def do_GET(self): self.body({'data':[{'id':i} for i in models]})
        def do_POST(self):
            if self.headers.get('Transfer-Encoding','').lower()=='chunked':
                chunks=bytearray()
                while True:
                    length=int(self.rfile.readline(64).split(b';')[0],16)
                    if length==0:
                        assert self.rfile.readline(64)==b'\r\n';break
                    assert 0<length<=65536-len(chunks);chunks.extend(self.rfile.read(length))
                    assert self.rfile.read(2)==b'\r\n'
                req=json.loads(chunks)
            else:
                length=int(self.headers['Content-Length']);assert 0<length<=65536
                req=json.loads(self.rfile.read(length))
            assert req['model'] in models
            name=req['response_format']['json_schema']['name']
            reply={'frong_speech':{'speech':'I would like to sit here for a while.','to':'p0','leave':False},'social_focus':{'goal':'answer','memory':'none'}}[name]
            self.body({'model':req['model'],'choices':[{'finish_reason':'stop','message':{'content':json.dumps(reply)}}],
                       'usage':{'prompt_tokens':17,'completion_tokens':11}})  # intentionally no reasoning/cached telemetry
    server=ThreadingHTTPServer(('127.0.0.1',0),Stub);t=threading.Thread(target=server.serve_forever,daemon=True);t.start()
    try:
        with tempfile.TemporaryDirectory(prefix='fronglet-grounded-loopback-') as td:
            d=Path(td);cfg=d/'synthetic.json';log=d/'private.jsonl';endpoint=f'http://127.0.0.1:{server.server_port}/v1'
            cfg.write_text(json.dumps({'version':1,'setup':{'id':str(uuid.uuid4()),'name':'Synthetic mechanical loopback only','revision':0,
                'profiles':[{'registryId':p,'displayName':p,'apiModelId':m,'endpoint':endpoint,'maxFrongs':4,'responseMode':'schema','contextLength':2048,'maxOutputTokens':120,'systemPrompt':'Synthetic test.','socialPrompt':'Synthetic speech.'} for p,m in zip(profiles,models)],
                'minds':{'planning':'off'},'decisionIntervalSeconds':3,'maxConversationParticipants':4}}),encoding='utf-8')
            subprocess.run([dotnet,str(dll.resolve()),'--live-'+candidate,control,str(cfg),str(log),str(repeats),'2','5','41'],cwd=Path(__file__).resolve().parent,check=True,stdout=subprocess.DEVNULL)
            rows=load_lines(log);s,_=report(rows);k,items=prepare(rows,41)
            assert s['run_end']['complete'] and s['inventory_after']['preserved'] and not k['excluded'] and not s['skipped_pairs']
            assert s['coverage']['expected_pairs']==23*repeats==s['coverage']['recorded_fixtures'] and len(items)==46*repeats
            totals={}
            for arm in (control,candidate):
                r=[v for n,v in s['arms'].items() if n.endswith('/'+arm)]
                totals[arm]={'eligible_arms':len(r),'logical_results':sum(i['results'] for i in r),'accepted_actions':sum(i['accepted_actions'] for i in r),
                    'delivered_to_other':sum(i['delivered_to_other'] for i in r),'dispatched_attempts':sum(i['http_attempts'] for i in r),
                    'retry_attempt_rows':sum(i['retry_attempt_rows'] for i in r),'missing_reasoning_usage':sum(i['tokens']['ReasoningTokens']['missing_attempts'] for i in r)}
            assert all(v['delivered_to_other']>0 and v['dispatched_attempts']>0 for v in totals.values())
            return {'command':f'--live-{candidate} {control} [synthetic setup] [private path] {repeats} 2 5 41','endpoint':'in-process loopback HTTP stub, no model weights',
                'semantic_result':None,'matched_frozen_pairs':s['paired_aggregates']['frozen']['eligible_pairs'],
                'matched_free_pairs':s['paired_aggregates']['free']['eligible_pairs'],'artifacts_for_blind_rating':len(items),'totals':totals}
    finally:server.shutdown();server.server_close();t.join()

if __name__=='__main__':
    cli=argparse.ArgumentParser(description=__doc__);cli.add_argument('built_dll',type=Path);cli.add_argument('--candidate',choices=['grounded','witness'],default='grounded');cli.add_argument('--control',default='typed');cli.add_argument('--repeats',type=int,choices=[1,2],default=1);cli.add_argument('--dotnet',default='dotnet')
    a=cli.parse_args();print(json.dumps(run(a.dotnet,a.built_dll,candidate=a.candidate,control=a.control,repeats=a.repeats),indent=2))
