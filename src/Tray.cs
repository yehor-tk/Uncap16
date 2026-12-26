// The tray icon, whose needle shows the mode, and its menu.
using System; using System.Drawing; using System.Drawing.Drawing2D; using System.Runtime.InteropServices; using System.Windows.Forms;

namespace A16 {
static class Dial {
    [DllImport("user32.dll")] static extern bool DestroyIcon(IntPtr h);
    // needle: 0 left (Power Saving), 1 up (Balanced), 2 right (Full Power, also the app's own picture)
    public static Icon Make(int needle, Color ring, Color hand, int size) {
        using (Bitmap b = new Bitmap(size, size)) {
            using (Graphics g = Graphics.FromImage(b)) {
                g.SmoothingMode = SmoothingMode.AntiAlias; float k = size / 32f; PointF[] tip = { new PointF(9 * k, 13 * k), new PointF(16 * k, 9 * k), new PointF(23 * k, 13 * k) };
                using (Pen p = new Pen(ring, 4 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawArc(p, 3 * k, 4 * k, 26 * k, 26 * k, 140, 260); }
                using (Pen p = new Pen(hand, 4 * k)) { p.StartCap = p.EndCap = LineCap.Round; g.DrawLine(p, new PointF(16 * k, 18 * k), tip[needle]); }
            }
            IntPtr h = b.GetHicon(); try { using (Icon i = Icon.FromHandle(h)) return (Icon)i.Clone(); } finally { DestroyIcon(h); }
        }
    }
}
class MenuColors : ProfessionalColorTable { public override Color ToolStripDropDownBackground { get { return Look.Hover; } } }
class MenuLook : ToolStripProfessionalRenderer {
    public MenuLook() : base(new MenuColors()) { RoundedEdges = false; }
    protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) { e.Graphics.Clear(Look.Hover); }
    protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }
    protected override void OnRenderImageMargin(ToolStripRenderEventArgs e) { }
    protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e) { using (Pen p = new Pen(Look.Track)) e.Graphics.DrawLine(p, Look.Px(5), e.Item.Height / 2, e.Item.Width - Look.Px(5), e.Item.Height / 2); }
    protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) { if (e.Item.Selected && e.Item.Enabled) Look.Fill(e.Graphics, new RectangleF(Look.Px(5), 0, e.Item.Width - Look.Px(10), e.Item.Height), 5, Look.Track); }
    protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e) { }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
        ToolStripMenuItem m = e.Item as ToolStripMenuItem; bool on = m != null && m.Checked; Graphics g = e.Graphics; int h = e.Item.Height, y = h / 2; Color c = e.Item.Enabled ? Look.Text : Look.Dim;
        if (on) using (Pen p = new Pen(c, 1.8f * Look.S)) { g.SmoothingMode = SmoothingMode.AntiAlias; p.StartCap = p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round; int x = Look.Px(16); g.DrawLines(p, new Point[] { new Point(x, y), new Point(x + Look.Px(3), y + Look.Px(3)), new Point(x + Look.Px(9), y - Look.Px(4)) }); }
        Look.Write(g, e.Item.Text, new Rectangle(Look.Px(38), 0, e.Item.Width - Look.Px(44), h), 13, on, c, Look.Left);
    }
}
// Power and temperatures at the top of the menu
class Readings : ToolStripMenuItem {
    string[] cells = { "--", "--", "--", "--" };
    public Readings() { AutoSize = false; Enabled = false; Text = "Readings"; }
    public void Set(string cpuW, string cpuT, string gpuW, string gpuT) { cells = new string[] { cpuW, cpuT, gpuW, gpuT }; Text = "CPU " + cpuW + ", " + cpuT + ", GPU " + gpuW + ", " + gpuT; Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        for (int i = 0; i < 2; i++) {
            int y = Look.Px(6 + 21 * i), h = Look.Px(20), r = Width - Look.Px(16); Look.Write(e.Graphics, i == 0 ? "CPU" : "GPU", new Rectangle(Look.Px(16), y, Look.Px(50), h), 13, false, Look.Text, Look.Left);
            Look.Write(e.Graphics, cells[2 * i], new Rectangle(r - Look.Px(110), y, Look.Px(54), h), 13, false, Look.Text, Look.Right); Look.Write(e.Graphics, cells[2 * i + 1], new Rectangle(r - Look.Px(50), y, Look.Px(50), h), 13, false, Look.Text, Look.Right);
        }
    }
}
class TrayMenu : ContextMenuStrip {
    public readonly Readings Values = new Readings();
    public TrayMenu() { Renderer = new MenuLook(); ShowImageMargin = false; ShowCheckMargin = false; Padding = new Padding(0, Look.Px(5), 0, Look.Px(5)); Values.Size = new Size(Look.Px(212), Look.Px(54)); Items.Add(Values); Line(); }
    public void Line() { ToolStripSeparator s = new ToolStripSeparator(); s.AutoSize = false; s.Size = new Size(Look.Px(212), Look.Px(11)); Items.Add(s); }
    public ToolStripMenuItem Item(string t, EventHandler click) { ToolStripMenuItem i = new ToolStripMenuItem(t, null, click); i.AutoSize = false; i.Size = new Size(Look.Px(212), Look.Px(34)); Items.Add(i); return i; }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Look.Corners(Handle); }
}
}
