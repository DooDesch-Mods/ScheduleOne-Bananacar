"""Bananacar end-to-end checks in a running test slot. Each check prints PASS or FAIL.

1. Load: the mod registered the vehicle and logged no Bananacar error or Il2CppInterop warning.
2. Jeremy: buying through the dealership dialogue costs $4,999 and spawns a Bananacar.
3. The bought car: Chassis profile, interpolated body, colliders listed for review.
4. Horn: honking it fires the banana confetti.
5. Save and reload: the Bananacar is still there and later vehicles still load.

Usage: python -I tests/smoke.py <slot>
Needs a loaded save (session.ps1 -Build _wt-Bananacar-... or duo.ps1) and Debug builds of Chassis and Bananacar.
"""
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Workspace/tools/bridge"))
from s1 import Game  # noqa: E402

SLOT = sys.argv[1] if len(sys.argv) > 1 else None
CODE = "doodesch_bananacar"
STEPS = ("purchase a vehicle", "view more options", "the bananacar", "yes")
fail = 0


def check(name, ok, detail=""):
    global fail
    print(("PASS " if ok else "FAIL ") + name + (" - " + detail[:300] if detail and not ok else ""), flush=True)
    fail |= 0 if ok else 1
    return ok


def call(game, name, args=None, timeout_ms=12000):
    answer = game.call(name, args, timeout_ms=timeout_ms)
    if not answer["ok"]:
        raise RuntimeError("%s: %s" % (name, answer["error"]))
    return answer["result"]


def run(game, command, until=None, wait=6000):
    answer = game.run(command, until=until, max_wait_ms=wait)
    if not answer["ok"]:
        return []
    return [line["text"] for line in answer["result"]["lines"]]


def bananacars(game):
    found = call(game, "find_world_objects", {"name": "Peel", "exact": True, "activeOnly": True, "limit": 20})
    return [item for item in found["objects"] if item.get("root") == "Bananacar(Clone)" and item.get("active")]


def log_since(game, mark):
    """Log lines written after `mark` lines (the log length at an earlier point)."""
    return game.log(lines=10 ** 7)[mark:]


def jeremy(game):
    search = call(game, "find_objects", {"name": "Jeremy", "limit": 25})
    for candidate in search["objects"]:
        if candidate["name"] != "Jeremy" or not candidate["active"]:
            continue
        obj = call(game, "inspect_object", {"handle": candidate["handle"]})
        if "Jeremy" in obj["components"]:
            return obj
    return None


def close_dialogue(game):
    """Jeremy ends the sale with "Your new ride is waiting outside"; it blocks interaction until continued."""
    for _ in range(4):
        answer = game.call("dialogue_continue")
        if not answer["ok"]:
            print("  dialogue closed (%s)" % answer["error"].get("message", answer["error"]), flush=True)
            return
        time.sleep(.6)


def buy(game, before):
    """Buys one Bananacar from Jeremy; returns the new car, or None. `before` = Bananacars already in the world."""
    dealer = jeremy(game)
    if not check("Jeremy is in the save", dealer is not None):
        return False
    call(game, "phone", {"open": False})
    pos = dealer["position"]
    call(game, "teleport", {"x": pos["x"] - .7, "y": pos["y"] + .21, "z": pos["z"] + 1.21, "yaw": 150})
    time.sleep(1.5)
    call(game, "interact", {"query": "mixamorig:Spine2/Dialogue Interaction"})
    for wanted in STEPS:
        deadline = time.monotonic() + 10
        found = []
        while time.monotonic() < deadline:
            choices = [item["label"] for item in call(game, "ui_find")["elements"] if "/DialogueCanvas/" in item["path"]]
            found = [choice for choice in choices if wanted in choice.lower()]
            if len(found) == 1:
                break
            time.sleep(.45)
        if not check("dialogue offers '%s'" % wanted, len(found) == 1, "visible: %s" % found):
            return False
        if wanted in ("the bananacar", "yes"):
            check("price shown as $4,999 in '%s'" % found[0], "$4,999" in found[0])
        clicked = call(game, "ui_click", {"query": found[0]})
        if not check("clicked '%s'" % found[0], bool(clicked.get("clicked")), str(clicked)):
            return False
    close_dialogue(game)
    deadline = time.monotonic() + 10
    while time.monotonic() < deadline and len(bananacars(game)) <= before:
        time.sleep(.45)
    cars = bananacars(game)
    if not check("Jeremy's sale spawned one Bananacar", len(cars) == before + 1, "found %d, had %d" % (len(cars), before)):
        return None
    # The newest car is the one Jeremy parked on his lot; the handle order of the search is not a spawn order.
    known = {tuple(car["position"]) for car in cars[:before]}
    fresh = [car for car in cars if tuple(car["position"]) not in known]
    return (fresh or cars)[-1]


def main():
    game = Game(SLOT)
    ready, detail = game.wait_ready(timeout=300, interval=3, say=lambda m: None)
    if not check("save is loaded", ready, detail):
        return 1

    log = game.log(lines=10 ** 7)
    check("registration logged", any("Registered " + CODE in line for line in log))
    check("Estonia credited in the log", any("Bananacar idea by Estonia" in line for line in log))
    check("no Il2CppInterop warning about Bananacar", not any("Bananacar" in line and "unsupported" in line for line in log))
    errors = [line for line in log if "[Bananacar]" in line and ("[ERROR]" in line.upper() or "Exception" in line)]
    check("no Bananacar error in the log", not errors, "; ".join(errors[-3:]))

    info = " | ".join(run(game, "bananacar info", until="info:"))
    check("prefab registered with the VehicleManager", "prefab registered" in info, info)

    before = len(bananacars(game))
    print("  Bananacars before the purchase: %d" % before)
    run(game, "changecash 10000", wait=2000)
    car = buy(game, before)
    if car is None:
        return 1
    check("Jeremy listing reported", any("Jeremy offers " + CODE in line for line in game.log(lines=10 ** 7)))

    # Jeremy parks the car on his lot, out of the 15 m that 'chassis car enter' searches from the counter.
    x, y, z = car["position"]
    call(game, "teleport", {"x": x + 2.5, "y": y + .5, "z": z})
    time.sleep(1.5)
    run(game, "chassis exit", wait=3000)
    entered = " | ".join(run(game, "chassis car enter " + CODE + " 0", until="car enter", wait=6000))
    check("driver seat taken", "(driver)" in entered, entered)
    time.sleep(1.5)
    info = run(game, "bananacar info", until="info:", wait=4000)
    joined = " | ".join(info)
    check("Chassis profile on the bought car", "Chassis profile " + CODE in joined, joined)
    check("body interpolated", "interpolation Interpolate" in joined, joined)
    for line in info:
        if "collider" in line:
            print("  " + line.split("info: ", 1)[-1])

    mark = len(game.log(lines=10 ** 7))
    run(game, "bananacar honk", until="honk:", wait=3000)
    time.sleep(1.0)
    check("horn fires the confetti", any("Horn confetti on" in line for line in log_since(game, mark)))
    run(game, "chassis exit", wait=3000)
    time.sleep(1.5)

    owned = len(bananacars(game))
    call(game, "save_now")
    time.sleep(2)
    mark = len(game.log(lines=10 ** 7))
    call(game, "return_to_menu")
    # load_save answers BUSY until the menu has taken over from the world.
    deadline = time.monotonic() + 90
    while True:
        answer = game.call("load_save", {"slot": 5}, timeout_ms=30000)
        if answer["ok"]:
            break
        if answer["error"].get("code") != "BUSY" or time.monotonic() > deadline:
            raise RuntimeError("load_save: %s" % answer["error"])
        time.sleep(2)
    time.sleep(5)
    ready, detail = game.wait_ready(timeout=300, interval=3, say=lambda m: None)
    if not check("reloaded the save", ready, detail):
        return 1
    time.sleep(3)
    cars = bananacars(game)
    check("every Bananacar is still there after the reload (%d)" % owned, len(cars) == owned, "found %d" % len(cars))
    after = log_since(game, mark)
    broken = [line for line in after if "NullReferenceException" in line and "Vehicle" in line]
    check("vehicles loaded without NullReferenceException", not broken, "; ".join(broken[:2]))
    return fail


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as error:  # noqa: BLE001 - a broken step is a failed check, not a silent end
        print("FAIL aborted: %s" % error, flush=True)
        sys.exit(1)
