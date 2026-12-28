using System;

public struct TagReading
{
    public bool Visible, Centered;
    public float X, Y, Radius;
}

public interface IMarkerProvider
{
    TagReading Read(byte[] gray, int width, int height, int opponent, int minContrast);
}

// Times are monotonic seconds. The caller owns stream generation checks.
public sealed class TagTrack
{
    TagReading last;
    float sampled = -1;
    bool consecutive;
    public bool Calibrated { get; private set; }
    public bool Visible(float now)
    {
        return last.Visible && now >= sampled && now - sampled < .2f;
    }
    public bool Locked(float now)
    {
        return Visible(now) && Calibrated && consecutive && last.Centered;
    }
    public void Reset()
    {
        sampled = -1;
        last = default(TagReading);
        Calibrated = consecutive = false;
    }
    public void Push(TagReading next, float captured, float now)
    {
        if (captured <= sampled || now < captured || now - captured >= .2f) return;
        float dx = last.X-next.X, dy = last.Y-next.Y;
        bool stable = last.Visible && next.Visible && captured - sampled < .4f &&
                      dx*dx+dy*dy <= next.Radius * next.Radius;
        consecutive = stable && last.Centered;
        if (stable) Calibrated = true;
        last = next;
        sampled = captured;
    }
}

// A closed dark contour surrounds one of two rotation- and reflection-invariant glyphs.
// No human features or physical positions are inferred. One instance per worker.
public sealed class SquareTags : IMarkerProvider
{
    int[] queue;
    byte[] visited;

    public TagReading Read(byte[] gray, int width, int height, int opponent, int minContrast)
    {
        TagReading result = default(TagReading);
        if ((opponent != 1 && opponent != 2) || width < 30 || height < 30 ||
            gray == null || gray.Length != width * height) return result;
        if (queue == null || queue.Length != gray.Length)
        {
            queue = new int[gray.Length];
            visited = new byte[gray.Length];
        }
        int low = 255, high = 0;
        for (int i = 0; i < gray.Length; i += 3)
        {
            low = Math.Min(low, (int)gray[i]);
            high = Math.Max(high, (int)gray[i]);
        }
        if (high - low < minContrast) return result;
        for (int pass = 0; pass < 3; pass++)
        {
            int threshold = low + (high - low) * (pass == 0 ? 5 : pass == 1 ? 3 : 7) / 10;
            Array.Clear(visited, 0, visited.Length);
            for (int i = 0; i < gray.Length; i++)
            {
                if (visited[i] != 0 || gray[i] >= threshold) continue;
                int n = 1;
                queue[0] = i;
                visited[i] = 1;
                Point a = new Point(width, height), b = new Point(0, height),
                      c = new Point(0, 0), d = new Point(width, 0);
                Point left = new Point(width,0), top = new Point(0,height),
                      right = new Point(0,0), bottom = new Point(0,0);
                bool edge = false;
                for (int head = 0; head < n; head++)
                {
                    int j = queue[head], x = j % width, y = j / width;
                    if (x + y < a.X + a.Y) a = new Point(x,y);
                    if (x - y > b.X - b.Y) b = new Point(x,y);
                    if (x + y > c.X + c.Y) c = new Point(x,y);
                    if (x - y < d.X - d.Y) d = new Point(x,y);
                    if (x < left.X) left = new Point(x,y);
                    if (x > right.X) right = new Point(x,y);
                    if (y < top.Y) top = new Point(x,y);
                    if (y > bottom.Y) bottom = new Point(x,y);
                    if (x == 0 || y == 0 || x == width - 1 || y == height - 1) edge = true;
                    if (x > 0) Add(j-1, gray, threshold, ref n);
                    if (x+1 < width) Add(j+1, gray, threshold, ref n);
                    if (y > 0) Add(j-width, gray, threshold, ref n);
                    if (y+1 < height) Add(j+width, gray, threshold, ref n);
                }
                if (edge || n < 210) continue;
                // With a diamond-shaped tag the diagonal extrema fall on edges.
                // Select whichever quadrilateral covers more of the contour.
                if (Area(left,top,right,bottom) > Area(a,b,c,d))
                {
                    a = left; b = top; c = right; d = bottom;
                }
                double size = Math.Min(Math.Min(a.Distance(b), b.Distance(c)), Math.Min(c.Distance(d), d.Distance(a)));
                if (size < 26 || n > size * size * 1.55) continue;
                int dark = 0, white = 255;
                bool valid = true;
                // White margin + black frame + 5x5 symbol. Check every cell, fail closed.
                for (int row = -1; row <= 7 && valid; row++)
                for (int col = -1; col <= 7; col++)
                {
                    double u = (col + .5) / 7, v = (row + .5) / 7;
                    int x = Sample(a.X,b.X,c.X,d.X,u,v), y = Sample(a.Y,b.Y,c.Y,d.Y,u,v);
                    if (x < 0 || x >= width || y < 0 || y >= height) { valid = false; break; }
                    bool black = col >= 0 && col <= 6 && row >= 0 && row <= 6 &&
                        (col == 0 || col == 6 || row == 0 || row == 6 ||
                        (opponent == 1 ? col == row || col + row == 6 : col == 3 || row == 3));
                    int value = gray[y * width + x];
                    if (black) dark = Math.Max(dark, value);
                    else white = Math.Min(white, value);
                    if (white - dark < minContrast) { valid = false; break; }
                }
                if (!valid) continue;
                float cx = (a.X+b.X+c.X+d.X+2)*.25f, cy = (a.Y+b.Y+c.Y+d.Y+2)*.25f;
                float dx = cx - width*.5f, dy = cy - height*.5f;
                result = new TagReading {
                    Visible = true, Centered = dx*dx + dy*dy < size*size*.09,
                    X = cx, Y = cy, Radius = (float)size*.3f
                };
                return result;
            }
        }
        return result;
    }

    void Add(int i, byte[] gray, int threshold, ref int n)
    {
        if (visited[i] == 0 && gray[i] < threshold)
        {
            visited[i] = 1;
            queue[n++] = i;
        }
    }

    static int Sample(int a, int b, int c, int d, double u, double v)
    {
        return (int)Math.Round((a*(1-u)+b*u)*(1-v)+(d*(1-u)+c*u)*v);
    }

    static int Area(Point a, Point b, Point c, Point d)
    {
        return Math.Abs((a.X-c.X)*(b.Y-d.Y)-(a.Y-c.Y)*(b.X-d.X));
    }

    struct Point
    {
        public int X, Y;
        public Point(int x, int y) { X = x; Y = y; }
        public double Distance(Point p)
        {
            int dx = X-p.X, dy = Y-p.Y;
            return Math.Sqrt(dx*dx + dy*dy);
        }
    }
}
