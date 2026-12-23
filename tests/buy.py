"""Buys the banana outfit through the clothing store's cart. Each check prints PASS or FAIL.

Usage: python -I tests/buy.py <slot>   (or as session.ps1 -Check, which sets S1_SLOT)
Needs a loaded save with three free hotbar slots and a Debug build of Bananacar.
"""
import re
import sys
import time

from outfit import PIECES, Game, SLOT, check, run, s1, wait_ready
import outfit

PRICE = 30 + 40 + 40


def state(game):
    joined = " | ".join(run(game, "bananacar outfit money"))
    money = re.search(r"outfit: money (-?\d+)", joined)
    return (int(money.group(1)) if money else None), {p: n for p, n in re.findall(r"holds (\S+) x(\d+)", joined)}


def main():
    game = Game(SLOT)
    if not wait_ready(game, "save is loaded"):
        return 1
    time.sleep(3)
    money, held = state(game)
    check("none of the pieces held before", not any(p in held for p in PIECES), held)
    opened = " | ".join(run(game, "bananacar outfit store"))
    check("clothing store opens", "opened" in opened, opened)
    time.sleep(1.5)
    added = " | ".join(run(game, "bananacar outfit cart"))
    check("all three added to the cart", all("added %s, 1 in cart" % p in added for p in PIECES), added)
    time.sleep(1)
    run(game, "bananacar outfit storeend")
    time.sleep(0.5)
    s1("shot")
    bought = " | ".join(run(game, "bananacar outfit buy"))
    check("Purchase pressed", "pressed Purchase" in bought, bought)
    time.sleep(2)
    after, held = state(game)
    check("all three in the hotbar", all(held.get(p) == "1" for p in PIECES), held)
    # A float balance near a billion moves in steps of 64.
    check("paid $%d" % PRICE, money is not None and abs(money - after - PRICE) <= 64, "%s -> %s" % (money, after))
    errors = [line for line in game.log(lines=10 ** 7) if "Failed to handover" in line
              or ("[Bananacar]" in line and "Exception" in line)]
    check("no purchase error in the log", not errors, "; ".join(errors[:3]))
    return outfit.fail


if __name__ == "__main__":
    try:
        sys.exit(main())
    except Exception as error:  # noqa: BLE001 - a broken step is a failed check, not a silent end
        print("FAIL aborted: %r" % error, flush=True)
        sys.exit(1)
