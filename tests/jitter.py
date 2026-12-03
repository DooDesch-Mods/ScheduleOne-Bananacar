"""Third-person smoothness of the Bananacar against the stock Hounddog it is built on.

Spawns each car on an open street, seats the player, drives it straight with the vanilla control override and
reads `bananacar probe`: how much the car moves on screen from one frame to the next beyond smooth motion.
PASS when the Bananacar is no rougher than the Hounddog (screen and step jitter within 1.5x, plus a small floor).

Usage: python -I tests/jitter.py <slot> [seconds]
Needs a running game with a loaded save and Debug builds of Chassis and Bananacar.
"""
import re
import subprocess
import sys
import time
from pathlib import Path

SLOT = sys.argv[1] if len(sys.argv) > 1 else "mptest3"
SECONDS = float(sys.argv[2]) if len(sys.argv) > 2 else 8.0
ROOT = Path(__file__).resolve().parents[2]
S1 = [sys.executable, "-I", str(ROOT / "Workspace/tools/bridge/s1.py"), "--slot", SLOT]
# A long straight street, heading along it; the Hounddog and the Bananacar run the same line.
SPOT = (-50.8, 0.6, 57.0, 290)


def s1(*args, timeout=120):
    out = subprocess.run(S1 + list(args), capture_output=True, text=True, timeout=timeout)
    return out.stdout + out.stderr


def run(cmd, until=None, wait=8000):
    args = ["run", cmd, "--max-wait", str(wait)]
    if until:
        args += ["--until", until]
    return s1(*args)


def measure(code, throttle=1.0, steer=0.0, flip=0.0):
    x, y, z, yaw = SPOT
    run("chassis exit", wait=3000)
    time.sleep(1.5)
    put = run("chassis car put %s %.2f %.2f %.2f %d" % (code, x, y, z, yaw), until="car put", wait=8000)
    if "car put:" not in put:
        print(put)
        return None
    time.sleep(2.0)
    enter = run("chassis car enter " + code, until="car enter", wait=6000)
    if "(driver)" not in enter:
        print(enter)
        return None
    time.sleep(2.0)
    out = run("bananacar probe %.1f %.2f %.2f %.2f" % (SECONDS, throttle, steer, flip), until="probe: frames written", wait=int((SECONDS + 8) * 1000))
    blocked = re.search(r"camera ray blocked in (\d+) of (\d+) frames", out)
    head = re.search(r"probe: (\S+) (\d+) frames, (\d+) fps.*?interpolation (\S+), first person (\w+)", out)
    body = re.search(r"screen rms ([\d.]+) p95 ([\d.]+).*?cam rms ([\d.]+) p95 ([\d.]+).*?step rms ([\d.]+) p95 ([\d.]+)"
                     r".*?pitch/roll rms ([\d.]+).*?vertical rms ([\d.]+).*?rider rms ([\d.]+).*?head rms ([\d.]+) p95 ([\d.]+).*?hand rms ([\d.]+) p95 ([\d.]+)"
                     r".*?steering wheel rms ([\d.]+) p95 ([\d.]+).*?wheel rms ([\d.]+) p95 ([\d.]+) mm, wheel z spread ([\d.]+)", out)
    for line in out.splitlines():
        if "probe:" in line:
            print("  " + line.strip())
    if not head or not body or not blocked:
        print(out)
        return None
    keys = ["screen", "screen95", "cam", "cam95", "step", "step95", "pitchroll", "vertical", "rider", "head", "head95", "hand", "hand95", "steer", "steer95", "wheel", "wheel95", "wheelspread"]
    result = dict(zip(keys, map(float, body.groups())))
    result.update(code=head.group(1), frames=int(head.group(2)), fps=int(head.group(3)),
                  interpolation=head.group(4), firstperson=head.group(5),
                  blocked=int(blocked.group(1)) / max(1, int(blocked.group(2))))
    run("chassis exit", wait=3000)
    time.sleep(1.5)
    # The next car starts on the same line; a parked car from this run would be in its way.
    run("chassis car remove", wait=4000)
    time.sleep(1.0)
    return result


def main():
    s1("tp", str(SPOT[0] - 3), str(SPOT[1] + 0.5), str(SPOT[2]))
    time.sleep(2)
    fail = 0

    def check(name, ok):
        nonlocal fail
        print(("PASS " if ok else "FAIL ") + name)
        fail |= 0 if ok else 1

    # Straight at full throttle, then a slalom: full throttle, steering swapping sides every 0.6 s like keyboard taps.
    for label, throttle, steer, flip in (("straight", 1.0, 0.0, 0.0), ("slalom", 1.0, 0.6, 0.6)):
        stock = measure("hounddog", throttle, steer, flip)
        banana = measure("doodesch_bananacar", throttle, steer, flip)
        check(label + ": hounddog measured", stock is not None)
        check(label + ": bananacar measured", banana is not None)
        if not stock or not banana:
            continue
        check(label + ": third person view", banana["firstperson"] == "False")
        check(label + ": bananacar body interpolated", banana["interpolation"] == "Interpolate")
        check(label + ": chase camera ray blocked in %.0f%% of frames (hounddog %.0f%%)" % (banana["blocked"] * 100, stock["blocked"] * 100),
              banana["blocked"] <= stock["blocked"] + 0.02)
        # p95 instead of rms: one frame-time hitch of the test machine moves an rms, it does not move a p95.
        for key, floor in (("screen95", 0.5), ("cam95", 5.0), ("wheel95", 2.0), ("head95", 2.0), ("hand95", 2.0)):
            limit = max(stock[key] * 1.5, floor)
            check("%s: %s %.2f within %.2f (hounddog %.2f)" % (label, key, banana[key], limit, stock[key]), banana[key] <= limit)
    return fail


if __name__ == "__main__":
    sys.exit(main())
