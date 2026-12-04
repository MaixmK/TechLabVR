"""Local TechLab REST API. Python 3 standard library only; loopback only."""
import json
import math
import os
import re
import threading
import time
from datetime import datetime, timezone
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import urlsplit

HOST, PORT = '127.0.0.1', 8765
DATA = Path(os.environ.get('TECHLAB_LAB05_DATA', str(Path(os.environ.get('LOCALAPPDATA', str(Path.home()))) / 'TechLabVR' / 'Lab05' / 'reports')))
DATA.mkdir(parents=True, exist_ok=True)
lock = threading.Lock()
sample = 0

def utc():
    return datetime.now(timezone.utc).isoformat(timespec='seconds')

class Handler(BaseHTTPRequestHandler):
    def reply(self, status, payload):
        body = json.dumps(payload, ensure_ascii=False, allow_nan=False).encode('utf-8')
        self.send_response(status)
        self.send_header('Content-Type', 'application/json; charset=utf-8')
        self.send_header('Cache-Control', 'no-store')
        self.send_header('Content-Length', str(len(body)))
        self.end_headers()
        self.wfile.write(body)

    def do_GET(self):
        global sample
        path = urlsplit(self.path).path
        if path == '/api/sensors':
            with lock:
                sample += 1
                n = sample
            # Mock sensor samples intentionally change with each request.
            self.reply(200, {'deviceId':'TL-M01', 'deviceName':'Service module', 'sample':n,
                'temperatureC':round(35+2.7*math.sin(n*.7),1),
                'voltageV':round(24+.6*math.sin(n*.91),1),
                'vibrationMmS':round(1.7+.4*math.cos(n*.6),1),
                'condition':'NORMAL', 'sampledUtc':utc()})
        elif path == '/api/reports':
            with lock:
                ids = sorted(p.stem for p in DATA.glob('*.json'))
            self.reply(200, {'count':len(ids), 'reportIds':ids})
        elif path.startswith('/api/reports/'):
            rid = path.rsplit('/',1)[-1]
            if not re.fullmatch(r'[a-f0-9]{12}',rid):
                self.reply(404, {'error':'Report not found'}); return
            file = DATA / (rid+'.json')
            if not file.is_file():
                self.reply(404, {'error':'Report not found'}); return
            self.reply(200, json.loads(file.read_text(encoding='utf-8')))
        elif path in ('/', '/health'):
            self.reply(200, {'status':'online','service':'TechLab Lab05','endpoints':['GET /api/sensors','POST /api/reports','GET /api/reports','GET /api/reports/{id}']})
        else:
            self.reply(404, {'error':'Unknown endpoint'})

    def do_POST(self):
        if urlsplit(self.path).path != '/api/reports':
            self.reply(404, {'error':'Unknown endpoint'}); return
        try:
            length = int(self.headers.get('Content-Length','0'))
            if not 0 < length <= 16384:
                self.reply(400, {'error':'Invalid body length'}); return
            if self.headers.get_content_type() != 'application/json':
                self.reply(415, {'error':'Expected application/json'}); return
            report = json.loads(self.rfile.read(length).decode('utf-8'))
            if not isinstance(report,dict): raise ValueError('Expected JSON object')
            rid = report.get('id','')
            if not isinstance(rid,str) or not re.fullmatch(r'[a-f0-9]{12}',rid): raise ValueError('Invalid report ID')
            operator = report.get('operatorId','')
            if not isinstance(operator,str) or not operator.strip() or len(operator)>32: raise ValueError('Invalid operator ID')
            if not all(report.get(k) is True for k in ('inspection','powerOff','installed','passed')): raise ValueError('Incomplete wizard')
            for k, lo, hi in [('load',20,80),('seconds',0,864000)]:
                value = report.get(k)
                if type(value) not in (int,float) or not math.isfinite(value) or not lo <= value <= hi: raise ValueError('Invalid '+k)
            errors = report.get('errors')
            if type(errors) is not int or errors<0: raise ValueError('Invalid errors')
            if not isinstance(report.get('finishedUtc'),str): raise ValueError('Missing finishedUtc')
        except (ValueError, UnicodeError, TypeError, OverflowError) as e:
            self.reply(400, {'error':str(e)}); return
        try:
            with lock:
                target = DATA / (rid+'.json')
                if target.exists():
                    record = json.loads(target.read_text(encoding='utf-8'))
                    if record.get('report') != report:
                        self.reply(409, {'error':'Report ID already exists with different data'}); return
                    status = 200
                else:
                    record = {'receivedUtc':utc(), 'report':report}
                    tmp = target.with_suffix('.tmp')
                    tmp.write_text(json.dumps(record,ensure_ascii=False,indent=2,allow_nan=False),encoding='utf-8')
                    tmp.replace(target)
                    status = 201
            print(f'REPORT {rid} | operator={operator} | seconds={report["seconds"]} | errors={errors}',flush=True)
            self.reply(status, {'accepted':True,'reportId':rid,'receivedUtc':record['receivedUtc']})
        except (OSError, ValueError) as e:
            print('Storage error:',e,flush=True)
            self.reply(500, {'error':'Cannot save report'})

if __name__ == '__main__':
    try:
        server = ThreadingHTTPServer((HOST, PORT), Handler)
    except OSError as e:
        print('Cannot start server (port 8765 may already be in use):', e, flush=True)
        raise SystemExit(1)
    print('TechLab Lab05 REST API is ONLINE',flush=True)
    print(f'http://{HOST}:{PORT}/api/sensors',flush=True)
    print(f'Reports: {DATA}',flush=True)
    print('Keep this window open. Ctrl+C stops the server.',flush=True)
    try: server.serve_forever()
    except KeyboardInterrupt: print('\nServer stopped.',flush=True)
    finally: server.server_close()
