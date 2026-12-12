"""Height field for course03: hillside cut to the road, stream channel and two ponds.

Writes terrain.npz with a 1 m grid. Within 9.5 m of the centreline the ground is the road's
verge plateau (road height - 0.32 m, following bank). From 17 m outward it is the natural hill.
Between, a Laplace fill joins them without steps, even between two switchback rows.
"""
from pathlib import Path
import json
import numpy as np
import layout as lay

W = lay.WORK
route = json.loads((W / 'route.json').read_text())
P = np.asarray(route['points'])            # x, height, y
XY = P[:, [0, 2]]; Zr = P[:, 1]; BANK = np.asarray(route['bank']); L = route['length']; N = len(P)
SS = np.arange(N) * L / N

X0, X1, Y0, Y1, CELL = -150.0, 160.0, -140.0, 155.0, 1.0
xs = np.arange(X0, X1 + 1e-6, CELL); ys = np.arange(Y0, Y1 + 1e-6, CELL)
GX, GY = np.meshgrid(xs, ys)               # [row=y, col=x]
pts = np.c_[GX.ravel(), GY.ravel()]


def nearest_on_route(q):
    """Exact distance, station and signed right offset to the closed polyline."""
    q = np.asarray(q, float)
    dist = np.full(len(q), np.inf); stat = np.zeros(len(q)); lat = np.zeros(len(q))
    A = XY; B = np.roll(XY, -1, 0); D = B - A; LL = (D ** 2).sum(1)
    for c0 in range(0, len(q), 4000):
        Q = q[c0:c0 + 4000]
        # candidate nodes: nearest few by node distance, then exact segment projection
        dn = ((Q[:, None, :] - XY[None, :, :]) ** 2).sum(2)
        cand = np.argsort(dn, axis=1)[:, :3]
        best = np.full(len(Q), np.inf); bs = np.zeros(len(Q)); bl = np.zeros(len(Q))
        for off in (-1, 0):
            seg = (cand + off) % N
            for k in range(cand.shape[1]):
                i = seg[:, k]
                t = np.clip(((Q - A[i]) * D[i]).sum(1) / LL[i], 0, 1)
                foot = A[i] + D[i] * t[:, None]
                e = np.linalg.norm(Q - foot, axis=1)
                better = e < best
                d = D[i] / np.sqrt(LL[i])[:, None]
                right = np.c_[d[:, 1], -d[:, 0]]
                best = np.where(better, e, best)
                bs = np.where(better, (i + t) * L / N, bs)
                bl = np.where(better, ((Q - foot) * right).sum(1), bl)
        dist[c0:c0 + 4000] = best; stat[c0:c0 + 4000] = bs; lat[c0:c0 + 4000] = bl
    return dist, stat, lat


def interp_station(arr, s):
    u = (np.asarray(s) % L) * N / L; i = np.floor(u).astype(int); t = u - i
    return arr[i % N] * (1 - t) + arr[(i + 1) % N] * t


def plateau(s, l):
    z = interp_station(Zr, s); b = interp_station(BANK, s)
    # Ground under the road and verge: 0.32 m below the road edge it belongs to.
    return z + b * np.clip(l, -6, 6) - 0.32


def stream_line():
    return lay.resample_open(lay.chaikin_open(np.asarray(route['stream'])), 0.5)


SPRING = dict(c=(28.0, -26.0), r=(5.2, 4.4))
REEDPOND = dict(c=(-104.0, -46.0), r=(15.0, 11.0))


def pond_edge_dist(x, y, pond):
    (cx, cy), (rx, ry) = pond['c'], pond['r']
    e = np.sqrt(((x - cx) / rx) ** 2 + ((y - cy) / ry) ** 2)
    return (e - 1) * min(rx, ry)     # <0 inside the water edge


def build():
    d, s, l = nearest_on_route(pts)
    d = d.reshape(GX.shape); s = s.reshape(GX.shape); l = l.reshape(GX.shape)
    nat = lay.natural(GX, GY) + 0.22 * np.sin(GX / 13.0 + 1.3) * np.sin(GY / 11.0) * (1 - lay.smoothstep(-10, 20, GY))
    pla = plateau(s, l)
    fixed_in = d <= 9.5
    fixed_out = d >= 17.0
    H = np.where(fixed_in, pla, nat)
    free = ~(fixed_in | fixed_out)
    # Start the free band from a distance blend, then relax.
    w = lay.smoothstep(9.5, 17.0, d)
    H = np.where(free, pla * (1 - w) + nat * w, H)
    inner = free.copy(); inner[0, :] = inner[-1, :] = inner[:, 0] = inner[:, -1] = False
    for _ in range(900):
        avg = 0.25 * (np.roll(H, 1, 0) + np.roll(H, -1, 0) + np.roll(H, 1, 1) + np.roll(H, -1, 1))
        H = np.where(inner, avg, H)
    # Stream channel and ponds (cut after the road, so they pass under the bridge).
    wl = route['water']
    sl = stream_line()
    ds = np.full(GX.size, np.inf)
    for c0 in range(0, GX.size, 6000):
        Q = pts[c0:c0 + 6000]
        ds[c0:c0 + 6000] = np.sqrt(((Q[:, None, :] - sl[None, :, :]) ** 2).sum(2)).min(1)
    ds = ds.reshape(GX.shape)
    carve = wl - 0.60 + np.maximum(0, ds - 2.2) * 0.45
    H = np.minimum(H, carve)
    for pond, depth in ((SPRING, 0.75), (REEDPOND, 1.0)):
        e = pond_edge_dist(GX, GY, pond)
        bed = wl - depth + np.clip(e + 2.0, 0, None) * (depth / 2.0)   # bed until 2 m inside, then to water level at the edge
        bank = wl + np.maximum(0, e) * 0.30
        H = np.minimum(H, np.where(e < 0, bed, bank))
    np.savez_compressed(W / 'terrain.npz', H=H.astype(np.float32), d=d.astype(np.float32), s=s.astype(np.float32),
                        l=l.astype(np.float32), ds=ds.astype(np.float32), x0=X0, y0=Y0, cell=CELL)
    # Checks: plateau exactness near the road, and smoothness (largest step between grid neighbours).
    near = d <= 9.5
    nearerr = np.abs(H - pla)[near & (ds > 6)].max()
    step = max(np.abs(np.diff(H, axis=0)).max(), np.abs(np.diff(H, axis=1)).max())
    stepfree = max(np.abs(np.diff(H, axis=0))[free[1:, :] & free[:-1, :]].max(), np.abs(np.diff(H, axis=1))[free[:, 1:] & free[:, :-1]].max())
    print(json.dumps(dict(grid=list(H.shape), plateauError=float(nearerr), maxNeighbourStep=float(step),
                          maxStepInFill=float(stepfree), heightRange=[float(H.min()), float(H.max())])))


if __name__ == '__main__':
    build()
