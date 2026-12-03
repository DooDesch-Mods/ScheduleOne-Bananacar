"""Bananacar in co-op: a car the host spawns reaches the client, and its horn confetti plays there too.

Usage: python -I tests/coop.py <host slot> <client slot>
Needs a joined pair (duo.ps1 -Build _wt-Bananacar-... -Join) with Debug builds of Chassis and Bananacar.
"""
import sys
import time
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
sys.path.insert(0, str(ROOT / "Workspace/tools/bridge"))
from s1 import Game  # noqa: E402

CODE = "doodesch_bananacar"
fail = 0


def check(name, ok, detail=""):
    global fail
    print(("PASS " if ok else "FAIL ") + name + (" - " + detail if detail and not ok else ""), flush=True)
    fail |= 0 if ok else 1
    return ok


def bananacars(game):
    answer = game.call("find_world_objects", {"name": "Peel", "exact": True, "activeOnly": True, "limit": 20})
    if not answer["ok"]:
        raise RuntimeError("find_world_objects: %s" % answer["error"])
    return [item for item in answer["result"]["objects"] if item.get("root") == "Bananacar(Clone)" and item.get("active")]


def finish_character_creator(game):
    """A client joining with a new Steam id first sits in the vanilla character creator, and its camera stays there,
    out of range of every effect. Clicks Next until Done shows, then Done."""
    for _ in range(10):
        answer = game.call("ui_find", {"query": "Character Creator Interface"})
        labels = [e.get("label") for e in answer["result"]["elements"]] if answer["ok"] else []
        if not labels:
            return
        pick = "Done" if "Done" in labels else "Next" if "Next" in labels else None
        if pick is None:
            print("  character creator open without Next or Done: %s" % labels[:8], flush=True)
            return
        game.call("ui_click", {"query": pick})
        time.sleep(1.5)
        if pick == "Done":
            print("  client finished the character creator", flush=True)
            time.sleep(4)
            return


def main(host_slot, client_slot):
    host, client = Game(host_slot), Game(client_slot)
    for name, game in (("host", host), ("client", client)):
        ready, detail = game.wait_ready(timeout=300, interval=3, say=lambda m: None)
        if not check(name + " is in the world", ready, detail):
            return 1
    finish_character_creator(client)
    check("client registered the Bananacar", any("Registered " + CODE in line for line in client.log(lines=10 ** 7)))

    where = host.call("player_position")
    if check("host position read", where["ok"], str(where.get("error"))):
        p = where["result"]["position"]
        x, y, z = (p["x"], p["y"], p["z"]) if isinstance(p, dict) else p
        client.call("teleport", {"x": x + 2, "y": y + .5, "z": z})
    before = len(bananacars(client))
    spawn = host.run("bananacar spawn", until="spawn:", max_wait_ms=6000)
    lines = [line["text"] for line in spawn["result"]["lines"]] if spawn["ok"] else []
    check("host spawned a Bananacar", any("spawn: " + CODE in line for line in lines), " | ".join(lines))

    deadline = time.monotonic() + 15
    while time.monotonic() < deadline and len(bananacars(client)) <= before:
        time.sleep(.5)
    check("client sees the new Bananacar", len(bananacars(client)) > before)

    # Chassis honks only for a driver or owner; a spawned car has no owner, so the host takes the wheel.
    enter = host.run("chassis car enter " + CODE + " 0", until="car enter", max_wait_ms=6000)
    lines = [line["text"] for line in enter["result"]["lines"]] if enter["ok"] else []
    check("host sits at the wheel", any("(driver)" in line for line in lines), " | ".join(lines))
    time.sleep(2.0)
    mark = len(client.log(lines=10 ** 7))
    host.run("bananacar honk", until="honk:", max_wait_ms=3000)
    time.sleep(2.0)
    later = client.log(lines=10 ** 7)[mark:]
    check("client plays the horn confetti", any("Horn confetti on" in line for line in later))
    host.run("chassis exit", max_wait_ms=3000)
    errors = [line for line in client.log(lines=10 ** 7) if "[Bananacar]" in line and ("ERROR" in line.upper() or "Exception" in line)]
    check("no Bananacar error in the client log", not errors, "; ".join(errors[-3:]))
    return fail


if __name__ == "__main__":
    try:
        sys.exit(main(sys.argv[1], sys.argv[2]))
    except Exception as error:  # noqa: BLE001 - a broken step is a failed check, not a silent end
        print("FAIL aborted: %s" % error, flush=True)
        sys.exit(1)
