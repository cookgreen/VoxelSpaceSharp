using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace VoxelSpaceLab
{
    // Field names and [width, height, RGBA base64] tuples match Lab v0.3 projects.
    [DataContract]
    public sealed class Project
    {
        [DataMember] public int version = 3;
        [DataMember] public int probeX, probeY;
        [DataMember] public List<Layer> layers = new List<Layer>();
        public int Width { get { return layers[0].Width; } }
        public int Height { get { return layers[0].Height; } }

        public static Project Read(string path)
        {
            using (var input = File.OpenRead(path))
            {
                if (input.Length > 16000000) throw new InvalidDataException("Project exceeds 16 MB.");
                var p = (Project)new DataContractJsonSerializer(typeof(Project)).ReadObject(input);
                if (p == null || p.version != 3 || p.layers == null || p.layers.Count < 1 || p.layers.Count > 8)
                    throw new InvalidDataException("Expected 1-8 layers in a v0.3 project.");
                foreach (var layer in p.layers)
                {
                    if (layer == null) throw new InvalidDataException("Empty layer.");
                    layer.Decode();
                    if (layer.Width != p.Width || layer.Height != p.Height)
                        throw new InvalidDataException("All layers must have the same dimensions.");
                }
                return p;
            }
        }

        public void Save(string path)
        {
            using (var buffer = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Project)).WriteObject(buffer, this);
                // The browser limits project size. Escaping every slash can add 30% to RGBA strings.
                var json = System.Text.Encoding.UTF8.GetString(buffer.ToArray()).Replace(@"\/", "/");
                File.WriteAllText(path, json, new System.Text.UTF8Encoding(false));
            }
        }

        public static Project Sample(bool tank)
        {
            var root = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Samples", tank ? "Kestrel101" : "ScoutSub");
            var p = new Project { probeX = tank ? 139 : 144, probeY = tank ? 116 : 96 };
            Action<string, string, int, int, int> add = (name, prefix, z, thickness, shift) =>
            {
                string stem = Path.Combine(root, prefix + "_");
                p.layers.Add(Layer.FromImages(name, stem + "Color.png", stem + "Thickness.png",
                    shift > 0 ? stem + "Offset.png" : null, z, thickness, shift));
            };
            if (tank)
            {
                add("车体", "Hull", 0, 36, 0);
                add("近侧履带", "Track", 43, 8, 0);
                add("远侧履带", "Track", -43, 8, 0);
                add("炮塔", "Turret", 0, 27, 0);
                add("主炮", "Gun", 0, 11, 0);
                add("舱盖及观瞄", "Roof", 0, 10, 24);
                add("近侧侧裙", "Skirt", 54, 3, 0);
                add("远侧侧裙", "Skirt", -54, 3, 0);
            }
            else
            {
                add("艇身", "Hull", 0, 32, 12);
                add("近侧浮筒", "Float", 88, 11, 0);
                add("远侧浮筒", "Float", -88, 11, 0);
            }
            return p;
        }
    }

    [DataContract]
    public sealed class Layer
    {
        [DataMember] public string name;
        [DataMember] public int center, amount, shift;
        [DataMember] public bool enabled, visible;
        [DataMember] public object[][] maps;
        public int Width, Height;
        public byte[][] Pixels;
        public Mesh Geometry;

        public static Layer FromImages(string name, string color, string thickness, string offset,
            int center = 0, int amount = 32, int shift = 12)
        {
            var layer = new Layer { name = name, center = center, amount = amount, shift = shift,
                visible = true, enabled = offset != null, maps = new object[3][] };
            string[] paths = { color, thickness, offset };
            for (int k = 0; k < 3; k++)
            {
                if (paths[k] == null)
                {
                    int w = (int)layer.maps[0][0], h = (int)layer.maps[0][1];
                    byte[] neutral = new byte[w * h * 4];
                    for (int i = 0; i < neutral.Length; i += 4)
                    {
                        neutral[i] = neutral[i + 1] = neutral[i + 2] = 128;
                        neutral[i + 3] = 255;
                    }
                    layer.maps[k] = new object[] { w, h, Convert.ToBase64String(neutral) };
                    continue;
                }
                using (var bmp = new Bitmap(paths[k]))
                {
                    CheckSize(bmp.Width, bmp.Height);
                    byte[] rgba = new byte[bmp.Width * bmp.Height * 4];
                    int n = 0;
                    for (int y = 0; y < bmp.Height; y++)
                        for (int x = 0; x < bmp.Width; x++)
                        {
                            Color c = bmp.GetPixel(x, y);
                            rgba[n++] = c.R; rgba[n++] = c.G; rgba[n++] = c.B; rgba[n++] = c.A;
                        }
                    layer.maps[k] = new object[] { bmp.Width, bmp.Height, Convert.ToBase64String(rgba) };
                }
            }
            layer.Decode();
            return layer;
        }

        static void CheckSize(int w, int h)
        {
            if (w < 1 || w > 320 || h < 1 || h > 320)
                throw new InvalidDataException("Use aligned images up to 320 x 320 pixels.");
        }

        public void Decode()
        {
            if (string.IsNullOrEmpty(name) || name.Length > 128 || center < -320 || center > 320 ||
                amount < 2 || amount > 110 || shift < 0 || shift > 80 || maps == null || maps.Length != 3)
                throw new InvalidDataException("Invalid layer parameters.");
            Pixels = new byte[3][];
            for (int k = 0; k < 3; k++)
            {
                object[] map = maps[k];
                if (map == null || map.Length != 3 || !(map[0] is int) || !(map[1] is int) || !(map[2] is string))
                    throw new InvalidDataException("Expected [width, height, base64].");
                if (k == 0) { Width = (int)map[0]; Height = (int)map[1]; CheckSize(Width, Height); }
                Pixels[k] = Convert.FromBase64String((string)map[2]);
                if ((int)map[0] != Width || (int)map[1] != Height || Pixels[k].Length != Width * Height * 4)
                    throw new InvalidDataException("Mismatched map dimensions.");
            }
            Geometry = null;
        }

        public Layer Mirror()
        {
            var copy = (Layer)MemberwiseClone();
            copy.maps = (object[][])maps.Clone();
            copy.name = name.Substring(0, Math.Min(10, name.Length)) + " M";
            copy.center = -center;
            byte[] offset = (byte[])Pixels[2].Clone();
            for (int i = 0; i < offset.Length; i += 4)
            {
                int g = Gray(offset, i);
                int v = 128 - (int)Math.Round((g - 128) * (g < 128 ? 127.0 / 128 : 128.0 / 127));
                offset[i] = offset[i + 1] = offset[i + 2] = (byte)v;
            }
            copy.maps[2] = new object[] { Width, Height, Convert.ToBase64String(offset) };
            copy.Decode();
            return copy;
        }

        static int Gray(byte[] data, int i)
        {
            return (int)(.2126 * data[i] + .7152 * data[i + 1] + .0722 * data[i + 2] + .5);
        }

        public Span Sample(int x, int y)
        {
            int i = 4 * (y * Width + x);
            byte[] c = Pixels[0], h = Pixels[1], o = Pixels[2];
            if (c[i + 3] < 128 || h[i + 3] < 128) return new Span();
            int g = Gray(o, i);
            float z = center + (enabled ? shift * (g - 128) / (g < 128 ? 128f : 127f) * o[i + 3] / 255f : 0);
            float half = Gray(h, i) * Math.Max(Width, Height) * amount / 51000f;
            return new Span { Center = z, Half = half, Color = (c[i] << 16) | (c[i + 1] << 8) | c[i + 2] };
        }
    }
}
