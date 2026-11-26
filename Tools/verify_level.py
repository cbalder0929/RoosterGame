"""Brute-force reachability check: can a 64x96 player with the recommended physics
get from the spawn to the arena trigger without touching hazards?"""
import json, sys
from collections import deque
import level as L

GRAV, JUMP_V, SPEED = 1800.0, -780.0, 340.0
PW, PH = 64, 96
DT = 1 / 120.0
STEP = 8

solids, ones, haz = L.collision_rects()


def overlaps(ax, ay, aw, ah, r):
    x, y, w, h = r
    return ax < x + w and ax + aw > x and ay < y + h and ay + ah > y


def blocked(px, py):
    return any(overlaps(px, py, PW, PH, r) for r in solids)


def hurt(px, py):
    return any(overlaps(px, py, PW, PH, r) for r in haz)


def support(px, feet):
    """Surface rect under the player's feet (or None)."""
    for r in solids + ones:
        x, y, w, h = r
        if y == feet and px < x + w and px + PW > x:
            return r
    return None


def fly(px, feet, vx, vy):
    """Simulate a jump/fall; returns landing (px, feet) or None."""
    py = feet - PH
    for _ in range(int(4 / DT)):
        nx = px + vx * DT
        if hurt(nx, py):
            return None
        if blocked(nx, py):
            nx = px  # pressed against a wall: stay this frame, keep holding the direction
        px = nx
        vy += GRAV * DT
        ny = py + vy * DT
        landed = None
        for r in solids + ones:
            x, y, w, h = r
            if px < x + w and px + PW > x:
                if vy > 0 and py + PH <= y + 0.01 and ny + PH >= y:
                    landed = y if landed is None else min(landed, y)
                elif vy < 0 and r in solids and py >= y + h - 0.01 and ny < y + h:
                    ny = y + h
                    vy = 0
        if landed is not None:
            if hurt(px, landed - PH):
                return None
            return (round(px), landed)
        py = ny
        if hurt(px, py) or py > L.VH + 50:
            return None
    return None


def main():
    start = (L.level['spawn']['x'], L.GY)
    goal_x = L.level['arena']['triggerX']
    seen = {start}
    q = deque([start])
    best = 0
    while q:
        px, feet = q.popleft()
        best = max(best, px)
        if px + PW >= goal_x:
            print(f'OK: arena reachable (explored {len(seen)} states)')
            return 0
        nexts = []
        for dx in (-STEP, STEP):  # walk
            nx = px + dx
            if not blocked(nx, feet - PH) and not hurt(nx, feet - PH):
                if support(nx, feet):
                    nexts.append((nx, feet))
                else:
                    land = fly(nx, feet, SPEED if dx > 0 else -SPEED, 0)
                    if land:
                        nexts.append(land)
        for vx in (-SPEED, -SPEED / 2, 0, SPEED / 2, SPEED):  # jump
            land = fly(px, feet, vx, JUMP_V)
            if land:
                nexts.append(land)
        for s in nexts:
            s = (int(round(s[0] / 4) * 4), s[1])
            if s not in seen:
                seen.add(s)
                q.append(s)
    print(f'FAIL: furthest x reached = {best}')
    return 1


if __name__ == '__main__':
    sys.exit(main())
