using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace VoxelSpaceLab
{
    // Paint into a private copy so cancelling cannot alter the current model.
    sealed class OffsetEditor : Form
    {
        readonly Layer layer;
        readonly PictureBox pad = new PictureBox { Cursor = Cursors.Cross, BackColor = Color.LightGray };
        readonly NumericUpDown tone = new NumericUpDown { Minimum = 0, Maximum = 255, Value = 255, Width = 58 };
        readonly NumericUpDown radius = new NumericUpDown { Minimum = 0, Maximum = 40, Value = 5, Width = 52 };
        readonly List<byte[]> undo = new List<byte[]>();
        readonly Bitmap preview;
        byte[] map;
        Point last;
        bool drawing;

        public OffsetEditor(Layer l)
        {
            layer = l;
            map = (byte[])l.Pixels[2].Clone();
            preview = new Bitmap(l.Width,l.Height);
            Text = "Offset map  |  " + l.name;
            ClientSize = new Size(780,520);
            MinimumSize = new Size(700,380);
            StartPosition = FormStartPosition.CenterParent;
            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 42, Padding = new Padding(4), AutoSize = true };
            var panel = new Panel { Dock = DockStyle.Fill };
            Controls.Add(panel); Controls.Add(bar); panel.Controls.Add(pad);
            bar.Controls.Add(new Label { Text = "Gray", AutoSize = true });
            bar.Controls.Add(tone);
            ButtonOn(bar,"Far",() => tone.Value = 0);
            ButtonOn(bar,"Center",() => tone.Value = 128);
            ButtonOn(bar,"Near",() => tone.Value = 255);
            bar.Controls.Add(new Label { Text = "Radius", AutoSize = true });
            bar.Controls.Add(radius);
            ButtonOn(bar,"Undo",() => {
                if (undo.Count == 0) return;
                map = undo[undo.Count-1]; undo.RemoveAt(undo.Count-1); RefreshMap();
            });
            ButtonOn(bar,"Clear",() => {
                Remember();
                for (int i = 0; i < map.Length; i += 4) SetPixel(i,128);
                RefreshMap();
            });
            ButtonOn(bar,"Apply",() => {
                layer.maps[2] = new object[] { layer.Width,layer.Height,Convert.ToBase64String(map) };
                layer.enabled = true;
                if (layer.shift == 0) layer.shift = 12;
                layer.Decode();
                DialogResult = DialogResult.OK;
            });
            ButtonOn(bar,"Cancel",() => DialogResult = DialogResult.Cancel);
            panel.Resize += delegate { Fit(panel); };
            Shown += delegate { Fit(panel); RefreshMap(); };
            pad.Paint += (s,e) => {
                e.Graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
                e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
                e.Graphics.DrawImage(preview,pad.ClientRectangle);
            };
            pad.MouseDown += (s,e) => {
                Remember(); drawing = true; pad.Capture = true;
                last = Source(e.Location); Stroke(last);
            };
            pad.MouseMove += (s,e) => { if (drawing) Stroke(Source(e.Location)); };
            pad.MouseUp += delegate { drawing = false; pad.Capture = false; };
            pad.MouseCaptureChanged += delegate { if (!pad.Capture) drawing = false; };
            FormClosed += delegate { preview.Dispose(); };
        }

        static void ButtonOn(Control bar, string text, Action action)
        {
            var button = new Button { Text = text, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
            button.Click += delegate { action(); };
            bar.Controls.Add(button);
        }
        void Fit(Control panel)
        {
            double scale = Math.Min((double)panel.Width/layer.Width,(double)panel.Height/layer.Height);
            pad.Size = new Size(Math.Max(1,(int)(layer.Width*scale)),Math.Max(1,(int)(layer.Height*scale)));
            pad.Location = new Point((panel.Width-pad.Width)/2,(panel.Height-pad.Height)/2);
            pad.Invalidate();
        }
        void Remember()
        {
            undo.Add((byte[])map.Clone());
            if (undo.Count > 15) undo.RemoveAt(0);
        }
        Point Source(Point p) { return new Point(p.X*layer.Width/pad.Width,p.Y*layer.Height/pad.Height); }
        void SetPixel(int i, byte g)
        {
            map[i] = map[i+1] = map[i+2] = g;
            map[i+3] = 255;
        }
        void Stroke(Point next)
        {
            int dx = next.X-last.X, dy = next.Y-last.Y, r = (int)radius.Value;
            int steps = Math.Max(1,Math.Max(Math.Abs(dx),Math.Abs(dy)));
            for (int step = 1; step <= steps; step++)
            {
                int x = last.X+dx*step/steps, y = last.Y+dy*step/steps;
                for (int j = -r; j <= r; j++)
                    for (int i = -r; i <= r; i++)
                        if (i*i+j*j <= r*r && x+i >= 0 && x+i < layer.Width && y+j >= 0 && y+j < layer.Height)
                            SetPixel(((y+j)*layer.Width+x+i)*4,(byte)tone.Value);
            }
            last = next; RefreshMap();
        }
        void RefreshMap()
        {
            byte[] c = layer.Pixels[0];
            for (int y = 0; y < layer.Height; y++)
                for (int x = 0; x < layer.Width; x++)
                {
                    int i = (y*layer.Width+x)*4;
                    int g = 128+(map[i]-128)*map[i+3]/255;
                    Color v = c[i+3] < 128 ? Color.FromArgb(g,g,g) :
                        Color.FromArgb((c[i]+g)/2,(c[i+1]+g)/2,(c[i+2]+g)/2);
                    preview.SetPixel(x,y,v);
                }
            pad.Invalidate();
        }
    }
}
