using System;
using System.Collections.Generic;

namespace VoxelSpaceLab
{
    public struct Span
    {
        public float Center, Half;
        public int Color;
        public bool Filled { get { return Half > 0; } }
    }

    public struct Vec
    {
        public float X, Y, Z;
        public Vec(float x, float y, float z) { X = x; Y = y; Z = z; }
        public static Vec operator +(Vec a, Vec b) { return new Vec(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec operator -(Vec a, Vec b) { return new Vec(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec Cross(Vec a, Vec b)
        {
            return new Vec(a.Y*b.Z - a.Z*b.Y, a.Z*b.X - a.X*b.Z, a.X*b.Y - a.Y*b.X);
        }
        public Vec Unit()
        {
            float r = (float)Math.Sqrt(X*X + Y*Y + Z*Z);
            return r > 1e-12f ? new Vec(X/r, Y/r, Z/r) : new Vec(0, 0, 1);
        }
    }

    public sealed class Mesh
    {
        public readonly List<Vec> Positions = new List<Vec>();
        public readonly List<int> Colors = new List<int>();
        public readonly List<int> Indices = new List<int>();
        public Vec[] Normals;

        internal void ComputeNormals()
        {
            Normals = new Vec[Positions.Count];
            Vec[] scratch = new Vec[Positions.Count];
            for (int pass = 0; pass <= 4; pass++)
            {
                Array.Clear(scratch, 0, scratch.Length);
                for (int i = 0; i < Indices.Count; i += 3)
                {
                    int a = Indices[i], b = Indices[i+1], c = Indices[i+2];
                    Vec n = pass == 0 ? Vec.Cross(Positions[b]-Positions[a], Positions[c]-Positions[a])
                                      : Normals[a] + Normals[b] + Normals[c];
                    scratch[a] += n; scratch[b] += n; scratch[c] += n;
                }
                for (int i = 0; i < Normals.Length; i++) Normals[i] = scratch[i].Unit();
            }
        }
    }

    // Each layer is triangulated separately. Empty pixels on the padded border
    // ensure that even silhouettes touching the edge of the image are closed.
    public sealed class Mesher
    {
        readonly int w, h, stride;
        readonly float unit;
        readonly Span[] grid;
        readonly Mesh mesh = new Mesh();
        readonly Dictionary<long, int> cache = new Dictionary<long, int>();
        readonly int[] front = new int[4], back = new int[4];
        int count;

        Mesher(int width, int height)
        {
            w = width; h = height; stride = w + 2;
            grid = new Span[stride * (h + 2)];
            unit = 2f / Math.Max(w, h);
        }

        public static Mesh Build(Layer layer)
        {
            var m = new Mesher(layer.Width, layer.Height);
            for (int y = 0; y < m.h; y++)
                for (int x = 0; x < m.w; x++)
                    m.grid[(y + 1) * m.stride + x + 1] = layer.Sample(x, y);
            return m.Triangulate();
        }

        public static Mesh Envelope(Project project)
        {
            var m = new Mesher(project.Width, project.Height);
            for (int y = 0; y < m.h; y++)
                for (int x = 0; x < m.w; x++)
                {
                    float lo = float.MaxValue, hi = float.MinValue;
                    int color = 0;
                    foreach (Layer l in project.layers)
                    {
                        if (!l.visible) continue;
                        Span s = l.Sample(x,y);
                        if (!s.Filled) continue;
                        lo = Math.Min(lo, s.Center - s.Half);
                        if (s.Center + s.Half > hi) { hi = s.Center + s.Half; color = s.Color; }
                    }
                    if (hi > lo) m.grid[(y+1)*m.stride+x+1] =
                        new Span { Center = (lo+hi)/2, Half = (hi-lo)/2, Color = color };
                }
            return m.Triangulate();
        }

        Mesh Triangulate()
        {
            for (int y = 0; y <= h; y++)
                for (int x = 0; x <= w; x++)
                {
                    int a = y*stride+x, b = a+1, c = a+stride, d = c+1;
                    if (!grid[a].Filled && !grid[d].Filled) { Triangle(a,c,d); Triangle(a,d,b); }
                    else { Triangle(a,c,b); Triangle(b,c,d); }
                }
            mesh.ComputeNormals();
            return mesh;
        }

        int Add(float x, float y, float z, int color)
        {
            mesh.Positions.Add(new Vec((x-(w+1)*.5f)*unit, ((h+1)*.5f-y)*unit, z*unit));
            mesh.Colors.Add(color);
            return mesh.Positions.Count - 1;
        }

        void Clip(int a, int b)
        {
            Span s = grid[b];
            int id;
            if (grid[a].Filled != s.Filled)
            {
                // The same midpoint belongs to both surfaces and both adjacent cells.
                long key = grid.Length + (long)Math.Min(a,b)*grid.Length + Math.Max(a,b);
                if (!cache.TryGetValue(key, out id))
                {
                    Span inside = s.Filled ? s : grid[a];
                    id = Add((a%stride+b%stride)*.5f, (a/stride+b/stride)*.5f, inside.Center, inside.Color);
                    cache.Add(key, id);
                }
                front[count] = back[count] = id; count++;
            }
            if (!s.Filled) return;
            if (!cache.TryGetValue(b, out id))
            {
                id = Add(b%stride, b/stride, s.Center+s.Half, s.Color);
                Add(b%stride, b/stride, s.Center-s.Half, s.Color);
                cache.Add(b, id);
            }
            front[count] = id; back[count] = id+1; count++;
        }

        void Triangle(int a, int b, int c)
        {
            if (!grid[a].Filled && !grid[b].Filled && !grid[c].Filled) return;
            count = 0; Clip(c,a); Clip(a,b); Clip(b,c);
            for (int k = 2; k < count; k++)
            {
                mesh.Indices.Add(front[0]); mesh.Indices.Add(front[k-1]); mesh.Indices.Add(front[k]);
                mesh.Indices.Add(back[0]); mesh.Indices.Add(back[k]); mesh.Indices.Add(back[k-1]);
            }
        }
    }
}
