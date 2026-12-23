"""Banana outfit checks in a running test slot. Each check prints PASS or FAIL.

1. Load: shirt, cap and sneakers are registered and sold, with no Bananacar error.
2. Store: the clothing store lists all three (screenshot).
3. Wearing: the player wears all three (screenshots from six sides, head and feet).
4. Save and reload: the outfit is still worn.

Usage: python -I tests/outfit.py <slot>   (or as session.ps1 -Check, which sets S1_SLOT)
Needs a loaded save and a Debug build of Bananacar.
"""
import json
import os
import subprocess
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
BRIDGE = ROOT / "Workspace/tools/bridge"
sys.path.insert(0, str(BRIDGE))
from s1 import Game  # noqa: E402

SLOT = sys.argv[1] if len(sys.argv) > 1 else os.environ.get("S1_SLOT")
PIECES = ["doodesch_bananacar_shirt", "doodesch_bananacar_cap", "doodesch_bananacar_sneakers"]
fail = 0


def check(name, ok, detail=""):
    global fail
    print(("PASS " if ok else "FAIL ") + name + (" - " + str(detail)[:400] if detail and not ok else ""), flush=True)
    fail |= 0 if ok else 1
    return ok


def run(game, command, wait=4000):
    answer = game.run(command, max_wait_ms=wait)
    return [line["text"] for line in answer["result"]["lines"]] if answer["ok"] else [str(answer)]


def s1(*words):
    done = subprocess.run([sys.executable, "-I", str(BRIDGE / "s1.py"), "--slot", SLOT, *[str(w) for w in words]],
                          capture_output=True, text=True, timeout=90)
    print("  $ %s\n  %s" % (" ".join(str(w) for w in words), (done.stdout + done.stderr).strip()[-900:]), flush=True)
    return done.returncode


def wait_ready(game, name):
    ready, detail = game.wait_ready(timeout=300, interval=3, say=lambda m: None)
    return check(name, ready, detail)


def outfit_worn(game, name):
    joined = " | ".join(run(game, "bananacar outfit worn"))
    check(name, all(piece in joined for piece in PIECES), joined)


def main():
    game = Game(SLOT)
    if not wait_ready(game, "save is loaded"):
        return 1
    time.sleep(3)

    log = game.log(lines=10 ** 7)
    for piece in PIECES:
        check(piece + " registered", any("Registered " + piece in line for line in log))
        check(piece + " sold in a shop", any(piece + " is sold in" in line for line in log))
    errors = [line for line in log if "[Bananacar]" in line and ("error" in line.lower() or "Exception" in line
                                                                 or "could not" in line)]
    check("no Bananacar error in the log", not errors, "; ".join(errors[:3]))
    for line in run(game, "bananacar outfit shops"):
        print("  " + line)

    s1("time", 1200)
    s1("fog", "off")
    opened = " | ".join(run(game, "bananacar outfit store"))
    check("clothing store opens with the banana shirt", "opened" in opened, opened)
    time.sleep(1.5)
    run(game, "bananacar outfit storeend")
    time.sleep(1)
    s1("shot")
    run(game, "bananacar outfit closestore")
    time.sleep(1)

    # Jeremy's lot is open ground in full daylight.
    for candidate in game.call("find_objects", {"name": "Jeremy", "limit": 25})["result"]["objects"]:
        if candidate["name"] == "Jeremy" and candidate["active"]:
            lot = game.call("inspect_object", {"handle": candidate["handle"]})["result"]["position"]
            s1("tp", lot["x"] - 4, lot["y"] + 0.5, lot["z"] + 5, "--yaw", 150)
            break
    time.sleep(3)
    worn = " | ".join(run(game, "bananacar outfit on"))
    check("all three pieces put on", all("wearing " + piece in worn for piece in PIECES), worn)
    time.sleep(2)
    outfit_worn(game, "outfit slots hold all three")
    s1("time", 1200)

    run(game, "bananacar outfit light")
    result = game.call("player_position")["result"]
    x, y, z = result["position"]
    fx, _, fz = result["forward"]
    rx, rz = fz, -fx
    # name, distance ahead, distance to the right, eye height, target height
    for name, ahead, side, eye, target in (
            ("front", 2.6, 0.0, 0.2, -0.05), ("quarter", 1.9, 1.6, 0.4, -0.1), ("back", -2.6, 0.0, 0.2, -0.05),
            ("shirt", 1.1, 0.0, 0.25, 0.15), ("cap", 0.75, 0.25, 0.75, 0.65), ("feet", 0.75, 0.3, -0.5, -0.92),
            ("feetclose", 0.5, 0.3, -0.62, -0.93),
            ("feetside", 0.05, 0.65, -0.72, -0.93)):
        print("  shot " + name)
        s1("cam", "shot", "--eye", x + fx * ahead + rx * side, y + eye, z + fz * ahead + rz * side,
           "--target", x, y + target, z, "--hud", "hide", "--fov", 26 if name.startswith("feet") else 45)
    s1("cam", "release")
    run(game, "bananacar outfit off")

    mark = len(game.log(lines=10 ** 7))
    game.call("save_now", timeout_ms=30000)
    time.sleep(3)
    game.call("return_to_menu", timeout_ms=30000)
    deadline = time.monotonic() + 90
    while True:
        answer = game.call("load_save", {"slot": 5}, timeout_ms=30000)
        if answer["ok"] or time.monotonic() > deadline:
            break
        time.sleep(2)
    time.sleep(5)
    if not wait_ready(game, "reloaded the save"):
        return 1
    time.sleep(5)
    outfit_worn(game, "outfit still worn after the reload")
    after = game.log(lines=10 ** 7)[mark:]
    broken = [line for line in after if ("Bananacar" in line or "Clothing" in line or "Avatar" in line)
              and ("Exception" in line or "[ERROR]" in line.upper())]
    check("no clothing or avatar error around the reload", not broken, "; ".join(broken[:3]))
    return fail


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as error:  # noqa: BLE001 - a broken step is a failed check, not a silent end
        print("FAIL aborted: %r" % error, flush=True)
        sys.exit(1)
