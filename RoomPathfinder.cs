using System.Windows;

namespace DeskPet;

/// <summary>
/// 小窝 2D 8px 网格避障寻路器（A* + 拐点直线平滑），
/// 屏蔽落地家具底座脚印，防止奶娃在房间内闲逛、回床睡觉或走去工位时穿模。
/// </summary>
internal sealed class RoomPathfinder
{
    public const int CellSize = 8;
    public const double PetFootOffsetX = 90.0;
    public const double PetFootOffsetY = 196.0;

    private static readonly (int Dc, int Dr, double Cost)[] Directions =
    {
        ( 1,  0, 1.0),
        (-1,  0, 1.0),
        ( 0,  1, 1.0),
        ( 0, -1, 1.0),
        ( 1,  1, 1.4142),
        ( 1, -1, 1.4142),
        (-1,  1, 1.4142),
        (-1, -1, 1.4142)
    };

    public static Point HostToFoot(Point hostPos) =>
        new(hostPos.X + PetFootOffsetX, hostPos.Y + PetFootOffsetY);

    public static Point FootToHost(Point footPos) =>
        new(footPos.X - PetFootOffsetX, footPos.Y - PetFootOffsetY);

    /// <summary>
    /// 计算落地家具在 2.5D 地板上的实际底座碰撞框；墙饰、地毯与台面摆件不阻挡地面行走。
    /// </summary>
    public static Rect GetFurnitureFootprint(PlacedRoomItem item, RoomItemDef def)
    {
        if (def.Layer != RoomLayer.Floor) return Rect.Empty;

        var bottom = item.Y + def.Height;
        double footH = def.Id.ToLowerInvariant() switch
        {
            "bed" => 26,
            "work_desk" => 26,
            "sofa" => 24,
            "coffee_table" => 20,
            "beanbag" => 18,
            "bookshelf" => 22,
            "arcade" => 24,
            "gramophone" => 20,
            "nightstand" => 22,
            "potted_monstera" => 18,
            "focus_lamp" => 16,
            "focus_plant" => 14,
            _ => Math.Clamp(def.Height * 0.28, 14, 24)
        };

        var insetX = Math.Min(6.0, def.Width * 0.12);
        var w = Math.Max(8.0, def.Width - insetX * 2.0);
        return new Rect(item.X + insetX, bottom - footH, w, footH);
    }

    public static (bool[,] Grid, int Cols, int Rows) BuildWalkableGrid(
        RoomTierDef tier,
        IEnumerable<PlacedRoomItem> items,
        string? ignoreUid = null,
        double petPadX = 10.0,
        double petPadY = 4.0)
    {
        var cols = Math.Max(1, (int)Math.Ceiling(tier.Width / (double)CellSize));
        var rows = Math.Max(1, (int)Math.Ceiling(tier.Height / (double)CellSize));
        var grid = new bool[cols, rows];

        var minFootX = 34.0;
        var maxFootX = Math.Max(minFootX + 16.0, tier.Width - 34.0);
        var minFootY = Math.Max(184.0, tier.FloorTopY + 14.0);
        var maxFootY = Math.Max(minFootY + 16.0, tier.Height - 6.0);

        for (var c = 0; c < cols; c++)
        {
            var cx = c * CellSize + CellSize * 0.5;
            for (var r = 0; r < rows; r++)
            {
                var cy = r * CellSize + CellSize * 0.5;
                grid[c, r] = cx >= minFootX && cx <= maxFootX && cy >= minFootY && cy <= maxFootY;
            }
        }

        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(ignoreUid) && string.Equals(item.Uid, ignoreUid, StringComparison.OrdinalIgnoreCase))
                continue;
            var def = RoomCatalog.FindItem(item.ItemId);
            if (def is null || def.Layer != RoomLayer.Floor) continue;

            var fp = GetFurnitureFootprint(item, def);
            if (fp.IsEmpty) continue;

            var blocked = new Rect(
                fp.Left - petPadX,
                fp.Top - petPadY,
                fp.Width + petPadX * 2.0,
                fp.Height + petPadY * 2.0);

            var c0 = Math.Clamp((int)Math.Floor(blocked.Left / CellSize), 0, cols - 1);
            var c1 = Math.Clamp((int)Math.Ceiling(blocked.Right / CellSize) - 1, 0, cols - 1);
            var r0 = Math.Clamp((int)Math.Floor(blocked.Top / CellSize), 0, rows - 1);
            var r1 = Math.Clamp((int)Math.Ceiling(blocked.Bottom / CellSize) - 1, 0, rows - 1);

            for (var c = c0; c <= c1; c++)
                for (var r = r0; r <= r1; r++)
                    grid[c, r] = false;
        }

        return (grid, cols, rows);
    }

    public static bool IsFootPointWalkable(bool[,] grid, int cols, int rows, Point footPt)
    {
        var c = (int)Math.Floor(footPt.X / CellSize);
        var r = (int)Math.Floor(footPt.Y / CellSize);
        return c >= 0 && r >= 0 && c < cols && r < rows && grid[c, r];
    }

    public static bool HasClearLineOfSight(bool[,] grid, int cols, int rows, Point footA, Point footB)
    {
        var dx = footB.X - footA.X;
        var dy = footB.Y - footA.Y;
        var dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < 1.0) return true;

        var steps = Math.Max(2, (int)Math.Ceiling(dist / (CellSize * 0.5)));
        for (var i = 1; i < steps; i++)
        {
            var t = i / (double)steps;
            var pt = new Point(footA.X + dx * t, footA.Y + dy * t);
            if (!IsFootPointWalkable(grid, cols, rows, pt))
                return false;
        }
        return true;
    }

    /// <summary>
    /// 使用 8px 网格 A* 寻路并平滑路径，返回一系列 _petHost 左上角路径点。
    /// 若整个通道被家具封死则回退直达终点，保证绝不卡死。
    /// </summary>
    public static List<Point> FindPath(
        RoomTierDef tier,
        IEnumerable<PlacedRoomItem> items,
        Point startHostPos,
        Point goalHostPos,
        string? ignoreUid = null)
    {
        var itemList = items as IReadOnlyList<PlacedRoomItem> ?? items.ToList();
        var (grid, cols, rows) = BuildWalkableGrid(tier, itemList, ignoreUid);

        var startFoot = HostToFoot(startHostPos);
        var goalFoot = HostToFoot(goalHostPos);

        var startCell = ToClampedCell(startFoot, cols, rows);
        var goalCell = ToClampedCell(goalFoot, cols, rows);

        if (!grid[startCell.C, startCell.R])
        {
            var snapped = FindNearestWalkableCell(grid, cols, rows, startCell.C, startCell.R, maxRadius: 14);
            if (snapped is null) return new List<Point> { ClampHostToTier(goalHostPos, tier) };
            startCell = snapped.Value;
        }

        if (!grid[goalCell.C, goalCell.R])
        {
            var snapped = FindNearestWalkableCell(grid, cols, rows, goalCell.C, goalCell.R, maxRadius: 14);
            if (snapped is null) return new List<Point> { ClampHostToTier(goalHostPos, tier) };
            goalCell = snapped.Value;
        }

        if (startCell == goalCell)
        {
            var target = IsFootPointWalkable(grid, cols, rows, goalFoot)
                ? goalHostPos
                : FootToHost(CellCenter(goalCell.C, goalCell.R));
            return new List<Point> { ClampHostToTier(target, tier) };
        }

        var rawCells = RunAStar(grid, cols, rows, startCell, goalCell);
        if (rawCells is null || rawCells.Count == 0)
            return new List<Point> { ClampHostToTier(goalHostPos, tier) };

        // Convert cells to foot points and preserve exact goal if it is walkable
        var footPts = new List<Point>(rawCells.Count + 1);
        foreach (var (c, r) in rawCells)
            footPts.Add(CellCenter(c, r));
        if (IsFootPointWalkable(grid, cols, rows, goalFoot))
            footPts[^1] = goalFoot;

        // String-pulling path smoothing using grid line-of-sight
        var smoothed = SmoothFootPath(grid, cols, rows, footPts);

        var hostPath = new List<Point>(smoothed.Count);
        for (var i = 1; i < smoothed.Count; i++)
            hostPath.Add(ClampHostToTier(FootToHost(smoothed[i]), tier));

        if (hostPath.Count == 0)
            hostPath.Add(ClampHostToTier(FootToHost(smoothed[^1]), tier));

        return hostPath;
    }

    /// <summary>
    /// 在可走地板网格上随机挑选一个距离当前位置足够远且无障碍的漫游落点。
    /// </summary>
    public static Point? PickRandomWalkableHostPoint(
        RoomTierDef tier,
        IEnumerable<PlacedRoomItem> items,
        Point currentHostPos)
    {
        var (grid, cols, rows) = BuildWalkableGrid(tier, items);
        var curFoot = HostToFoot(currentHostPos);
        var candidates = new List<Point>();

        for (var c = 0; c < cols; c++)
        {
            for (var r = 0; r < rows; r++)
            {
                if (!grid[c, r]) continue;
                var pt = CellCenter(c, r);
                var distSq = (pt.X - curFoot.X) * (pt.X - curFoot.X) + (pt.Y - curFoot.Y) * (pt.Y - curFoot.Y);
                if (distSq >= 36.0 * 36.0)
                    candidates.Add(pt);
            }
        }

        if (candidates.Count == 0) return null;
        var picked = candidates[Random.Shared.Next(candidates.Count)];
        return ClampHostToTier(FootToHost(picked), tier);
    }

    /// <summary>
    /// 为目标家具/摆件计算一个最近的无障碍互动站位（返回 _petHost 坐标与朝向目标的 Facing）。
    /// </summary>
    public static (Point HostPos, int FacingTowardItem) FindInteractionSpot(
        RoomTierDef tier,
        IEnumerable<PlacedRoomItem> items,
        PlacedRoomItem targetItem,
        RoomItemDef targetDef,
        Point currentHostPos)
    {
        var itemList = items as IReadOnlyList<PlacedRoomItem> ?? items.ToList();
        var (grid, cols, rows) = BuildWalkableGrid(tier, itemList, ignoreUid: null);
        var curFoot = HostToFoot(currentHostPos);

        var itemCx = targetItem.X + targetDef.Width * 0.5;
        var itemBottom = targetItem.Y + targetDef.Height;
        var floorAnchorY = targetDef.Layer == RoomLayer.Floor
            ? itemBottom
            : Math.Clamp(itemBottom + 16.0, tier.FloorTopY + 18.0, tier.Height - 10.0);

        // Candidate foot points around the item: front-center, left-front, right-front, slightly above
        var desiredCandidates = new List<Point>
        {
            new(itemCx, Math.Min(tier.Height - 8.0, floorAnchorY + 12.0)),
            new(Math.Max(36.0, targetItem.X - 18.0), Math.Clamp(floorAnchorY - 4.0, tier.FloorTopY + 16.0, tier.Height - 8.0)),
            new(Math.Min(tier.Width - 36.0, targetItem.X + targetDef.Width + 18.0), Math.Clamp(floorAnchorY - 4.0, tier.FloorTopY + 16.0, tier.Height - 8.0)),
            new(itemCx, Math.Max(tier.FloorTopY + 16.0, floorAnchorY - 26.0))
        };

        Point? bestFoot = null;
        var bestScore = double.MaxValue;

        foreach (var cand in desiredCandidates)
        {
            var cell = ToClampedCell(cand, cols, rows);
            (int C, int R)? resolved = grid[cell.C, cell.R]
                ? cell
                : FindNearestWalkableCell(grid, cols, rows, cell.C, cell.R, maxRadius: 8);

            if (resolved is null) continue;
            var resolvedPt = CellCenter(resolved.Value.C, resolved.Value.R);

            var dToCand = Distance(resolvedPt, cand);
            var dToCur = Distance(resolvedPt, curFoot);
            var score = dToCand * 2.2 + dToCur * 0.35;
            if (score < bestScore)
            {
                bestScore = score;
                bestFoot = resolvedPt;
            }
        }

        var chosenFoot = bestFoot ?? new Point(
            Math.Clamp(itemCx, 36.0, tier.Width - 36.0),
            Math.Clamp(floorAnchorY + 8.0, tier.FloorTopY + 16.0, tier.Height - 8.0));

        var facing = itemCx >= chosenFoot.X ? 1 : -1;
        return (ClampHostToTier(FootToHost(chosenFoot), tier), facing);
    }

    private static List<(int C, int R)>? RunAStar(
        bool[,] grid,
        int cols,
        int rows,
        (int C, int R) start,
        (int C, int R) goal)
    {
        var total = cols * rows;
        var gScore = new double[total];
        var cameFrom = new int[total];
        var closed = new bool[total];
        Array.Fill(gScore, double.PositiveInfinity);
        Array.Fill(cameFrom, -1);

        int Idx(int c, int r) => r * cols + c;

        var startIdx = Idx(start.C, start.R);
        var goalIdx = Idx(goal.C, goal.R);
        gScore[startIdx] = 0.0;

        var open = new PriorityQueue<int, double>();
        open.Enqueue(startIdx, Octile(start.C, start.R, goal.C, goal.R));

        while (open.Count > 0)
        {
            var current = open.Dequeue();
            if (closed[current]) continue;
            if (current == goalIdx)
                return ReconstructCells(cameFrom, cols, goalIdx);

            closed[current] = true;
            var cc = current % cols;
            var cr = current / cols;

            foreach (var (dc, dr, stepCost) in Directions)
            {
                var nc = cc + dc;
                var nr = cr + dr;
                if (nc < 0 || nr < 0 || nc >= cols || nr >= rows) continue;
                if (!grid[nc, nr]) continue;

                // Prevent corner-cutting across diagonal furniture corners
                if (dc != 0 && dr != 0 && (!grid[cc + dc, cr] || !grid[cc, cr + dr]))
                    continue;

                var nIdx = Idx(nc, nr);
                if (closed[nIdx]) continue;

                var tentativeG = gScore[current] + stepCost;
                if (tentativeG < gScore[nIdx])
                {
                    cameFrom[nIdx] = current;
                    gScore[nIdx] = tentativeG;
                    open.Enqueue(nIdx, tentativeG + Octile(nc, nr, goal.C, goal.R));
                }
            }
        }

        return null;
    }

    private static List<(int C, int R)> ReconstructCells(int[] cameFrom, int cols, int goalIdx)
    {
        var rev = new List<(int C, int R)>();
        var cur = goalIdx;
        while (cur >= 0)
        {
            rev.Add((cur % cols, cur / cols));
            cur = cameFrom[cur];
        }
        rev.Reverse();
        return rev;
    }

    private static List<Point> SmoothFootPath(bool[,] grid, int cols, int rows, List<Point> raw)
    {
        if (raw.Count <= 2) return raw;

        var result = new List<Point> { raw[0] };
        var anchor = 0;
        while (anchor < raw.Count - 1)
        {
            var farthest = anchor + 1;
            for (var probe = raw.Count - 1; probe > anchor + 1; probe--)
            {
                if (HasClearLineOfSight(grid, cols, rows, raw[anchor], raw[probe]))
                {
                    farthest = probe;
                    break;
                }
            }
            result.Add(raw[farthest]);
            anchor = farthest;
        }
        return result;
    }

    private static (int C, int R)? FindNearestWalkableCell(
        bool[,] grid, int cols, int rows, int startC, int startR, int maxRadius)
    {
        var visited = new bool[cols, rows];
        var queue = new Queue<(int C, int R, int Dist)>();
        queue.Enqueue((startC, startR, 0));
        visited[startC, startR] = true;

        while (queue.Count > 0)
        {
            var (c, r, d) = queue.Dequeue();
            if (grid[c, r]) return (c, r);
            if (d >= maxRadius) continue;

            foreach (var (dc, dr, _) in Directions)
            {
                var nc = c + dc;
                var nr = r + dr;
                if (nc < 0 || nr < 0 || nc >= cols || nr >= rows) continue;
                if (visited[nc, nr]) continue;
                visited[nc, nr] = true;
                queue.Enqueue((nc, nr, d + 1));
            }
        }
        return null;
    }

    private static (int C, int R) ToClampedCell(Point footPt, int cols, int rows) =>
        (Math.Clamp((int)Math.Floor(footPt.X / CellSize), 0, cols - 1),
         Math.Clamp((int)Math.Floor(footPt.Y / CellSize), 0, rows - 1));

    private static Point CellCenter(int c, int r) =>
        new(c * CellSize + CellSize * 0.5, r * CellSize + CellSize * 0.5);

    private static double Octile(int c1, int r1, int c2, int r2)
    {
        var dx = Math.Abs(c1 - c2);
        var dy = Math.Abs(r1 - r2);
        return Math.Max(dx, dy) + 0.4142 * Math.Min(dx, dy);
    }

    private static double Distance(Point a, Point b)
    {
        var dx = a.X - b.X;
        var dy = a.Y - b.Y;
        return Math.Sqrt(dx * dx + dy * dy);
    }

    private static Point ClampHostToTier(Point hostPos, RoomTierDef tier)
    {
        var minX = -48.0;
        var maxX = Math.Max(minX, tier.Width - 132.0);
        var minY = Math.Max(-10.0, tier.FloorTopY - 182.0);
        var maxY = Math.Max(minY, tier.Height - 200.0);
        return new Point(Math.Clamp(hostPos.X, minX, maxX), Math.Clamp(hostPos.Y, minY, maxY));
    }
}
