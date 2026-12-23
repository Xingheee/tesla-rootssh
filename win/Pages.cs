using System.Drawing;
using System.Windows.Forms;

namespace TeslaRootSSH;


internal static class PageUtil
{
    public static Control Ph(string text)
    {
        var p = new Panel { Dock = DockStyle.Fill, BackColor = Ui.Bg, AutoScroll = true };
        var l = Ui.Text(text); l.Location = new Point(16, 16);
        p.Controls.Add(l);
        return p;
    }
}
