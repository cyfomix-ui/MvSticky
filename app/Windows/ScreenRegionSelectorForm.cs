using System;
using System.Drawing;
using System.Windows.Forms;

namespace MvSticky.Windows;

public sealed class ScreenRegionSelectorForm : Form
{
    private Point _start;
    private Point _current;
    private bool _dragging;
    public Rectangle SelectedRegion { get; private set; }
    public ScreenRegionSelectorForm()
    {
        var bounds=SystemInformation.VirtualScreen;
        Bounds=bounds;StartPosition=FormStartPosition.Manual;FormBorderStyle=FormBorderStyle.None;ShowInTaskbar=false;TopMost=true;DoubleBuffered=true;Cursor=Cursors.Cross;
        BackColor=Color.Black;Opacity=.28;KeyPreview=true;
        MouseDown+=(_,e)=>{if(e.Button!=MouseButtons.Left)return;_start=e.Location;_current=e.Location;_dragging=true;Invalidate();};
        MouseMove+=(_,e)=>{if(!_dragging)return;_current=e.Location;Invalidate();};
        MouseUp+=(_,e)=>{if(!_dragging)return;_dragging=false;_current=e.Location;var local=Normalize(_start,_current);SelectedRegion=new Rectangle(Left+local.X,Top+local.Y,local.Width,local.Height);DialogResult=DialogResult.OK;Close();};
        KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Escape){DialogResult=DialogResult.Cancel;Close();}};
    }
    protected override void OnPaint(PaintEventArgs e){base.OnPaint(e);if(!_dragging)return;var r=Normalize(_start,_current);using var p=new Pen(Color.White,2);e.Graphics.DrawRectangle(p,r);}
    private static Rectangle Normalize(Point a,Point b)=>Rectangle.FromLTRB(Math.Min(a.X,b.X),Math.Min(a.Y,b.Y),Math.Max(a.X,b.X),Math.Max(a.Y,b.Y));
}
