using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Media.Animation;

namespace NiHubNative
{
    public abstract class TimeWidget : NativeWidget
    {
        protected TimeWidget(NativeStore store) : base(store) { }
        protected override bool OwnSurface { get { return true; } }
        protected override bool InitiallyVisible { get { return false; } }

        protected string Option(string key, string fallback)
        {
            string value;
            return Store.Data.OptionsFor(Id).TryGetValue(key, out value) && !String.IsNullOrEmpty(value) ? value : fallback;
        }

        protected static Color C(string value)
        {
            return (Color)ColorConverter.ConvertFromString(value);
        }

        protected static SolidColorBrush B(string value)
        {
            var brush = new SolidColorBrush(C(value));
            brush.Freeze();
            return brush;
        }

        protected static LinearGradientBrush Gradient(string first, string last)
        {
            var brush = new LinearGradientBrush(C(first), C(last), 90);
            brush.Freeze();
            return brush;
        }

        protected static TextBlock Text(string value, double size, Brush color, bool bold)
        {
            var t = Theme.Label(value, size, color, bold);
            t.TextAlignment = TextAlignment.Center;
            t.HorizontalAlignment = HorizontalAlignment.Center;
            t.VerticalAlignment = VerticalAlignment.Center;
            return t;
        }

        protected static void Place(Canvas canvas, FrameworkElement element, double x, double y)
        {
            Canvas.SetLeft(element, x);
            Canvas.SetTop(element, y);
            canvas.Children.Add(element);
        }
    }

    public sealed class AnalogClockWidget : TimeWidget
    {
        public override string Id { get { return "analogclock"; } }
        public override string Title { get { return "ساعت آنالوگ"; } }
        protected override Size BaseSize { get { return new Size(170,170); } }
        protected override int DefaultRow { get { return 6; } }
        readonly RotateTransform hour = new RotateTransform(0,85,85);
        readonly RotateTransform minute = new RotateTransform(0,85,85);
        TextBlock day;
        public AnalogClockWidget(NativeStore store) : base(store) { }

        static Point Polar(double radius, double angle)
        {
            double a = (angle - 90) * Math.PI / 180;
            return new Point(85 + radius * Math.Cos(a), 85 + radius * Math.Sin(a));
        }

        static void Circle(Canvas canvas, double radius, Brush fill, Brush stroke, double thickness)
        {
            var e = new Ellipse { Width = radius * 2, Height = radius * 2, Fill = fill, Stroke = stroke, StrokeThickness = thickness };
            Place(canvas,e,85-radius,85-radius);
        }

        static TextBlock CenterText(Canvas canvas, string value, Point point, double size, Brush color, bool bold)
        {
            var t = Text(value,size,color,bold);
            t.Width = 36;
            t.Height = size * 1.65;
            t.LineHeight = size * 1.35;
            t.LineStackingStrategy = LineStackingStrategy.BlockLineHeight;
            Place(canvas,t,point.X-18,point.Y-t.Height/2);
            return t;
        }

        static void Hand(Canvas canvas, string geometry, Brush brush, RotateTransform rotation)
        {
            var hand = new Path { Data = Geometry.Parse(geometry), Fill = brush, RenderTransform = rotation };
            canvas.Children.Add(hand);
        }

        protected override UIElement BuildContent()
        {
            var face = new Canvas { Width = 170, Height = 170, FlowDirection = FlowDirection.LeftToRight };
            var steel = new LinearGradientBrush { StartPoint = new Point(0,0), EndPoint = new Point(.85,1) };
            steel.GradientStops.Add(new GradientStop(C("#FFFFFF"),0));
            steel.GradientStops.Add(new GradientStop(C("#C8CCD2"),.36));
            steel.GradientStops.Add(new GradientStop(C("#F2F4F7"),.62));
            steel.GradientStops.Add(new GradientStop(C("#9AA1AB"),1));
            Circle(face,84,steel,B("#B3BAC3"),.7);
            Circle(face,75.5,B("#87919C"),B("#66707D"),.8);
            var dial = new RadialGradientBrush { Center = new Point(.42,.34), GradientOrigin = new Point(.42,.34), RadiusX = .82, RadiusY = .82 };
            dial.GradientStops.Add(new GradientStop(Colors.White,0));
            dial.GradientStops.Add(new GradientStop(C("#F6F8FA"),.72));
            dial.GradientStops.Add(new GradientStop(C("#E6EAF0"),1));
            Circle(face,74.5,dial,B("#ADB5BF"),.6);
            var navy = B("#1B3A6B");
            var minor = B("#738399");
            for (int i=0;i<60;i++)
            {
                bool major = i%5 == 0;
                Point a = Polar(major ? 65.6 : 69.4,i*6);
                Point b = Polar(73.5,i*6);
                face.Children.Add(new Line { X1=a.X,Y1=a.Y,X2=b.X,Y2=b.Y,Stroke=major?navy:minor,StrokeThickness=major?1.9:.9 });
                if (major) CenterText(face,(i==0?60:i).ToString(CultureInfo.InvariantCulture),Polar(63.4,i*6),6.4,minor,false);
            }
            for (int i=1;i<=12;i++) CenterText(face,i.ToString(CultureInfo.InvariantCulture),Polar(53.5,i*30),14.5,navy,true);
            var brand = CenterText(face,"NIM4A",new Point(85,47.5),7.2,B("#0B0B0B"),true);
            brand.FontFamily = new FontFamily("Bahnschrift, Segoe UI");
            Place(face,new Border { Width=22.2,Height=22.2,CornerRadius=new CornerRadius(8),Background=Gradient("#AEB7C2","#F8FAFC"),BorderBrush=B("#AFB8C2"),BorderThickness=new Thickness(1) },73.9,102.5);
            Place(face,new Border { Width=19.6,Height=19.6,CornerRadius=new CornerRadius(7.8),Background=Gradient("#DAE0E7","#FFFFFF") },75.2,103.8);
            day = CenterText(face,"",new Point(85,114),10,B("#0B0B0B"),true);
            Hand(face,"M85,48.5 L89.3,58.5 L88.5,97 L81.5,97 L80.7,58.5 Z",navy,hour);
            Hand(face,"M85,52.2 L87.2,59.8 L86.8,95 L83.2,95 L82.8,59.8 Z",B("#738CAE"),hour);
            Hand(face,"M85,29.5 L88.7,41 L88.1,99 L81.9,99 L81.3,41 Z",navy,minute);
            Hand(face,"M85,33.4 L86.8,43 L86.5,97 L83.5,97 L83.2,43 Z",B("#738CAE"),minute);
            Circle(face,3.4,navy,null,0);
            Circle(face,1.2,Brushes.White,null,0);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(15),Refresh);
            return face;
        }

        void Refresh()
        {
            DateTime d = DateTime.Now;
            minute.Angle = (d.Minute+d.Second/60.0)*6;
            hour.Angle = (d.Hour%12+d.Minute/60.0+d.Second/3600.0)*30;
            day.Text = d.Day.ToString(CultureInfo.InvariantCulture);
        }
    }

    public sealed class FlipClockWidget : TimeWidget
    {
        public override string Id { get { return "flipclock"; } }
        public override string Title { get { return "Flip Clock"; } }
        protected override Size BaseSize { get { return new Size(236,151); } }
        protected override int DefaultRow { get { return 7; } }
        public FlipClockWidget(NativeStore store) : base(store) { }
        readonly Canvas[] digits = new Canvas[4];
        readonly string[] segments = { "abcdef","bc","abdeg","abcdg","bcfg","acdfg","acdefg","abc","abcdefg","abcdfg" };
        readonly double[,] geometry = { {16,6,84,30},{76,12,96,96},{76,104,96,188},{16,170,84,194},{4,104,24,188},{4,12,24,96},{16,88,84,112} };
        TextBlock am,pm,brand;
        string last = "";

        protected override UIElement BuildContent()
        {
            var canvas = new Canvas { Width=236,Height=151,FlowDirection=FlowDirection.LeftToRight };
            Place(canvas,new Border { Width=204,Height=116,CornerRadius=new CornerRadius(12),Background=Gradient("#FBF7EE","#D6C9AE") },14,5);
            Place(canvas,new Border { Width=219,Height=130,CornerRadius=new CornerRadius(14),Background=Gradient("#F7F2E7","#DED3BD"),BorderBrush=B("#B6A98E"),BorderThickness=new Thickness(1) },5,12);
            for (int i=0;i<3;i++) Place(canvas,new Border { Width=i==2?27:14,Height=5,CornerRadius=new CornerRadius(2),Background=Gradient("#FFFAEF","#D9CDB4"),BorderThickness=new Thickness(.5),BorderBrush=B("#AC9D84") },39+i*19,8);
            Place(canvas,new Ellipse { Width=22,Height=22,Fill=Gradient("#6B5A49","#241B16"),Stroke=B("#241B16"),StrokeThickness=1 },212,68);
            Place(canvas,new Ellipse { Width=15,Height=15,Fill=B("#493829"),Stroke=B("#77614D"),StrokeThickness=1 },215.5,71.5);
            var badge = Text("NIM4A",8,B("#655943"),true);
            Place(canvas,badge,23,17);
            Place(canvas,new Border { Width=190,Height=92,CornerRadius=new CornerRadius(5),Background=Gradient("#A6B39B","#84947A"),BorderThickness=new Thickness(2),BorderBrush=B("#C9CED2") },19,33);
            am=Text("AM",7.5,B("#242921"),true);
            pm=Text("PM",7.5,B("#242921"),true);
            Place(canvas,am,28,34);
            Place(canvas,pm,46,34);
            for(int i=0;i<4;i++)
            {
                double x=27+i*42+(i>=2?7:0);
                var card = new Canvas { Width=39,Height=63,ClipToBounds=true,Background=Gradient("#F6F0DD","#F2EBD6") };
                digits[i]=card;
                Place(canvas,new Border { Width=41,Height=65,Background=B("#0E0D0B"),CornerRadius=new CornerRadius(3),Child=card,Padding=new Thickness(1) },x-1,46);
            }
            Place(canvas,Text(":",21,B("#2B2B2B"),true),108,61);
            brand=Text("mocur",8,B("#262C22"),true);
            Place(canvas,brand,92,111);
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(1),Refresh);
            return canvas;
        }

        void PaintDigit(Canvas target,int value,bool animate)
        {
            target.Children.Clear();
            string active=segments[value];
            for(int i=0;i<7;i++)
            {
                if(active.IndexOf((char)('a'+i))<0) continue;
                double x=geometry[i,0]*.39,y=geometry[i,1]*.315;
                var segment = new Rectangle { Width=(geometry[i,2]-geometry[i,0])*.39,Height=(geometry[i,3]-geometry[i,1])*.315,RadiusX=2.2,RadiusY=2.2,Fill=B("#23231F") };
                Place(target,segment,x,y);
            }
            Place(target,new Border { Width=39,Height=2,Background=Gradient("#73000000","#60FFFFFF") },0,30.5);
            if(animate && SystemParameters.ClientAreaAnimation)
            {
                var scale=new ScaleTransform(1,1);
                target.RenderTransformOrigin=new Point(.5,.5);
                target.RenderTransform=scale;
                var movement=new DoubleAnimationUsingKeyFrames { Duration=new Duration(TimeSpan.FromMilliseconds(260)),FillBehavior=FillBehavior.Stop };
                movement.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromPercent(0)));
                movement.KeyFrames.Add(new LinearDoubleKeyFrame(.12,KeyTime.FromPercent(.48)));
                movement.KeyFrames.Add(new LinearDoubleKeyFrame(1,KeyTime.FromPercent(1)));
                scale.BeginAnimation(ScaleTransform.ScaleYProperty,movement);
            }
        }

        void Refresh()
        {
            DateTime now=DateTime.Now;
            string stamp=now.ToString(Option("h24","1")=="1"?"HHmm":"hhmm",CultureInfo.InvariantCulture);
            if(stamp!=last)
            {
                for(int i=0;i<4;i++) if(last.Length!=4 || last[i]!=stamp[i]) PaintDigit(digits[i],stamp[i]-'0',last.Length==4);
                last=stamp;
            }
            am.Opacity=now.Hour<12?1:.32;
            pm.Opacity=now.Hour>=12?1:.32;
            brand.Text=(Option("brand","1")=="1"?"mocur":"")+(Option("secs","0")=="1"?" · "+now.ToString("ss",CultureInfo.InvariantCulture):"");
        }
    }

    public sealed class CyberClockWidget : TimeWidget
    {
        public override string Id { get { return "cyberclock"; } }
        public override string Title { get { return "Cyber Clock"; } }
        protected override Size BaseSize { get { return new Size(200,112); } }
        protected override int DefaultRow { get { return 8; } }
        TextBlock time,seconds,date,mode;
        public CyberClockWidget(NativeStore store) : base(store) { }

        protected override UIElement BuildContent()
        {
            var accent=B("#22E1FF");
            var canvas=new Canvas { Width=200,Height=112,FlowDirection=FlowDirection.LeftToRight,ClipToBounds=true };
            Place(canvas,new Border { Width=200,Height=112,Background=Gradient("#EB05050C","#EB101A2C"),BorderBrush=B("#6322E1FF"),BorderThickness=new Thickness(1),CornerRadius=new CornerRadius(14) },0,0);
            for(int i=0;i<9;i++)
            {
                canvas.Children.Add(new Line { X1=100+(i-4)*12,Y1=76,X2=100+(i-4)*24,Y2=106,Stroke=B("#2222E1FF"),StrokeThickness=.65 });
            }
            for(int i=0;i<5;i++) canvas.Children.Add(new Line { X1=9,Y1=78+i*6,X2=191,Y2=78+i*6,Stroke=B("#2022E1FF"),StrokeThickness=.55 });
            Place(canvas,new Ellipse { Width=5,Height=5,Fill=accent },13,16);
            var tag=Text("SYS·TIME",10,accent,true);
            tag.FontFamily=new FontFamily("Consolas");
            Place(canvas,tag,23,10);
            mode=Text("24H",10,B("#A1DEEB"),true);
            mode.FontFamily=new FontFamily("Consolas");
            Place(canvas,mode,143,10);
            time=Text("",39,accent,true);
            time.FontFamily=new FontFamily("Consolas");
            if(Option("glow","1")=="1") time.Effect=new System.Windows.Media.Effects.DropShadowEffect { BlurRadius=12,ShadowDepth=0,Color=C("#22E1FF"),Opacity=.48 };
            Place(canvas,time,21,29);
            seconds=Text("",20,accent,true);
            seconds.FontFamily=new FontFamily("Consolas");
            Place(canvas,seconds,133,47);
            date=Text("",11,B("#C4EAF0"),false);
            date.FlowDirection=FlowDirection.RightToLeft;
            date.Width=180;
            Place(canvas,date,10,83);
            for(int i=0;i<32;i++) canvas.Children.Add(new Line { X1=11,X2=189,Y1=9+i*3,Y2=9+i*3,Stroke=B("#09FFFFFF"),StrokeThickness=.55,IsHitTestVisible=false });
            Refresh();
            WhileVisible(TimeSpan.FromSeconds(1),Refresh);
            return canvas;
        }

        void Refresh()
        {
            DateTime now=DateTime.Now;
            bool h24=Option("h24","1")=="1";
            time.Text=now.ToString(h24?"HH:mm":"hh:mm",CultureInfo.InvariantCulture);
            seconds.Text=Option("secs","1")=="1"?now.ToString(":ss",CultureInfo.InvariantCulture):"";
            mode.Text=h24?"24H":now.ToString("tt",CultureInfo.InvariantCulture)+" 12H";
            date.Text=Option("date","1")=="1"?Persian.Date(now):"";
        }
    }

    public sealed class DualCalendarWidget : TimeWidget
    {
        public override string Id { get { return "dualcalendar"; } }
        public override string Title { get { return "تقویم دوگانه"; } }
        protected override Size BaseSize { get { return new Size(242,147); } }
        protected override int DefaultRow { get { return 9; } }
        TextBlock weekday,gregorianWeekday,jday,jmonth,gday,gmonth;
        public DualCalendarWidget(NativeStore store) : base(store) { }

        Border Half(bool jalali)
        {
            var holder=new Grid();
            var center=new StackPanel { VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center };
            var number=Text("",31,B(jalali?"#EAFFFB":"#F2EFFF"),true);
            number.FlowDirection=FlowDirection.LeftToRight;
            var month=Text("",10.5,B("#E6EEF4"),false);
            if(!jalali) month.FlowDirection=FlowDirection.LeftToRight;
            var label=Text(jalali?"شمسی":"میلادی",9,B("#A3B4C0"),false);
            center.Children.Add(number);
            center.Children.Add(month);
            center.Children.Add(label);
            holder.Children.Add(center);
            holder.Children.Add(new Border { Width=2,Height=65,Background=B(jalali?"#22C7C0":"#8B7BF7"),HorizontalAlignment=HorizontalAlignment.Right,VerticalAlignment=VerticalAlignment.Center,CornerRadius=new CornerRadius(2) });
            if(jalali) { jday=number; jmonth=month; } else { gday=number; gmonth=month; }
            return new Border { Background=Gradient(jalali?"#2922C7C0":"#298B7BF7","#08FFFFFF"),CornerRadius=new CornerRadius(11),Child=holder };
        }

        protected override UIElement BuildContent()
        {
            var grid=new Grid { FlowDirection=FlowDirection.RightToLeft };
            grid.RowDefinitions.Add(new RowDefinition { Height=new GridLength(23) });
            grid.RowDefinitions.Add(new RowDefinition());
            var top=new Grid();
            weekday=Text("",11.5,B("#C9D7E2"),false);
            weekday.HorizontalAlignment=HorizontalAlignment.Right;
            gregorianWeekday=Text("",11,B("#9FB3C2"),false);
            gregorianWeekday.HorizontalAlignment=HorizontalAlignment.Left;
            gregorianWeekday.FlowDirection=FlowDirection.LeftToRight;
            top.Children.Add(weekday);
            top.Children.Add(gregorianWeekday);
            grid.Children.Add(top);
            var halves=new Grid { Margin=new Thickness(0,5,0,0) };
            halves.ColumnDefinitions.Add(new ColumnDefinition());
            halves.ColumnDefinitions.Add(new ColumnDefinition { Width=new GridLength(9) });
            halves.ColumnDefinitions.Add(new ColumnDefinition());
            var jalali=Half(true);
            var gregorian=Half(false);
            Grid.SetColumn(gregorian,2);
            halves.Children.Add(jalali);
            halves.Children.Add(gregorian);
            Grid.SetRow(halves,1);
            grid.Children.Add(halves);
            Refresh();
            WhileVisible(TimeSpan.FromMinutes(1),Refresh);
            return new Border { Width=242,Height=147,CornerRadius=new CornerRadius(16),Background=Gradient("#EB1C222C","#F00E1218"),BorderBrush=B("#12FFFFFF"),BorderThickness=new Thickness(1),Padding=new Thickness(11,9,11,10),Child=grid };
        }

        void Refresh()
        {
            DateTime now=DateTime.Now;
            weekday.Text=Persian.Date(now).Split('،')[0];
            gregorianWeekday.Text=now.ToString("dddd",CultureInfo.InvariantCulture);
            jday.Text=Persian.Digits(Persian.Day(now));
            jmonth.Text=Persian.MonthTitle(now);
            gday.Text=now.Day.ToString(CultureInfo.InvariantCulture);
            gmonth.Text=now.ToString("MMM yyyy",CultureInfo.InvariantCulture);
        }
    }
}
