using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace VoxelSpaceLab
{
    public sealed class Renderer
    {
        struct Vertex { public float X,Y,Z,R,G,B; }
        Vertex[] vertices = new Vertex[0];
        int[] pixels = new int[0];
        float[] depth = new float[0];
        int w,h;

        public static Vec Explode(Layer layer, int index)
        {
            switch (layer.name)
            {
                case "车体": case "艇身": return new Vec();
                case "炮塔": return new Vec(0,.25f,0);
                case "主炮": return new Vec(-.325f,.25f,0);
                case "舱盖及观瞄": return new Vec(0,.45625f,0);
                case "近侧侧裙": case "远侧侧裙": return new Vec(0,0,Math.Sign(layer.center)*.525f);
                case "近侧履带": case "远侧履带": return new Vec(0,-.1125f,Math.Sign(layer.center)*.2875f);
                default: return new Vec(0,0,layer.center == 0 ? (index+1)*.15f : Math.Sign(layer.center)*.32f);
            }
        }

        public Bitmap Render(Project project, int width, int height, double yaw, double pitch,
            double zoom, float spread, bool clay, Mesh envelope, bool transparent)
        {
            w = width; h = height;
            if (pixels.Length != w*h) { pixels = new int[w*h]; depth = new float[w*h]; }
            int background = transparent ? 0 : unchecked((int)0xffeaf0ef);
            for (int i = 0; i < pixels.Length; i++) { pixels[i] = background; depth[i] = float.MinValue; }
            float sc = (float)(Math.Min(w*.46, h*.59)*zoom/(1+.55*spread));
            float s = (float)Math.Sin(yaw), c = (float)Math.Cos(yaw);
            float u = (float)Math.Sin(pitch), v = (float)Math.Cos(pitch);
            for (int k = 0; k < project.layers.Count; k++)
            {
                Layer l = project.layers[k];
                if (envelope != null && k > 0) break;
                if (!l.visible && envelope == null) continue;
                Mesh m = envelope ?? (l.Geometry ?? (l.Geometry = Mesher.Build(l)));
                if (vertices.Length < m.Positions.Count) vertices = new Vertex[m.Positions.Count];
                Vec delta = Explode(l,k);
                for (int i = 0; i < m.Positions.Count; i++)
                {
                    Vec a = m.Positions[i], n = m.Normals[i];
                    float x = a.X + spread*delta.X, y = a.Y + spread*delta.Y, z = a.Z + spread*delta.Z;
                    float q = -s*x+c*z;
                    float nx = c*n.X+s*n.Z, nq = -s*n.X+c*n.Z, ny = v*n.Y-u*nq, nz = u*n.Y+v*nq;
                    float light = .57f+.16f*ny+.42f*Math.Max(0,-.46f*nx+.69f*ny+.56f*nz)
                        + .12f*Math.Max(0,.84f*nx+.35f*ny-.41f*nz);
                    float gloss = Math.Max(0,-.25f*nx+.4f*ny+.881f*nz);
                    gloss*=gloss; gloss*=gloss; gloss*=gloss; gloss*=gloss; gloss*=gloss;
                    float rim = 1-Math.Abs(nz), spec = 55*gloss + rim*rim*(12+28*Math.Max(0,ny));
                    int rgb = clay ? 0xd3dadc : m.Colors[i];
                    vertices[i] = new Vertex {
                        X = w*.5f+(c*x+s*z)*sc, Y = h*.5f-(v*y-u*q)*sc, Z = u*y+v*q,
                        R = (rgb>>16)*light+spec, G = ((rgb>>8)&255)*light+spec+2, B = (rgb&255)*light+spec+5
                    };
                }
                List<int> ix = m.Indices;
                for (int i = 0; i < ix.Count; i += 3)
                    Raster(vertices[ix[i]], vertices[ix[i+1]], vertices[ix[i+2]]);
            }
            var bitmap = new Bitmap(w,h,PixelFormat.Format32bppArgb);
            var data = bitmap.LockBits(new Rectangle(0,0,w,h), ImageLockMode.WriteOnly, bitmap.PixelFormat);
            try { Marshal.Copy(pixels,0,data.Scan0,pixels.Length); }
            finally { bitmap.UnlockBits(data); }
            return bitmap;
        }

        void Raster(Vertex a, Vertex b, Vertex d)
        {
            float e = b.X-a.X, f = b.Y-a.Y, j = d.X-a.X, k = d.Y-a.Y;
            float det = e*k-f*j;
            if (det >= -1e-8f) return;
            int x0 = Math.Max(0,(int)Math.Ceiling(Math.Min(a.X,Math.Min(b.X,d.X))));
            int x1 = Math.Min(w-1,(int)Math.Floor(Math.Max(a.X,Math.Max(b.X,d.X))));
            int y0 = Math.Max(0,(int)Math.Ceiling(Math.Min(a.Y,Math.Min(b.Y,d.Y))));
            int y1 = Math.Min(h-1,(int)Math.Floor(Math.Max(a.Y,Math.Max(b.Y,d.Y))));
            float inv = 1/det;
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    float B = ((x-a.X)*k-(y-a.Y)*j)*inv, D = ((y-a.Y)*e-(x-a.X)*f)*inv, A = 1-B-D;
                    if (A < -.00001f || B < -.00001f || D < -.00001f) continue;
                    int p = y*w+x;
                    float z = A*a.Z+B*b.Z+D*d.Z;
                    if (depth[p] >= z) continue;
                    depth[p] = z;
                    int r = Math.Min(255,(int)(A*a.R+B*b.R+D*d.R+.5f));
                    int g = Math.Min(255,(int)(A*a.G+B*b.G+D*d.G+.5f));
                    int blue = Math.Min(255,(int)(A*a.B+B*b.B+D*d.B+.5f));
                    pixels[p] = unchecked((int)0xff000000) | (r<<16) | (g<<8) | blue;
                }
        }

        public void SpriteSheet(Project project, string path)
        {
            using (var sheet = new Bitmap(1536,768,PixelFormat.Format32bppArgb))
            using (var graphics = Graphics.FromImage(sheet))
            {
                for (int i = 0; i < 32; i++)
                    using (var frame = Render(project,576,576,Math.PI/2-i*Math.PI/16,Math.PI/6,1,0,false,null,true))
                        graphics.DrawImage(frame,(i%8)*192,(i/8)*192,192,192);
                sheet.Save(path,ImageFormat.Png);
            }
        }
    }
}
