"""Stand-in phones for the local multiplayer test: each one opens the game's phone controller WebSocket
(wss, self-signed certificate), says hello, gets its slot, then streams input at 30 Hz like controller.html.

    python fake_phones.py --log <game log> --phones 2 --seconds 120 [--drop-after 30]

The game's address is read from the log line "Phone controller server listening at https://host:port/".
--drop-after closes the last phone after that many seconds, to check that a CPU takes its kart over.
--emote-every S presses a waiting-room interaction key every S seconds while the game shows its waiting room
(it sends "lobby" states then); each phone cycles through the six keys from a different start.
Prints one JSON line per phone at the end: slot, messages sent, state and lobby messages received, keys pressed,
and a histogram of requested haptic pulses (milliseconds and optional echo).
"""
import argparse, base64, json, os, re, socket, ssl, struct, sys, threading, time


def find_address(log, timeout):
    end = time.time() + timeout
    while time.time() < end:
        try:
            with open(log, encoding='utf-8', errors='replace') as f:
                m = re.search(r'Phone controller server listening at (https?)://([^:/\s]+):(\d+)/', f.read())
            if m:
                return m.group(1), int(m.group(3))
        except FileNotFoundError:
            pass
        time.sleep(.5)
    raise SystemExit('no phone server line in ' + log)


def frame(text):
    data = text.encode()
    mask = os.urandom(4)
    head = bytes([0x81])
    n = len(data)
    head += bytes([0x80 | n]) if n < 126 else bytes([0x80 | 126]) + struct.pack('>H', n)
    return head + mask + bytes(b ^ mask[i % 4] for i, b in enumerate(data))


def read_frame(sock):
    def take(n):
        buf = b''
        while len(buf) < n:
            chunk = sock.recv(n - len(buf))
            if not chunk:
                raise ConnectionError('closed')
            buf += chunk
        return buf
    b0, b1 = take(2)
    n = b1 & 0x7f
    if n == 126:
        n = struct.unpack('>H', take(2))[0]
    elif n == 127:
        n = struct.unpack('>Q', take(8))[0]
    return b0 & 0x0f, take(n)


class Phone(threading.Thread):
    def __init__(self, index, scheme, port, seconds, drop_at, emote_every=0):
        super().__init__(daemon=True)
        self.index, self.scheme, self.port, self.seconds, self.drop_at, self.emote_every = index, scheme, port, seconds, drop_at, emote_every
        self.slot, self.sent, self.states, self.lobby, self.emotes, self.driver, self.error = 0, 0, 0, 0, 0, None, None
        self.seat = None
        self.pulses = {}

    def run(self):
        try:
            raw = socket.create_connection(('127.0.0.1', self.port), timeout=5)
            if self.scheme == 'https':
                ctx = ssl.create_default_context()
                ctx.check_hostname = False
                ctx.verify_mode = ssl.CERT_NONE
                raw = ctx.wrap_socket(raw, server_hostname='localhost')
            key = base64.b64encode(os.urandom(16)).decode()
            raw.sendall((f'GET /ws HTTP/1.1\r\nHost: 127.0.0.1:{self.port}\r\nUpgrade: websocket\r\nConnection: Upgrade\r\n'
                         f'Sec-WebSocket-Key: {key}\r\nSec-WebSocket-Version: 13\r\nUser-Agent: fake-phone-{self.index}\r\n\r\n').encode())
            head = b''
            while b'\r\n\r\n' not in head:
                head += raw.recv(1)
            if b' 101 ' not in head.split(b'\r\n')[0]:
                raise ConnectionError(head.split(b'\r\n')[0].decode())
            raw.sendall(frame(json.dumps({'type': 'hello', 'role': 'controller'})))
            op, data = read_frame(raw)
            self.slot = json.loads(data).get('slot', 0)
            raw.settimeout(.01)
            start = time.time(); seq = 0; in_lobby = False; next_emote = start + 1.5 + self.index * .7; key = self.index
            while time.time() - start < self.seconds:
                if self.drop_at and time.time() - start > self.drop_at:
                    break
                t = time.time() - start
                # Full throttle; tap the item button every 4 s and drift briefly every 9 s, like a person would.
                msg = {'type': 'input', 'throttle': 1, 'steer': 0, 'drift': (t % 9) > 7.5, 'item': (t % 4) < .2, 'lookback': False, 'seq': seq}
                raw.sendall(frame(json.dumps(msg)))
                self.sent += 1; seq += 1
                if self.emote_every and in_lobby and time.time() >= next_emote:
                    raw.sendall(frame(json.dumps({'type': 'emote', 'key': key % 6})))
                    self.emotes += 1; key += 1; next_emote = time.time() + self.emote_every
                try:
                    while True:
                        op, data = read_frame(raw)
                        if op == 1 and b'"state"' in data:
                            self.states += 1; in_lobby = False
                        elif op == 1 and b'"pulse"' in data:
                            haptic = json.loads(data)
                            label = str(haptic['ms']) + ('x2' if haptic['echo'] else '')
                            self.pulses[label] = self.pulses.get(label, 0) + 1
                        elif op == 1 and b'"lobby"' in data:
                            self.lobby += 1; in_lobby = True
                            msg = json.loads(data)
                            self.driver = msg.get('driver')
                            self.seat = msg.get('seat')
                except (socket.timeout, ssl.SSLWantReadError, BlockingIOError):
                    pass
                time.sleep(1 / 30)
            raw.close()
        except Exception as e:  # report, do not hide
            self.error = repr(e)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument('--log', required=True)
    ap.add_argument('--phones', type=int, default=2)
    ap.add_argument('--seconds', type=float, default=150)
    ap.add_argument('--drop-after', type=float, default=0)
    ap.add_argument('--emote-every', type=float, default=0)
    ap.add_argument('--expect-seats', help='Expected player seats in phone order, e.g. 3,4 with -kart-local-kbd2')
    a = ap.parse_args()
    scheme, port = find_address(a.log, 60)
    print(f'phone server {scheme} port {port}', flush=True)
    phones = []
    for i in range(a.phones):
        drop = a.drop_after if (a.drop_after and i == a.phones - 1) else 0
        p = Phone(i + 1, scheme, port, a.seconds, drop, a.emote_every)
        p.start(); phones.append(p)
        time.sleep(.4)
    for p in phones:
        p.join()
    for p in phones:
        print(json.dumps({'phone': p.index, 'slot': p.slot, 'seat': p.seat, 'sent': p.sent, 'states': p.states, 'lobby': p.lobby, 'driver': p.driver,
                          'emotes': p.emotes, 'pulses': p.pulses, 'dropped': bool(p.drop_at), 'error': p.error}), flush=True)

    if a.expect_seats:
        seats = [p.seat for p in phones]
        if seats != [int(n) for n in a.expect_seats.split(',')] or any(p.error for p in phones):
            raise SystemExit(f'Expected seats {a.expect_seats}, received {seats}')


if __name__ == '__main__':
    main()
