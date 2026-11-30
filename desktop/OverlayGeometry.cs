using System.Drawing.Drawing2D;

namespace G_Pokefarm;

internal static class OverlayGeometry
{
    internal static GraphicsPath RoundedRectangle(RectangleF bounds,float radius)
    {
        var path=new GraphicsPath();
        radius=Math.Clamp(radius,0,Math.Min(bounds.Width,bounds.Height)/2);
        if(radius<=0){path.AddRectangle(bounds);return path;}
        float d=radius*2;
        path.AddArc(bounds.X,bounds.Y,d,d,180,90);
        path.AddArc(bounds.Right-d,bounds.Y,d,d,270,90);
        path.AddArc(bounds.Right-d,bounds.Bottom-d,d,d,0,90);
        path.AddArc(bounds.X,bounds.Bottom-d,d,d,90,90);
        path.CloseFigure();return path;
    }
}
