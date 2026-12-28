using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace VoxelSpaceLab
{
    // glTF 2.0, one mesh per nonempty visible layer, linear RGB vertex colors.
    public static class Glb
    {
        static string Number(float v) { return v.ToString("R", CultureInfo.InvariantCulture); }
        static string Triple(Vec v) { return "["+Number(v.X)+","+Number(v.Y)+","+Number(v.Z)+"]"; }

        static string Name(string name)
        {
            var result = new StringBuilder("\"");
            foreach (char c in name) result.Append("\\u").Append(((int)c).ToString("x4"));
            return result.Append('"').ToString();
        }

        static void Write(BinaryWriter output, Vec v) { output.Write(v.X); output.Write(v.Y); output.Write(v.Z); }
        static float Linear(int b)
        {
            double c = (b & 255)/255.0;
            return (float)(c <= .04045 ? c/12.92 : Math.Pow((c+.055)/1.055,2.4));
        }

        public static void Save(Project project, string path)
        {
            var nodes = new List<string>();
            var roots = new List<int>();
            var children = new List<int>();
            var meshes = new List<string>();
            var views = new List<string>();
            var accessors = new List<string>();
            bool tank = project.layers.Any(l => l.visible && l.name == "炮塔") && project.Width == 320 && project.Height == 160;
            var pivot = new Vec(17.5f/160,3.5f/160,0);
            using (var data = new MemoryStream())
            using (var bin = new BinaryWriter(data))
            {
                foreach (Layer l in project.layers)
                {
                    if (!l.visible) continue;
                    Mesh m = l.Geometry ?? (l.Geometry = Mesher.Build(l));
                    if (m.Indices.Count == 0) continue;
                    int id = nodes.Count, b = views.Count;
                    bool rotates = tank && (l.name == "炮塔" || l.name == "主炮" || l.name == "舱盖及观瞄");
                    (rotates ? children : roots).Add(id);
                    string transform = rotates ? ",\"translation\":"+Triple(new Vec()-pivot) : "";
                    nodes.Add("{\"name\":"+Name(l.name)+",\"mesh\":"+id+transform+"}");
                    meshes.Add("{\"name\":"+Name(l.name)+",\"primitives\":[{\"attributes\":{\"POSITION\":"+b+
                        ",\"NORMAL\":"+(b+1)+",\"COLOR_0\":"+(b+2)+"},\"indices\":"+(b+3)+",\"material\":0}]}");
                    for (int part = 0; part < 4; part++)
                    {
                        long start = data.Position;
                        string bounds = "";
                        if (part == 0)
                        {
                            Vec low = m.Positions[0], high = low;
                            foreach (Vec v in m.Positions)
                            {
                                Write(bin,v);
                                low = new Vec(Math.Min(low.X,v.X),Math.Min(low.Y,v.Y),Math.Min(low.Z,v.Z));
                                high = new Vec(Math.Max(high.X,v.X),Math.Max(high.Y,v.Y),Math.Max(high.Z,v.Z));
                            }
                            bounds = ",\"min\":"+Triple(low)+",\"max\":"+Triple(high);
                        }
                        else if (part == 1) foreach (Vec n in m.Normals) Write(bin,n);
                        else if (part == 2) foreach (int rgb in m.Colors)
                            Write(bin,new Vec(Linear(rgb>>16),Linear(rgb>>8),Linear(rgb)));
                        else foreach (int index in m.Indices) bin.Write(index);
                        bool indices = part == 3;
                        views.Add("{\"buffer\":0,\"byteOffset\":"+start+",\"byteLength\":"+(data.Position-start)+
                            ",\"target\":"+(indices ? 34963 : 34962)+"}");
                        accessors.Add("{\"bufferView\":"+(b+part)+",\"componentType\":"+(indices ? 5125 : 5126)+
                            ",\"count\":"+(indices ? m.Indices.Count : m.Positions.Count)+",\"type\":\""+
                            (indices ? "SCALAR" : "VEC3")+"\""+bounds+"}");
                    }
                }
                if (nodes.Count == 0) throw new InvalidOperationException("No visible geometry.");
                if (children.Count > 0)
                {
                    roots.Add(nodes.Count);
                    nodes.Add("{\"name\":\"TurretPivot\",\"translation\":"+Triple(pivot)+",\"children\":["+string.Join(",",children)+"]}");
                }
                string json = "{\"asset\":{\"version\":\"2.0\",\"generator\":\"VoxelSpaceLab C#\"},\"scene\":0,\"scenes\":[{\"nodes\":["+
                    string.Join(",",roots)+"]}],\"nodes\":["+string.Join(",",nodes)+"],\"meshes\":["+string.Join(",",meshes)+
                    "],\"materials\":[{\"pbrMetallicRoughness\":{\"metallicFactor\":0.06,\"roughnessFactor\":0.56}}],"+
                    "\"buffers\":[{\"byteLength\":"+data.Length+"}],\"bufferViews\":["+string.Join(",",views)+
                    "],\"accessors\":["+string.Join(",",accessors)+"]}";
                while (json.Length % 4 != 0) json += " ";
                using (var output = new BinaryWriter(File.Create(path)))
                {
                    output.Write(0x46546c67); output.Write(2); output.Write(checked((int)data.Length+json.Length+28));
                    output.Write(json.Length); output.Write(0x4e4f534a); output.Write(Encoding.ASCII.GetBytes(json));
                    output.Write((int)data.Length); output.Write(0x004e4942); data.WriteTo(output.BaseStream);
                }
            }
        }
    }
}
