"""Serial JSON-lines client for the Harness protocol."""
import json
import socket
import time


class Client:
    def __init__(self, port=9871, log_path=None, *, connect_timeout=130):
        # Mod initialization can precede the TCP listener by tens of seconds.
        # Retry connection refusal only; never retry an RPC that may have run.
        deadline = time.monotonic() + connect_timeout
        while True:
            try:
                self.sock = socket.create_connection(('127.0.0.1', port), timeout=15)
                break
            except ConnectionRefusedError:
                remaining = deadline - time.monotonic()
                if remaining <= 0:
                    raise
                time.sleep(min(.25, remaining))
        self.reader = self.sock.makefile('r', encoding='utf-8')
        self.log_path = log_path

    def rpc(self, cmd, args=None, timeout=130, *, allow_error=False):
        request = {'cmd': cmd, 'args': args or {}}
        self.sock.settimeout(timeout)
        try:
            self.sock.sendall((json.dumps(request) + '\n').encode())
            line = self.reader.readline()
            if not line:
                raise RuntimeError('Harness connection closed')
            response = json.loads(line)
        except (OSError, RuntimeError, ValueError) as error:
            self._record({'request': request, 'response': None, 'transport_error': str(error)})
            raise
        self._record({'request': request, 'response': response})
        if response.get('type') == 'error' and not allow_error:
            raise RuntimeError(f'{cmd}: {response.get("message")}')
        return response

    def _record(self, row):
        if self.log_path:
            with open(self.log_path, 'a', encoding='utf-8') as out:
                out.write(json.dumps(row, ensure_ascii=False) + '\n')

    def wait(self, cmd, predicate, seconds=30):
        deadline = time.monotonic() + seconds
        while time.monotonic() < deadline:
            response = self.rpc(cmd, allow_error=True)
            if predicate(response):
                return response
            time.sleep(.05)
        raise TimeoutError(f'{cmd} did not reach expected state: {response}')

    def close(self):
        self.reader.close()
        self.sock.close()
