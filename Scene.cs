using System;
using System.Windows;
using System.Windows.Media;

namespace Lyricify
{
    // Draw once at layout time. The preview never uses a screenshot.
    internal sealed class Scene : FrameworkElement
    {
        static SolidColorBrush Paint(string hex) { return new SolidColorBrush((Color)ColorConverter.ConvertFromString("#"+hex)); }
        static Point P(double x,double y) { return new Point(x,y); }
        static void Shape(DrawingContext dc, Brush brush, params Point[] pts)
        {
            var geo = new StreamGeometry();
            using (var ctx = geo.Open())
            {
                ctx.BeginFigure(pts[0],true,true);
                for (int i=1;i<pts.Length;i++) ctx.LineTo(pts[i],true,false);
            }
            geo.Freeze();
            dc.DrawGeometry(brush,null,geo);
        }

        static void Tree(DrawingContext dc, Brush b, Random rng, double x,double y,double h)
        {
            dc.DrawRectangle(b,null,new Rect(x-h*.012,y-h*.85,h*.024,h*.9));
            for (int j=0;j<9;j++)
            {
                double ty=y-h+j*h*.084, w=h*(.024+j*.013);
                Shape(dc,b,P(x,ty),P(x+w,ty+h*.22),P(x,ty+h*.19),P(x-w*(.85+rng.NextDouble()*.4),ty+h*.22));
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.PushClip(new RectangleGeometry(new Rect(RenderSize),15,15));
            dc.PushTransform(new ScaleTransform(ActualWidth/720,ActualHeight/400));
            var sky = new LinearGradientBrush { StartPoint=P(0,0),EndPoint=P(.1,1) };
            sky.GradientStops.Add(new GradientStop(Paint("151732").Color,0));
            sky.GradientStops.Add(new GradientStop(Paint("514983").Color,.37));
            sky.GradientStops.Add(new GradientStop(Paint("AD6899").Color,.55));
            sky.GradientStops.Add(new GradientStop(Paint("FFAC86").Color,.71));
            sky.GradientStops.Add(new GradientStop(Paint("644583").Color,1));
            dc.DrawRectangle(sky,null,new Rect(0,0,720,400));
            var random = new Random(105);
            for (int i=0;i<185;i++)
            {
                double r = random.NextDouble()*.9;
                dc.DrawEllipse(Paint("95FFF2FF"),null,P(random.Next(720),random.Next(208)),r,r);
            }
            var glow = new RadialGradientBrush(Paint("88FFAE80").Color,Colors.Transparent);
            dc.DrawEllipse(glow,null,P(531,219),190,180);
            dc.DrawEllipse(Paint("FFFFD7B3"),null,P(531,219),38,38);
            for(int i=0;i<25;i++)
            {
                int x=random.Next(720),y=random.Next(126,247),w=random.Next(40,180);
                Shape(dc, Paint("1AFFCEBC"), P(x-w,y+5),P(x-12,y),P(x+7,y+2),P(x+60,y));
            }
            for(int i=0;i<5;i++)
            {
                double x=446+i*11,y=173+Math.Sin(i*1.4)*5-i*2;
                Shape(dc,Paint("482E56"),P(x-5,y-2),P(x,y),P(x+5,y-3),P(x,y+2));
            }
            string[] colors = {"95618A","654878","453664","292648","171932","0D1024"};
            for(int layer=0;layer<6;layer++)
            {
                var fill = Paint(colors[layer]);
                var ridge = new Point[183];
                ridge[0] = P(0,410);
                double noise=0;
                for (int i=0;i<=180;i++)
                {
                    double x=i*4;
                    noise = noise*.88 + random.NextDouble()*9-4.5;
                    double y = 260+layer*26 - Math.Abs(x-400)*.23 + 17*Math.Sin(i*.094+layer*3.7)+noise+11*Math.Sin(i*.27+layer);
                    ridge[i+1] = P(x,y);
                    if(layer>=3) Tree(dc,fill,random,x,y+4,(random.NextDouble()*.8+.28)*(layer-2)*11);
                }
                ridge[182]=P(720,410);
                Shape(dc,fill,ridge);
            }
            foreach (var p in new[]{P(7,248),P(38,190),P(67,131),P(632,103),P(685,199),P(716,241)})
                Tree(dc,Paint("0D1024"),random,p.X,346,p.Y);
            dc.DrawRectangle(new LinearGradientBrush(Paint("00101022").Color,Paint("AC090B1C").Color,90),null,new Rect(0,160,720,240));
            dc.Pop();
            dc.Pop();
        }
    }
}
