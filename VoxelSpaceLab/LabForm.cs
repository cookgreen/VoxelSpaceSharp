using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace VoxelSpaceLab
{
    public sealed class LabForm : Form
    {
        readonly Renderer renderer = new Renderer();
        readonly PictureBox view = new PictureBox { Dock = DockStyle.Fill, BackColor = Color.FromArgb(234,240,239) };
        readonly FlowLayoutPanel panel = new FlowLayoutPanel {
            Dock = DockStyle.Right, Width = 310, Padding = new Padding(10),
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true
        };
        readonly ListBox layers = new ListBox { Width = 258, Height = 144 };
        readonly NumericUpDown center = Number(-320,320), amount = Number(2,110), shift = Number(0,80);
        readonly NumericUpDown probeX = Number(0,319), probeY = Number(0,319);
        readonly CheckBox visible = Toggle("Visible"), offset = Toggle("Use offset"), clay = Toggle("Clay");
        readonly CheckBox compare = Toggle("Single span"), spin = Toggle("Orbit");
        readonly Label stats = new Label { Width = 258, Height = 42 };
        readonly Label intervals = new Label { Width = 258, Height = 185 };
        readonly TrackBar spread = new TrackBar { Width = 258, Minimum = 0, Maximum = 100, TickFrequency = 10 };
        readonly Timer timer = new Timer { Interval = 32 };
        Project project;
        Mesh envelope;
        bool syncing, modified, dragging;
        Point last;
        double yaw, pitch, zoom;
        Layer Selected { get { return project.layers[layers.SelectedIndex]; } }

        public LabForm()
        {
            Text = "VoxelSpace Lab  |  Layered models";
            ClientSize = new Size(1160,810);
            MinimumSize = new Size(800,560);
            StartPosition = FormStartPosition.CenterScreen;
            Font = SystemFonts.MessageBoxFont;
            var top = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 40, AutoSize = true, Padding = new Padding(4) };
            Controls.Add(view); Controls.Add(panel); Controls.Add(top);
            AddButton(top,"Kestrel 101",() => Replace(() => Project.Sample(true)));
            AddButton(top,"ScoutSub",() => Replace(() => Project.Sample(false)));
            AddButton(top,"New from PNG",() => Import(true));
            AddButton(top,"Open JSON",Open);
            AddButton(top,"Save JSON",() => Save("json",path => { project.Save(path); modified = false; }));
            AddButton(top,"Export GLB",() => Save("glb",path => Glb.Save(project,path)));
            AddButton(top,"32 directions",() => Save("png",path => renderer.SpriteSheet(project,path)));

            Heading("CAMERA    /    Drag to orbit, scroll to zoom");
            var camera = Row();
            AddButton(camera,"Home",ResetCamera);
            AddButton(camera,"Front",() => Look(Math.PI/2,0));
            AddButton(camera,"Side",() => Look(0,0));
            AddButton(camera,"Top",() => Look(0,Math.PI/2));
            Row(spin,clay,compare);
            Heading("Exploded view  /  preview only");
            panel.Controls.Add(spread);
            panel.Controls.Add(stats);
            Heading("LAYERS    /    up to 8");
            panel.Controls.Add(layers);
            var edit = Row();
            AddButton(edit,"Add PNG",() => Import(false));
            AddButton(edit,"Mirror",() => AddLayer(Selected.Mirror()));
            AddButton(edit,"Remove",Remove);
            AddButton(Row(visible,offset),"Paint",() => {
                using (var dialog = new OffsetEditor(Selected))
                    if (dialog.ShowDialog(this) == DialogResult.OK) { modified = true; envelope = null; SelectLayer(); }
            });
            Row(Caption("Depth center (px)"),center);
            Row(Caption("Thickness (%)"),amount);
            Row(Caption("Offset range (px)"),shift);
            Heading("DEPTH INTERVALS    /    source pixels");
            Row(new Label { Text = "X", Width = 20 },probeX,new Label { Text = "Y", Width = 20 },probeY);
            panel.Controls.Add(intervals);

            layers.SelectedIndexChanged += delegate { if (!syncing && layers.SelectedIndex >= 0) SelectLayer(); };
            foreach (var n in new[] { center, amount, shift }) n.ValueChanged += delegate { Edit(); };
            visible.CheckedChanged += delegate { Edit(); };
            offset.CheckedChanged += delegate { Edit(); };
            probeX.ValueChanged += delegate { Probe(); };
            probeY.ValueChanged += delegate { Probe(); };
            spread.ValueChanged += delegate { Redraw(); };
            clay.CheckedChanged += delegate { Redraw(); };
            compare.CheckedChanged += delegate { spread.Enabled = !compare.Checked; Redraw(); };
            spin.CheckedChanged += delegate { timer.Enabled = spin.Checked; };
            timer.Tick += delegate { yaw += .021; Redraw(); };
            view.Resize += delegate { Redraw(); };
            view.MouseDown += (s,e) => { last = e.Location; dragging = true; spin.Checked = false; view.Capture = true; };
            view.MouseUp += delegate { dragging = false; view.Capture = false; };
            view.MouseCaptureChanged += delegate { if (!view.Capture) dragging = false; };
            view.MouseMove += (s,e) => {
                if (!dragging) return;
                yaw += (e.X-last.X)*.012; pitch += (e.Y-last.Y)*.012;
                last = e.Location; Redraw();
            };
            MouseWheel += (s,e) => {
                if (!view.ClientRectangle.Contains(view.PointToClient(Cursor.Position))) return;
                zoom = Math.Max(.25,Math.Min(3,zoom*Math.Exp(e.Delta*.001))); Redraw();
            };
            view.DoubleClick += delegate { ResetCamera(); };
            FormClosing += (s,e) => { if (!CanReplace()) e.Cancel = true; };
            FormClosed += delegate { timer.Dispose(); if (view.Image != null) view.Image.Dispose(); };
            Shown += delegate { Run(() => Replace(() => Project.Sample(true))); };
        }

        static NumericUpDown Number(int min, int max)
        {
            return new NumericUpDown { Minimum = min, Maximum = max, Width = 75 };
        }
        static CheckBox Toggle(string text) { return new CheckBox { Text = text, AutoSize = true }; }
        static Label Caption(string text) { return new Label { Text = text, Width = 146, Height = 22 }; }
        void Heading(string text)
        {
            panel.Controls.Add(new Label { Text = text, Width = 262, Height = 23, ForeColor = Color.Teal });
        }
        FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            row.Controls.AddRange(controls);
            panel.Controls.Add(row);
            return row;
        }
        void AddButton(Control container, string label, Action click)
        {
            var button = new Button { Text = label, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(3,2,3,2) };
            button.Click += delegate { Run(click); };
            container.Controls.Add(button);
        }
        void Run(Action action)
        {
            try { action(); }
            catch (Exception e) { MessageBox.Show(this,e.Message,"VoxelSpace Lab",MessageBoxButtons.OK,MessageBoxIcon.Error); }
        }
        bool CanReplace()
        {
            return !modified || MessageBox.Show(this,"Discard unsaved edits?","VoxelSpace Lab",MessageBoxButtons.YesNo) == DialogResult.Yes;
        }

        void Replace(Func<Project> load)
        {
            if (!CanReplace()) return;
            Project next = load();
            if (next == null) return;
            syncing = true;
            project = next; modified = false; envelope = null;
            probeX.Maximum = project.Width-1; probeY.Maximum = project.Height-1;
            probeX.Value = Math.Max(0,Math.Min(project.Width-1,project.probeX));
            probeY.Value = Math.Max(0,Math.Min(project.Height-1,project.probeY));
            compare.Checked = false; spread.Value = 0; spin.Checked = false;
            yaw = project.layers.Count == 3 ? 1.29 : .78; pitch = .33; zoom = 1;
            RefreshLayers(0);
        }
        void RefreshLayers(int selected)
        {
            syncing = true;
            layers.Items.Clear();
            foreach (Layer l in project.layers) layers.Items.Add(l.name);
            layers.SelectedIndex = selected;
            envelope = null;
            SelectLayer();
        }
        void SelectLayer()
        {
            syncing = true;
            Layer l = Selected;
            center.Value = l.center; amount.Value = l.amount; shift.Value = l.shift;
            visible.Checked = l.visible; offset.Checked = l.enabled; shift.Enabled = l.enabled;
            syncing = false; Probe(); Redraw();
        }
        void Edit()
        {
            if (syncing || project == null) return;
            Layer l = Selected;
            l.center = (int)center.Value; l.amount = (int)amount.Value; l.shift = (int)shift.Value;
            l.visible = visible.Checked; l.enabled = offset.Checked; shift.Enabled = l.enabled;
            l.Geometry = null; envelope = null; modified = true;
            Probe(); Redraw();
        }
        void Probe()
        {
            if (syncing || project == null) return;
            project.probeX = (int)probeX.Value; project.probeY = (int)probeY.Value;
            var spans = project.layers.Where(l => l.visible).Select(l => new {
                l.name, sample = l.Sample(project.probeX, project.probeY)
            }).Where(t => t.sample.Filled).OrderBy(t => t.sample.Center-t.sample.Half);
            intervals.Text = string.Join(Environment.NewLine,spans.Select(t =>
                string.Format("{0}   [{1:F2}, {2:F2}]",t.name,t.sample.Center-t.sample.Half,t.sample.Center+t.sample.Half)));
        }
        void Look(double y, double p) { spin.Checked = false; yaw = y; pitch = p; zoom = 1; Redraw(); }
        void ResetCamera() { spread.Value = 0; Look(.78,.31); }
        void Redraw()
        {
            if (syncing || project == null || view.Width < 1 || view.Height < 1 || IsDisposed) return;
            if (compare.Checked && envelope == null) envelope = Mesher.Envelope(project);
            Mesh single = compare.Checked ? envelope : null;
            Bitmap frame = renderer.Render(project,view.Width,view.Height,yaw,pitch,zoom,
                single == null ? spread.Value*.01f : 0,clay.Checked,single,false);
            Image previous = view.Image;
            view.Image = frame;
            if (previous != null) previous.Dispose();
            int faces = single != null ? single.Indices.Count/3 : project.layers.Where(l => l.visible).Sum(l => l.Geometry.Indices.Count/3);
            stats.Text = string.Format("{0:N0} triangles   |   {1} x {2}\nExports use assembled visible layers.",faces,project.Width,project.Height);
        }

        string Choose(string title, string extension)
        {
            using (var dialog = new OpenFileDialog { Title = title, Filter = extension+"|*."+extension })
                return dialog.ShowDialog(this) == DialogResult.OK ? dialog.FileName : null;
        }
        void Open()
        {
            string path = Choose("Open a Lab v0.3 project","json");
            if (path != null) Replace(() => Project.Read(path));
        }
        void Save(string extension, Action<string> write)
        {
            using (var dialog = new SaveFileDialog { Filter = extension+"|*."+extension, DefaultExt = extension })
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try { UseWaitCursor = true; write(dialog.FileName); }
                finally { UseWaitCursor = false; }
            }
        }
        void Import(bool first)
        {
            string color = Choose("Choose color map","png");
            if (color == null) return;
            string thickness = Choose("Choose thickness map","png");
            if (thickness == null) return;
            string offsetPath = Choose("Choose offset map (Cancel for neutral)","png");
            var l = Layer.FromImages(Path.GetFileNameWithoutExtension(color),color,thickness,offsetPath);
            if (first)
                Replace(() => new Project { layers = { l }, probeX = l.Width/2, probeY = l.Height/2 });
            else AddLayer(l);
        }
        void AddLayer(Layer layer)
        {
            if (project.layers.Count >= 8) throw new InvalidOperationException("Maximum 8 layers.");
            if (layer.Width != project.Width || layer.Height != project.Height)
                throw new InvalidDataException("All layers must have the same dimensions.");
            project.layers.Add(layer); modified = true; RefreshLayers(project.layers.Count-1);
        }
        void Remove()
        {
            int i = layers.SelectedIndex;
            if (project.layers.Count <= 1 || MessageBox.Show(this,"Remove selected layer?","VoxelSpace Lab",MessageBoxButtons.YesNo) != DialogResult.Yes) return;
            project.layers.RemoveAt(i); modified = true; RefreshLayers(Math.Min(i,project.layers.Count-1));
        }
    }
}
