using UnityEngine;
using UnityEditor;
using UnityEngine.Tilemaps;
using System.Collections.Generic;
using System.Text;
using Game.Stages;

// Read-only reachability QA of the open painted map: stand cells from tiles + planks, edges for walking,
// falling, dropping through planks, jumping (sampled arc vs tiles), the lift; BFS from the start.
namespace Game.EditorTools
{
/// <summary>
/// Read-only reachability QA of the open painted map (Tools/Game/Map QA, or "qa" in Temp/dev_cmd.txt):
/// stand cells from tiles and planks, edges for walking, falling, dropping through planks, jumping (an arc
/// sampled against rock) and the lift, searched from the start. Writes Temp/qa/report.txt (unreachable
/// places, arena spawns over no floor or in rock, thickets standing in rock) and Temp/qa/map.txt.
/// </summary>
public class MapQA
{
    [MenuItem("Tools/Game/Map QA")]
    public static void Run() { new MapQA().Execute(); Debug.Log("[Game] map QA written to Temp/qa"); }

    const float T = 0.4f;
    int W, H; Tilemap tm;
    bool[,] solid, plank, block;   // [x, row]
    public void Execute()
    {
        foreach (var t in Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None)) if (t.name == "Ground") tm = t;
        var ml = Object.FindFirstObjectByType<MapLook>();
        W = ml.widthTiles; H = ml.heightTiles;
        solid = new bool[W, H]; plank = new bool[W, H]; block = new bool[W, H];
        for (int x = 0; x < W; x++) for (int r = 0; r < H; r++) solid[x, r] = tm.HasTile(new Vector3Int(x, -(r + 1), 0));
        foreach (var p in Object.FindObjectsByType<OneWayPlatform>(FindObjectsSortMode.None))
        {
            float l = p.transform.position.x / T - p.width / (2 * T); int row = Mathf.RoundToInt(-p.transform.position.y / T);
            for (int x = Mathf.RoundToInt(l); x < Mathf.RoundToInt(l + p.width / T); x++) if (In(x, row)) { if (p.solid) solid[x, row] = true; else plank[x, row] = true; }
        }
        var sb = new StringBuilder();
        // switch blocks: solid ones that are on (sealdoor) block; one-way planks that are off are skipped (hatch before the mid boss)
        var blocksInfo = new StringBuilder();
        foreach (var b in Object.FindObjectsByType<SwitchBlock>(FindObjectsSortMode.None))
        {
            var box = b.WorldBox;
            bool thicket = b.GetComponent<Thicket>();
            blocksInfo.AppendLine($"block {b.id} on={b.on} oneWay={b.oneWay} thicket={thicket} tiles x{box.xMin / T:0.#}..{box.xMax / T:0.#} rows {-box.yMax / T:0.#}..{-box.yMin / T:0.#}");
            if (!b.on || thicket) continue; // thicket: breakable, counted as open
            for (int x = Mathf.RoundToInt(box.xMin / T); x < Mathf.RoundToInt(box.xMax / T); x++)
                for (int r = Mathf.RoundToInt(-box.yMax / T); r < Mathf.RoundToInt(-box.yMin / T); r++)
                    if (In(x, r)) { if (b.oneWay) plank[x, r] = true; else block[x, r] = true; }
        }
        // what sits behind each thicket (the cells it covers)
        foreach (var b in Object.FindObjectsByType<Thicket>(FindObjectsSortMode.None))
        {
            var box = b.Block.WorldBox; int st = 0, tot = 0;
            for (int x = Mathf.RoundToInt(box.xMin / T); x < Mathf.RoundToInt(box.xMax / T); x++)
                for (int r = Mathf.RoundToInt(-box.yMax / T); r < Mathf.RoundToInt(-box.yMin / T); r++) { tot++; if (In(x, r) && solid[x, r]) st++; }
            sb.AppendLine($"THICKET {b.name}: {st}/{tot} of its cells are solid ground tiles (should be 0 to walk through once cut)");
        }

        // stand nodes: support at (x,row) (solid or plank) and 3 clear cells above it
        var node = new bool[W, H];
        for (int x = 0; x < W; x++) for (int r = 1; r < H; r++)
            if ((solid[x, r] || plank[x, r]) && Clear(x, r - 1) && Clear(x, r - 2) && Clear(x, r - 3)) node[x, r] = true;
        var info = Object.FindFirstObjectByType<StageInfo>();
        var player = GameObject.FindWithTag("Player");
        Vector2 start = info && info.start ? (Vector2)info.start.position : player ? (Vector2)player.transform.position : new Vector2(4 * T, -42 * T);
        int sx = Mathf.RoundToInt(start.x / T), sr = Snap(sx, Mathf.RoundToInt(-start.y / T));
        sb.AppendLine($"start tile {sx},{sr} node={In(sx, sr) && node[sx, sr]}");

        // lift: top and bottom joined
        var lift = Object.FindFirstObjectByType<LiftRide>();
        Vector2Int liftTop = default, liftBot = default; bool hasLift = false;
        if (lift && lift.plank)
        {
            int lx = Mathf.RoundToInt(lift.plank.transform.position.x / T);
            liftTop = new Vector2Int(lx, Snap(lx, Mathf.RoundToInt(-lift.topY / T)));
            liftBot = new Vector2Int(lx, Snap(lx, Mathf.RoundToInt(-lift.bottomY / T)));
            hasLift = true;
            sb.AppendLine($"lift {liftTop} <-> {liftBot}");
        }

        var reach = Bfs(sx, sr, node, hasLift, liftTop, liftBot);
        int total = 0, got = 0;
        for (int x = 0; x < W; x++) for (int r = 0; r < H; r++) if (node[x, r]) { total++; if (reach[x, r]) got++; }
        sb.AppendLine($"stand cells {total}, reachable {got}");

        // key places
        void Key(string what, Vector2 w)
        {
            int x = Mathf.RoundToInt(w.x / T), r0 = Mathf.RoundToInt(-w.y / T);
            int r = Snap(x, r0);
            bool ok = false;
            for (int dx = -2; dx <= 2 && !ok; dx++) for (int dr = -2; dr <= 2 && !ok; dr++) if (In(x + dx, r + dr) && reach[x + dx, r + dr]) ok = true;
            sb.AppendLine($"{(ok ? "ok  " : "NO  ")} {what} at tile {x},{r0}" + (r != r0 ? $" (stands at row {r})" : ""));
        }
        foreach (var a in Object.FindObjectsByType<ArenaZone>(FindObjectsSortMode.None)) Key("arena " + a.id, new Vector2((a.min + a.max) * 0.5f, a.floor));
        foreach (var c in Object.FindObjectsByType<Checkpoint>(FindObjectsSortMode.None)) Key("checkpoint " + c.name, c.transform.position);
        foreach (var c in Object.FindObjectsByType<ShrineSpot>(FindObjectsSortMode.None)) Key("shrine " + c.name, c.transform.position);
        foreach (var c in Object.FindObjectsByType<Pickup>(FindObjectsSortMode.None)) Key("pickup " + c.name, c.transform.position);
        foreach (var c in Object.FindObjectsByType<Jar>(FindObjectsSortMode.None)) Key("jar " + c.name, c.transform.position);
        foreach (var c in Object.FindObjectsByType<SecretCover>(FindObjectsSortMode.None)) Key("secret " + c.name, c.WorldBox.Center);
        foreach (var c in Object.FindObjectsByType<OathDuel>(FindObjectsSortMode.None)) Key("oath " + c.name, c.transform.position);

        // arena spawn points: the floor under each spawn x should be the arena floor, with room above
        sb.AppendLine("--- arena spawns");
        foreach (var a in Object.FindObjectsByType<ArenaZone>(FindObjectsSortMode.None))
        {
            int fr = Mathf.RoundToInt(-a.floor / T);
            var xs = new List<float>();
            for (int i = 0; i < 3; i++) { xs.Add(a.max - 0.9f - i * 0.6f); xs.Add(a.min + 0.9f + i * 0.6f); }
            if (a.boss) xs.Add(a.max - 2.6f);
            var bad = new StringBuilder();
            foreach (var wx in xs)
            {
                int x = Mathf.RoundToInt(wx / T);
                if (!In(x, fr)) continue;
                bool support = solid[x, fr] || plank[x, fr];
                bool room = Clear(x, fr - 1) && Clear(x, fr - 2);
                if (!support || !room) bad.Append($" x{x}:{(support ? "" : "no floor")}{(room ? "" : " in rock")}");
            }
            sb.AppendLine($"arena {a.id} x{a.min / T:0.#}..{a.max / T:0.#} floor row {fr} waves {a.waves.Count} boss={a.boss}" + (bad.Length > 0 ? " BAD:" + bad : " spawns ok"));
        }
        sb.AppendLine("--- placed enemies");
        foreach (var e in Object.FindObjectsByType<PlacedEnemy>(FindObjectsSortMode.None))
        {
            int x = Mathf.RoundToInt(e.transform.position.x / T), r = Mathf.RoundToInt(-e.transform.position.y / T);
            int s = Snap(x, r);
            sb.AppendLine($"{e.kind} at tile {x},{r} -> stands row {s} {(s - r > 2 ? "FALLS " + (s - r) : "")}{(In(x, r - 1) && solid[x, r - 1] ? " IN ROCK" : "")} reach={(In(x, s) && reach[x, s])}");
        }

        // unreachable stand regions (clustered)
        sb.AppendLine("--- unreachable stand regions (>= 4 cells)");
        var seen = new bool[W, H];
        for (int x = 0; x < W; x++) for (int r = 0; r < H; r++)
        {
            if (!node[x, r] || reach[x, r] || seen[x, r]) continue;
            var q = new Queue<Vector2Int>(); q.Enqueue(new Vector2Int(x, r)); seen[x, r] = true;
            int n = 0, x0 = x, x1 = x, r0 = r, r1 = r;
            while (q.Count > 0)
            {
                var c = q.Dequeue(); n++;
                x0 = Mathf.Min(x0, c.x); x1 = Mathf.Max(x1, c.x); r0 = Mathf.Min(r0, c.y); r1 = Mathf.Max(r1, c.y);
                for (int dx = -1; dx <= 1; dx++) for (int dr = -1; dr <= 1; dr++)
                {
                    int nx = c.x + dx, nr = c.y + dr;
                    if (In(nx, nr) && node[nx, nr] && !reach[nx, nr] && !seen[nx, nr]) { seen[nx, nr] = true; q.Enqueue(new Vector2Int(nx, nr)); }
                }
            }
            if (n >= 4) sb.AppendLine($"  x{x0}..{x1} rows {r0}..{r1} ({n} cells)");
        }

        // ascii map: '#' rock, '=' plank, 'B' closed block, '.' air, 'o' reachable stand cell, 'x' unreachable stand cell
        var map = new StringBuilder();
        map.Append("    "); for (int x = 0; x < W; x++) map.Append(x % 10 == 0 ? (char)('0' + (x / 10) % 10) : ' '); map.Append('\n');
        for (int r = 0; r < H; r++)
        {
            map.Append(r.ToString("D3")).Append(' ');
            for (int x = 0; x < W; x++)
            {
                char c = solid[x, r] ? '#' : block[x, r] ? 'B' : plank[x, r] ? '=' : '.';
                if (node[x, r] && r > 0) { /* mark the air cell above the support */ }
                if (r + 1 < H && node[x, r + 1]) c = reach[x, r + 1] ? 'o' : 'x';
                map.Append(c);
            }
            map.Append('\n');
        }
        System.IO.Directory.CreateDirectory("Temp/qa");
        System.IO.File.WriteAllText("Temp/qa/report.txt", sb.ToString() + "\n--- blocks\n" + blocksInfo);
        System.IO.File.WriteAllText("Temp/qa/map.txt", map.ToString());
    }

    bool In(int x, int r) => x >= 0 && x < W && r >= 0 && r < H;
    bool Clear(int x, int r) => !In(x, r) ? r < 0 : !solid[x, r] && !block[x, r];
    bool Body(int x, int r) => Clear(x, r) && Clear(x, r - 1) && Clear(x, r - 2); // feet cell r is air: body r..r-2
    int Snap(int x, int r)
    {
        for (int k = r; k < H; k++) if (In(x, k) && (solid[x, k] || plank[x, k] || block[x, k])) return k;
        return r;
    }

    bool[,] Bfs(int sx, int sr, bool[,] node, bool hasLift, Vector2Int lt, Vector2Int lb)
    {
        var reach = new bool[W, H];
        var q = new Queue<Vector2Int>();
        void Push(int x, int r) { if (In(x, r) && node[x, r] && !reach[x, r]) { reach[x, r] = true; q.Enqueue(new Vector2Int(x, r)); } }
        Push(sx, sr);
        while (q.Count > 0)
        {
            var c = q.Dequeue(); int x = c.x, r = c.y;
            if (hasLift) { if (Mathf.Abs(x - lt.x) <= 2 && r == lt.y) Push(lb.x, lb.y); if (Mathf.Abs(x - lb.x) <= 2 && r == lb.y) Push(lt.x, lt.y); }
            // walk and small steps
            for (int dx = -1; dx <= 1; dx += 2)
            {
                for (int dr = -1; dr <= 1; dr++) if (In(x + dx, r + dr) && node[x + dx, r + dr] && Body(x + dx, r + dr - 1)) Push(x + dx, r + dr);
                // walk off an edge and fall, drifting sideways a little per row fallen
                if (In(x + dx, r) && Body(x + dx, r - 1) && !(solid[x + dx, r] || plank[x + dx, r]))
                    Fall(x + dx, r, dx, Push);
            }
            // drop through a plank
            if (plank[x, r] && !solid[x, r]) Fall(x, r + 1, 0, Push, true);
            // jumps: up to 4 rows up, up to 7 columns across (fewer when climbing high), arc sampled against rock
            for (int dr = -4; dr <= 6; dr++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    if (dx == 0 && dr >= 0) continue;
                    int nx = x + dx, nr = r + dr;
                    if (!In(nx, nr) || !node[nx, nr] || reach[nx, nr]) continue;
                    int maxDx = dr <= -4 ? 4 : dr == -3 ? 6 : 8;
                    if (Mathf.Abs(dx) > maxDx) continue;
                    if (ArcClear(x, r, nx, nr)) Push(nx, nr);
                }
        }
        return reach;
    }

    void Fall(int x, int r, int dir, System.Action<int, int> push, bool throughPlank = false)
    {
        for (int k = r; k < H; k++)
        {
            if (!Clear(x, k)) return; // hit rock side on
            if (k > r && (solid[x, k] || plank[x, k] || block[x, k])) { push(x, k); int drift = Mathf.Min(4, (k - r) / 2); for (int d = 1; d <= drift; d++) { int nx = x + dir * d; if (dir != 0 && In(nx, k) && (solid[nx, k] || plank[nx, k])) push(nx, k); } return; }
            if (k == r && !throughPlank && (solid[x, k] || plank[x, k])) { push(x, k); return; }
        }
    }

    // apex 4.4 rows above take-off; sample a parabola and keep the whole body (3 cells) out of rock; planks are passed from below
    bool ArcClear(int x0, int r0, int x1, int r1)
    {
        float apex = 4.4f; // rows of rise available
        float rise = r0 - r1; // positive = target higher
        if (rise > apex - 0.4f) return false;
        int steps = 12;
        for (int i = 1; i < steps; i++)
        {
            float t = i / (float)steps;
            float px = Mathf.Lerp(x0, x1, t);
            // height above take-off: rise to apex then come down to the target
            float hTop = apex, hEnd = rise;
            float h = t < 0.5f ? Mathf.Lerp(0, hTop, Mathf.Sin(t * Mathf.PI)) : Mathf.Lerp(hEnd, hTop, Mathf.Sin(t * Mathf.PI));
            float pr = r0 - h; // feet row (y down)
            int cx = Mathf.RoundToInt(px), cr = Mathf.FloorToInt(pr);
            if (!Body(cx, cr - 1 + 1 - 1)) return false;
        }
        return Body(x1, r1 - 1);
    }

    // ------------------------------------------------------------------ paths for the play bot
    bool[,] nodeGrid; Vector2Int liftTopC, liftBotC; bool liftOk;

    /// <summary>Grid of the scene as it is now (in play: live switch blocks and thicket state).</summary>
    void Build()
    {
        foreach (var t in Object.FindObjectsByType<Tilemap>(FindObjectsSortMode.None)) if (t.name == "Ground") tm = t;
        var ml = Object.FindFirstObjectByType<MapLook>();
        W = ml.widthTiles; H = ml.heightTiles;
        solid = new bool[W, H]; plank = new bool[W, H]; block = new bool[W, H];
        for (int x = 0; x < W; x++) for (int r = 0; r < H; r++) solid[x, r] = tm.HasTile(new Vector3Int(x, -(r + 1), 0));
        foreach (var p in Object.FindObjectsByType<OneWayPlatform>(FindObjectsSortMode.None))
        {
            float l = p.transform.position.x / T - p.width / (2 * T); int row = Mathf.RoundToInt(-p.transform.position.y / T);
            for (int x = Mathf.RoundToInt(l); x < Mathf.RoundToInt(l + p.width / T); x++) if (In(x, row)) { if (p.solid) solid[x, row] = true; else plank[x, row] = true; }
        }
        foreach (var b in Object.FindObjectsByType<SwitchBlock>(FindObjectsSortMode.None))
        {
            if (!b.On || b.GetComponent<Thicket>()) continue;
            var box = b.WorldBox;
            for (int x = Mathf.RoundToInt(box.xMin / T); x < Mathf.RoundToInt(box.xMax / T); x++)
                for (int r = Mathf.RoundToInt(-box.yMax / T); r < Mathf.RoundToInt(-box.yMin / T); r++)
                    if (In(x, r)) { if (b.oneWay) plank[x, r] = true; else block[x, r] = true; }
        }
        nodeGrid = new bool[W, H];
        for (int x = 0; x < W; x++) for (int r = 1; r < H; r++)
            if ((solid[x, r] || plank[x, r]) && Clear(x, r - 1) && Clear(x, r - 2) && Clear(x, r - 3)) nodeGrid[x, r] = true;
        var lift = Object.FindFirstObjectByType<LiftRide>();
        liftOk = lift && lift.plank;
        if (liftOk)
        {
            int lx = Mathf.RoundToInt(lift.plank.transform.position.x / T);
            liftTopC = new Vector2Int(lx, Snap(lx, Mathf.RoundToInt(-lift.topY / T)));
            liftBotC = new Vector2Int(lx, Snap(lx, Mathf.RoundToInt(-lift.bottomY / T)));
            nodeGrid[liftTopC.x, liftTopC.y] = true; nodeGrid[liftBotC.x, liftBotC.y] = true;
        }
    }

    /// <summary>
    /// Waypoints (feet x, feet y, 0) from <paramref name="from"/> to the stand cell nearest <paramref name="to"/>:
    /// the take-off and landing of every jump, fall, drop and the end. If the way runs through the lift the
    /// list stops on the lift and <paramref name="viaLift"/> is set (ride it, then ask again from the other end).
    /// </summary>
    public static List<Vector3> PathWaypoints(Vector2 from, Vector2 to, out bool viaLift, out string note)
    {
        var q = new MapQA(); q.Build();
        return q.FindPath(from, to, out viaLift, out note);
    }

    List<Vector3> FindPath(Vector2 from, Vector2 to, out bool viaLift, out string note)
    {
        viaLift = false;
        int sx = Mathf.Clamp(Mathf.RoundToInt(from.x / T - 0.5f), 0, W - 1), sr = Snap(sx, Mathf.RoundToInt(-from.y / T - 0.2f));
        // start at the nearest stand cell
        if (!In(sx, sr) || !nodeGrid[sx, sr]) { for (int d = 1; d < 3; d++) { if (In(sx + d, sr) && nodeGrid[sx + d, sr]) { sx += d; break; } if (In(sx - d, sr) && nodeGrid[sx - d, sr]) { sx -= d; break; } } }
        var par = new Dictionary<int, int>(); var kind = new Dictionary<int, int>();
        int Key(int x, int r) => r * W + x;
        var reach = new bool[W, H];
        var qq = new Queue<Vector2Int>();
        int cur = -1, curKind = 0;
        void Push(int x, int r)
        {
            if (!In(x, r) || !nodeGrid[x, r] || reach[x, r]) return;
            reach[x, r] = true; par[Key(x, r)] = cur; kind[Key(x, r)] = curKind; qq.Enqueue(new Vector2Int(x, r));
        }
        cur = -1; Push(sx, sr);
        while (qq.Count > 0)
        {
            var c = qq.Dequeue(); int x = c.x, r = c.y; cur = Key(x, r);
            if (liftOk)
            {
                curKind = 4;
                if (Mathf.Abs(x - liftTopC.x) <= 2 && r == liftTopC.y) Push(liftBotC.x, liftBotC.y);
                if (Mathf.Abs(x - liftBotC.x) <= 2 && r == liftBotC.y) Push(liftTopC.x, liftTopC.y);
            }
            for (int dx = -1; dx <= 1; dx += 2)
            {
                curKind = 0;
                for (int dr = -1; dr <= 1; dr++) if (In(x + dx, r + dr) && nodeGrid[x + dx, r + dr] && Body(x + dx, r + dr - 1)) Push(x + dx, r + dr);
                curKind = 1;
                if (In(x + dx, r) && Body(x + dx, r - 1) && !(solid[x + dx, r] || plank[x + dx, r])) Fall(x + dx, r, dx, Push);
            }
            curKind = 2;
            if (plank[x, r] && !solid[x, r]) Fall(x, r + 1, 0, Push, true);
            curKind = 3;
            for (int dr = -4; dr <= 6; dr++)
                for (int dx = -8; dx <= 8; dx++)
                {
                    if (dx == 0 && dr >= 0) continue;
                    int nx = x + dx, nr = r + dr;
                    if (!In(nx, nr) || !nodeGrid[nx, nr] || reach[nx, nr]) continue;
                    int maxDx = dr <= -4 ? 4 : dr == -3 ? 6 : 8;
                    if (Mathf.Abs(dx) > maxDx) continue;
                    if (ArcClear(x, r, nx, nr)) Push(nx, nr);
                }
        }
        // nearest reached cell to the target
        int tx = Mathf.RoundToInt(to.x / T - 0.5f), tr = Mathf.RoundToInt(-to.y / T);
        int best = -1; float bd = 1e9f;
        for (int x = Mathf.Max(0, tx - 6); x <= Mathf.Min(W - 1, tx + 6); x++)
            for (int r = Mathf.Max(0, tr - 6); r <= Mathf.Min(H - 1, tr + 6); r++)
                if (reach[x, r]) { float d = (x - tx) * (x - tx) + (r - tr) * (r - tr) * 2f; if (d < bd) { bd = d; best = Key(x, r); } }
        if (best < 0) { note = $"no path from {sx},{sr} to {tx},{tr}"; return null; }
        var chain = new List<int>();
        for (int k = best; k >= 0; k = par[k]) chain.Add(k);
        chain.Reverse();
        var wps = new List<Vector3>();
        Vector3 W3(int k) => new Vector3((k % W + 0.5f) * T, -(k / W) * T, 0);
        for (int i = 1; i < chain.Count; i++)
        {
            int kd = kind[chain[i]];
            if (kd == 4) { wps.Add(W3(chain[i - 1])); viaLift = true; note = "lift"; return wps; }
            if (kd != 0) { if (wps.Count == 0 || wps[wps.Count - 1] != W3(chain[i - 1])) wps.Add(W3(chain[i - 1])); wps.Add(W3(chain[i])); }
        }
        wps.Add(W3(chain[chain.Count - 1]));
        note = $"{chain.Count} cells, {wps.Count} waypoints";
        return wps;
    }
}
}
