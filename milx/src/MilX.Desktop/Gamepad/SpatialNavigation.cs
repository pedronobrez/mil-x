namespace MilX.Desktop.Gamepad;

/// <summary>A control's rectangle in window coordinates.</summary>
public readonly record struct Box(double X, double Y, double Width, double Height)
{
    public double CenterX => X + Width / 2;
    public double CenterY => Y + Height / 2;
    public double Right => X + Width;
    public double Bottom => Y + Height;
}

public enum NavDirection { Up, Down, Left, Right }

/// <summary>
/// Where focus goes when a direction is pressed, the way a television interface decides it: among
/// the controls lying in that direction, the one nearest along the direction, with sideways
/// distance counting double so the move stays in its row or column. "In that direction" means
/// wholly past the middle of where focus is: a comment box that spans the panel under a row of
/// buttons is below them, not to the right of the first one. Pure geometry over rectangles,
/// so it is tested without a window, and it depends on no layout container cooperating.
/// </summary>
public static class SpatialNavigation
{
    /// <summary>The index of the candidate to move to, or −1 when nothing lies that way.</summary>
    public static int Pick(Box from, IReadOnlyList<Box> candidates, NavDirection direction)
    {
        var best = -1;
        var bestScore = double.PositiveInfinity;
        for (var i = 0; i < candidates.Count; i++)
        {
            var c = candidates[i];
            if (c == from) continue;
            double along, across;
            switch (direction)
            {
                case NavDirection.Up:
                    if (c.Bottom > from.CenterY || c.Y >= from.Y) continue;
                    along = Math.Max(0, from.Y - c.Bottom);
                    across = Gap(from.X, from.Right, c.X, c.Right);
                    break;
                case NavDirection.Down:
                    if (c.Y < from.CenterY || c.Bottom <= from.Bottom) continue;
                    along = Math.Max(0, c.Y - from.Bottom);
                    across = Gap(from.X, from.Right, c.X, c.Right);
                    break;
                case NavDirection.Left:
                    if (c.Right > from.CenterX || c.X >= from.X) continue;
                    along = Math.Max(0, from.X - c.Right);
                    across = Gap(from.Y, from.Bottom, c.Y, c.Bottom);
                    break;
                default:
                    if (c.X < from.CenterX || c.Right <= from.Right) continue;
                    along = Math.Max(0, c.X - from.Right);
                    across = Gap(from.Y, from.Bottom, c.Y, c.Bottom);
                    break;
            }
            var score = along + 2 * across;
            if (score < bestScore)
            {
                bestScore = score;
                best = i;
            }
        }
        return best;
    }

    /// <summary>The distance between two intervals, zero when they overlap.</summary>
    private static double Gap(double a0, double a1, double b0, double b1) =>
        b1 < a0 ? a0 - b1 : b0 > a1 ? b0 - a1 : 0;

    /// <summary>Reading order (top to bottom, then left to right, rows merged within 8 px): what Tab walks.</summary>
    public static IReadOnlyList<int> ReadingOrder(IReadOnlyList<Box> boxes)
    {
        var byTop = Enumerable.Range(0, boxes.Count).OrderBy(i => boxes[i].Y).ToList();
        var order = new List<int>(boxes.Count);
        var row = new List<int>();
        var rowTop = double.NaN;
        foreach (var i in byTop)
        {
            if (row.Count > 0 && boxes[i].Y - rowTop > 8)
            {
                order.AddRange(row.OrderBy(j => boxes[j].X));
                row.Clear();
            }
            if (row.Count == 0) rowTop = boxes[i].Y;
            row.Add(i);
        }
        order.AddRange(row.OrderBy(j => boxes[j].X));
        return order;
    }

    /// <summary>The candidate a first press should land on when nothing has focus: the top-left one.</summary>
    public static int First(IReadOnlyList<Box> boxes) => boxes.Count == 0 ? -1 : ReadingOrder(boxes)[0];
}
