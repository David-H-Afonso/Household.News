"""Synthetic Household session verifier for the container smoke test only."""

import json
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer


class SessionFixture(BaseHTTPRequestHandler):
    def do_GET(self):
        token = self.headers.get('Authorization')
        if self.path != '/auth/me' or token not in ('Bearer news-smoke-reader', 'Bearer news-smoke-password-change'):
            self.send_error(401)
            return
        data = json.dumps({'userId': 'd399749f-9caa-4ba4-9996-260c791295a7',
                           'requiresPasswordChange': token == 'Bearer news-smoke-password-change'}).encode()
        self.send_response(200)
        self.send_header('Content-Type', 'application/json')
        self.send_header('Content-Length', str(len(data)))
        self.end_headers()
        self.wfile.write(data)

    def log_message(self, *_):
        pass


if __name__ == '__main__':
    ThreadingHTTPServer(('0.0.0.0', 18081), SessionFixture).serve_forever()
