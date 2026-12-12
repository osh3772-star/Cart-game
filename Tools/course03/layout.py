"""course03 centreline: an original hillside circuit (stream valley, switchback descent).

Plan coordinates are metres, x east / y north (Blender XY). Unity receives (x, height, y).
Running direction is counter-clockwise. Station 0 is the start line on the south straight.
"""
from pathlib import Path
import json, math, os, tempfile
import numpy as np

# Intermediate files (route, height field, mesh transfer) live outside the delivery folder.
WORK = Path(os.environ.get('COURSE03_WORK', Path(tempfile.gettempdir()) / 'course03_build'))
WORK.mkdir(parents=True, exist_ok=True)
W = WORK

def smoothstep(a, b, x):
    u = np.clip((np.asarray(x, float) - a) / (b - a), 0, 1)
    return u * u * (3 - 2 * u)


def _line(a, b, step=8.0):
    a = np.asarray(a, float); b = np.asarray(b, float)
    n = max(1, int(np.ceil(np.linalg.norm(b - a) / step)))
    return [a + (b - a) * k / n for k in range(n)]


def _arc(c, r, t0, t1, step=6.0):
    n = max(2, int(np.ceil(abs(np.radians(t1 - t0)) * r / step)))
    return [np.asarray(c, float) + r * np.array([np.cos(np.radians(t)), np.sin(np.radians(t))])
            for t in np.linspace(t0, t1, n, endpoint=False)]


def _esses(x0, y0, y1, amp, step=4.0):
    # Northbound sinusoid over 1.5 wavelengths: left, right, left.
    # A smooth window brings the heading back to due north at both ends.
    # sin(3 pi t) * sin(pi t): left, right, left, with zero slope at both ends.
    ys = np.arange(y0, y1, step)
    t = (ys - y0) / (y1 - y0)
    return [np.array([x0 - amp * np.sin(3 * np.pi * u) * np.sin(np.pi * u), y]) for y, u in zip(ys, t)]


# Designed geometry, in running order (lines, arcs, esses), then smoothed by Catmull-Rom.
CTRL = np.array(
    _line((-38, -62), (46.5, -62)) +                 # start straight, eastbound
    _arc((46.5, -37), 25, -90, 0) +                  # T1: 90 deg left, R25
    _esses(71.5, -37, 52, 5.0) +                     # climbing esses
    _arc((47, 52), 24.5, 0, 90) +                    # summit bend, R24.5
    _line((47, 76.5), (-12, 76.5)) +                 # ridge, westbound
    _arc((-12, 58.25), 18.25, 90, 270) +             # hairpin 1, left, R18
    _line((-12, 40), (22, 40)) +                     # middle row, eastbound
    _arc((22, 24), 16, 90, -90) +                    # hairpin 2, right, R16
    _line((22, 8), (-38, 8)) +                       # lower row, westbound
    _arc((-38, -14), 22, 90, 180) +                  # west bend, R22
    _line((-60, -14), (-60, -40)) +                  # stream bridge straight, southbound
    _arc((-38, -40), 22, 180, 270),                  # final bend, R22
    float)
START = np.array((-20.0, -62.0))


def catmull_rom_closed(pts, per_seg=400, alpha=0.5):
    n = len(pts)
    out = []
    for i in range(n):
        p0, p1, p2, p3 = pts[(i - 1) % n], pts[i], pts[(i + 1) % n], pts[(i + 2) % n]
        t0 = 0.0
        t1 = t0 + np.linalg.norm(p1 - p0) ** alpha
        t2 = t1 + np.linalg.norm(p2 - p1) ** alpha
        t3 = t2 + np.linalg.norm(p3 - p2) ** alpha
        t = np.linspace(t1, t2, per_seg, endpoint=False)[:, None]
        a1 = (t1 - t) / (t1 - t0) * p0 + (t - t0) / (t1 - t0) * p1
        a2 = (t2 - t) / (t2 - t1) * p1 + (t - t1) / (t2 - t1) * p2
        a3 = (t3 - t) / (t3 - t2) * p2 + (t - t2) / (t3 - t2) * p3
        b1 = (t2 - t) / (t2 - t0) * a1 + (t - t0) / (t2 - t0) * a2
        b2 = (t3 - t) / (t3 - t1) * a2 + (t - t1) / (t3 - t1) * a3
        out.append((t2 - t) / (t2 - t1) * b1 + (t - t1) / (t2 - t1) * b2)
    return np.vstack(out)


def natural(x, y):
    """The valley before the road was cut: flat meadow in the south, a hill to the north."""
    x = np.asarray(x, float); y = np.asarray(y, float)
    foot = -6 - 34 * smoothstep(30, 62, x)              # the hill starts further south on the east side
    h = 7.6 * smoothstep(foot, 74, y)                  # main slope up to the ridge
    h += 0.8 * smoothstep(-40, 70, x) * smoothstep(-30, 40, y)  # east shoulder is a little higher
    h += 5.0 * smoothstep(78, 140, y)                   # hill behind the ridge
    h += 0.35 * np.sin(x / 17.0) * np.cos(y / 23.0) * smoothstep(-20, 10, y)
    return h


# The stream rises at a rock spring in the infield and runs west under the road to a reed pond.
STREAM = np.array([(28, -26), (18, -30), (6, -28), (-8, -33), (-22, -30), (-36, -25),
                   (-50, -23), (-60, -24), (-72, -25), (-86, -31), (-98, -40)], float)
WATER_LEVEL = -0.55


def resample_open(pts, step=0.5):
    seg = np.linalg.norm(np.diff(pts, axis=0), axis=1)
    arc = np.r_[0, np.cumsum(seg)]
    ss = np.arange(0, arc[-1] + 1e-6, step)
    return np.c_[np.interp(ss, arc, pts[:, 0]), np.interp(ss, arc, pts[:, 1])]


def chaikin_open(pts, rounds=3):
    p = np.asarray(pts, float)
    for _ in range(rounds):
        q = .75 * p[:-1] + .25 * p[1:]
        r = .25 * p[:-1] + .75 * p[1:]
        p = np.vstack([p[0], np.stack([q, r], 1).reshape(-1, 2), p[-1]])
    return p


def build():
    dense = catmull_rom_closed(CTRL, per_seg=80)
    # Station 0 is the start line.
    k0 = int(np.argmin(np.linalg.norm(dense - START, axis=1)))
    dense = np.roll(dense, -k0, axis=0)
    closed = np.vstack([dense, dense[:1]])
    arc = np.r_[0, np.cumsum(np.linalg.norm(np.diff(closed, axis=0), axis=1))]
    L = float(arc[-1])
    N = int(round(L / 0.8))
    ss = np.arange(N) * L / N
    xy = np.c_[np.interp(ss, arc, closed[:, 0]), np.interp(ss, arc, closed[:, 1])]

    # Road height follows the hill, smoothed along the road (Gaussian, sigma 11 m, periodic).
    raw = natural(xy[:, 0], xy[:, 1])
    k = np.arange(-60, 61) * L / N
    kern = np.exp(-0.5 * (k / 11.0) ** 2); kern /= kern.sum()
    idx = (np.arange(N)[:, None] + np.arange(-60, 61)[None, :]) % N
    z = (raw[idx] * kern).sum(1)
    # Hairpins are cut level so the switchback landings sit flat.
    # Stream bridge: find where the centreline meets the stream and add a humpback rise.
    stream = resample_open(chaikin_open(STREAM), 0.5)
    dd = np.linalg.norm(xy[:, None, :] - stream[None, :, :], axis=2)
    cross_i = int(np.argmin(dd.min(1)))
    s_bridge = float(ss[cross_i])
    rel = (ss - s_bridge + L / 2) % L - L / 2
    hump = 1.75 * np.where(np.abs(rel) < 26, 0.5 + 0.5 * np.cos(np.pi * rel / 26), 0)
    z = z + hump
    # Start straight is kept exactly level.
    z = z - z[0]

    # Plan curvature (signed, +left) and radius.
    tan = np.roll(xy, -1, 0) - np.roll(xy, 1, 0)
    ang = np.unwrap(np.arctan2(tan[:, 1], tan[:, 0]))
    dang = np.gradient(ang) / (L / N)
    kappa = np.convolve(np.r_[dang[-8:], dang, dang[:8]], np.ones(9) / 9, 'same')[8:-8]
    radius = 1 / np.maximum(np.abs(kappa), 1e-6)
    grade = np.gradient(z) / (L / N)

    # Bank = rise per metre toward the right-hand edge. T1 (a left turn) is banked 5 degrees.
    crossfall = np.zeros(N)
    for a, b, deg in [(58, 116, 5.0)]:
        crossfall += np.tan(np.radians(deg)) * smoothstep(a, a + 14, ss) * (1 - smoothstep(b - 14, b, ss))
    # Fenced stations (bridge): kart is held on the deck.
    fence = (np.abs(rel) < 17).astype(int)

    # Minimum separation between road sections that are far apart along the lap.
    sep = []
    for i in range(0, N, 3):
        d = np.linalg.norm(xy - xy[i], axis=1)
        far = np.abs((ss - ss[i] + L / 2) % L - L / 2) > 55
        sep.append(d[far].min())
    sep = np.array(sep)

    sectors = {}
    def nearest(p):
        return float(ss[int(np.argmin(np.linalg.norm(xy - np.asarray(p), axis=1)))])
    for name, p in [('T1', (64, -55)), ('esses', (75, 8)), ('summit', (64, 70)), ('ridge', (18, 76.5)),
                    ('hairpin1', (-30, 58)), ('middle', (5, 40)), ('hairpin2', (38, 24)), ('lower', (-8, 8)),
                    ('westBend', (-54, 2)), ('bridge', xy[cross_i]), ('finalBend', (-54, -56))]:
        sectors[name] = round(nearest(p), 1)

    pads = [round(nearest((12, 76.5)), 2), round(nearest((-2, 8)), 2)]
    # Item pod rows: on the climb out of T1 and on the middle row between the hairpins.
    item_rows = [round(nearest((71.5, -24)), 2), round(nearest((2, 40)), 2)]
    pts3 = np.c_[xy[:, 0], z, xy[:, 1]]
    route = dict(points=pts3.tolist(), length=L, bank=crossfall.tolist(), fence=fence.tolist(),
                 pads=pads, itemRows=item_rows, sectors=sectors, bridge=s_bridge, stream=STREAM.tolist(), water=WATER_LEVEL,
                 control=CTRL.tolist())
    (W / 'route.json').write_text(json.dumps(route))
    (W / 'unityroute.json').write_text(json.dumps(dict(
        length=L, nodes=[dict(x=a, y=b, z=c) for a, b, c in pts3], bank=crossfall.tolist(),
        fence=fence.tolist(), pads=pads, itemRows=item_rows)))
    report = dict(length=round(L, 2), nodes=N, spacing=round(L / N, 3),
                  minRadius=round(float(radius.min()), 2), minRadiusAt=round(float(ss[np.argmin(radius)]), 1),
                  maxGradePct=round(float(np.abs(grade).max() * 100), 2),
                  heightRange=[round(float(z.min()), 2), round(float(z.max()), 2)],
                  minSeparation=round(float(sep.min()), 2), bridgeStation=round(s_bridge, 1),
                  bridgeDeck=round(float(z[cross_i]), 2), maxResidual=round(float(np.abs(z - hump - raw + raw[0]).max()), 2),
                  sectors=sectors, pads=pads)
    # Radii of the tight corners.
    tight = []
    i = 0
    while i < N:
        if radius[i] < 30:
            j = i
            while j < N and radius[j] < 30: j += 1
            tight.append((round(float(ss[i]), 1), round(float(ss[j - 1]), 1), round(float(radius[i:j].min()), 1)))
            i = j
        else:
            i += 1
    report['corners_R<30'] = tight
    print(json.dumps(report, indent=1))
    return report


if __name__ == '__main__':
    build()
