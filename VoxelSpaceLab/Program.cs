using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VoxelSpaceLab
{
    static class Program
    {
        [STAThread]
        static int Main(string[] args)
        {
            if (args.Length == 0)
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new LabForm());
                return 0;
            }
            try
            {
                if (args.Length == 2 && args[0] == "--test")
                {
                    Directory.CreateDirectory(args[1]);
                    Test(true, args[1]);
                    Test(false, args[1]);
                    return 0;
                }
                if (args.Length != 2)
                    throw new ArgumentException("Usage: VoxelSpaceLab <project.json> <output.glb> or --test <output-directory>");
                Glb.Save(Project.Read(args[0]),args[1]);
                return 0;
            }
            catch (Exception e) { Console.Error.WriteLine(e); return 1; }
        }

        static void Test(bool tank, string directory)
        {
            string stem = Path.Combine(directory,tank ? "Kestrel101" : "ScoutSub_3Layers");
            Project p = Project.Sample(tank);
            p.Save(stem+".json");
            p = Project.Read(stem+".json");
            foreach (var l in p.layers) l.Geometry = Mesher.Build(l);
            int faces = p.layers.Sum(l => l.Geometry.Indices.Count/3);
            if (faces != (tank ? 188976 : 138548)) throw new InvalidDataException("Unexpected triangle count.");
            var ray = p.layers.Select(l => l.Sample(p.probeX,p.probeY)).Where(s => s.Filled).OrderBy(s => s.Center).ToList();
            if (ray.Count != 3) throw new InvalidDataException("Expected three depth intervals.");
            for (int i = 1; i < ray.Count; i++)
            {
                float gap = ray[i].Center-ray[i].Half-ray[i-1].Center-ray[i-1].Half;
                if (Math.Abs(gap-(tank ? 4.098 : 20.787)) > .005) throw new InvalidDataException("Incorrect gap.");
            }
            if (Mesher.Envelope(p).Indices.Count == 0) throw new InvalidDataException("Empty comparison.");
            var renderer = new Renderer();
            using (Bitmap preview = renderer.Render(p,900,620,tank ? .78 : 1.29,tank ? .31 : .39,1,0,false,null,false))
                preview.Save(stem+".png",ImageFormat.Png);
            if (tank) renderer.SpriteSheet(p,stem+"_32.png");
            Glb.Save(p,stem+".glb");
            Console.WriteLine("{0}: {1} layers, {2} triangles, PASS", stem, p.layers.Count, faces);
        }
    }
}
