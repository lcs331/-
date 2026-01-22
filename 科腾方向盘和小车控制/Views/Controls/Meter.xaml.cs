using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;

namespace XingDaHydropower.View.Controls
{
    /// <summary>
    /// Meter.xaml 的交互逻辑
    /// </summary>
    public partial class Meter : UserControl
    {


        public double Minimun
        {
            get { return (double)GetValue(MinimunProperty); }
            set { SetValue(MinimunProperty, value); }
        }
        public static readonly DependencyProperty MinimunProperty =
            DependencyProperty.Register("Minimun", typeof(double), typeof(Meter), new PropertyMetadata(0.0));

        public double Maximun
        {
            get { return (double)GetValue(MaximunProperty); }
            set { SetValue(MaximunProperty, value); }
        }
        public static readonly DependencyProperty MaximunProperty =
            DependencyProperty.Register("Maximunmun", typeof(double), typeof(Meter), new PropertyMetadata(100.0));



        public int Interval
        {
            get { return (int)GetValue(IntervalProperty); }
            set { SetValue(IntervalProperty, value); }
        }
        public static readonly DependencyProperty IntervalProperty =
            DependencyProperty.Register("Interval", typeof(int), typeof(Meter), new PropertyMetadata(10));

        public double Value
        {
            get { return (double)GetValue(ValueProperty); }
            set { SetValue(ValueProperty, value); }
        }
        public static readonly DependencyProperty ValueProperty =
            DependencyProperty.Register("Value", typeof(double),
                typeof(Meter), new PropertyMetadata(0.0, new PropertyChangedCallback(OnValueChanged)));

        public string Unit
        {
            get { return (string)GetValue(UnitProperty); }
            set { SetValue(UnitProperty, value); }
        }
        public static readonly DependencyProperty UnitProperty =
            DependencyProperty.Register("Unit", typeof(string), typeof(Meter), new PropertyMetadata(""));


        public string Header
        {
            get { return (string)GetValue(HeaderProperty); }
            set { SetValue(HeaderProperty, value); }
        }
        public static readonly DependencyProperty HeaderProperty =
            DependencyProperty.Register("Header", typeof(string), typeof(Meter), new PropertyMetadata(""));


        private static void OnValueChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
          (d as Meter)?.UpdateValue();
        }

        private void UpdateValue()
        {
            if(Value<this.Minimun)
                Value=this.Minimun;
            if(Value>this.Maximun)
                Value=this.Maximun;
            double step = 270 / (this.Maximun - this.Minimun);
            double angle = (this.Value - this.Minimun) * step + 135;
            DoubleAnimation animation = new DoubleAnimation(angle,new TimeSpan(0,0,0,0,300));
            this.rtPointer.BeginAnimation(RotateTransform.AngleProperty, animation);
        }

        public Meter()
        {
            InitializeComponent();
            this.SizeChanged+=Meter_SizeChanged;    
        }

        private void Meter_SizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (Width > 0 && Height > 0 && Width != Height)
            {
                Width = Math.Min(Width, Height);
                Height = Math.Min(Width, Height);
            }

            this.back_border.Width = Math.Min(this.RenderSize.Width, this.RenderSize.Height);
            this.back_border.Height = Math.Min(this.RenderSize.Width, this.RenderSize.Height);
            this.back_border.CornerRadius = new CornerRadius(this.back_border.Width / 2);

            // 半径 
            double radius = this.back_border.Width / 2;
            if (radius <= 0)
                return;

            this.canvasPlate.Children.Clear();

            // 绘制圆弧
            string PathData = $"M4,{radius}A{radius - 4} {radius - 4} 0 1 1 {radius} {this.back_border.Height - 4}";
            this.PathBorder.Data = PathGeometry.Parse(PathData);

            // 计算每个刻度的角度
            double step = 270 / (this.Maximun - this.Minimun);

            // 计算实际需要绘制的刻度数量
            double totalRange = this.Maximun - this.Minimun;
            int totalIntervals = (int)(totalRange / Interval);

            // 限制最大刻度数量，避免过于密集
            if (totalIntervals > 50)
            {
                // 自动调整间隔，确保不超过50个主刻度
                int autoInterval = (int)Math.Ceiling(totalRange / 50);
                Interval = Math.Max(autoInterval, 1);
                totalIntervals = (int)(totalRange / Interval);
            }

            // 绘制刻度和标签
            for (int i = 0; i <= totalIntervals; i++)
            {
                double value = this.Minimun + i * Interval;
                double angle = (value - this.Minimun) * step - 45; // -45 是为了从135°开始

                // 转换为弧度
                double radian = angle * Math.PI / 180;

                int offset = 13; // 主刻度长度

                // 绘制刻度线
                Line lineScale = new Line();
                lineScale.X1 = radius - (radius - 5) * Math.Cos(radian);
                lineScale.Y1 = radius - (radius - 5) * Math.Sin(radian);
                lineScale.X2 = radius - (radius - offset) * Math.Cos(radian);
                lineScale.Y2 = radius - (radius - offset) * Math.Sin(radian);
                lineScale.Stroke = Brushes.White;
                lineScale.StrokeThickness = 1;
                this.canvasPlate.Children.Add(lineScale);

                // 绘制标签
                TextBlock textBlock = new TextBlock();
                textBlock.Text = value.ToString();
                textBlock.Width = 34;
                textBlock.TextAlignment = TextAlignment.Center;
                textBlock.FontSize = 10;
                textBlock.Foreground = Brushes.White;

                // 标签位置稍微向外一些
                double labelRadius = radius - 35;
                Canvas.SetLeft(textBlock, radius - 17 - labelRadius * Math.Cos(radian));
                Canvas.SetTop(textBlock, radius - 8 - labelRadius * Math.Sin(radian));
                this.canvasPlate.Children.Add(textBlock);

                // 可选：在主要刻度之间添加次要刻度
                if (i < totalIntervals && Interval >= 2)
                {
                    DrawSubIntervals(i, value, step, radius, totalRange);
                }
            }

            string pointerData = $"M{radius} {radius - 3} {this.back_border.Width * 0.95} {radius - 2} {radius} {radius + 3}";
            this.pointer.Data = PathGeometry.Parse(pointerData);
        }

        // 绘制次要刻度
        private void DrawSubIntervals(int currentIndex, double currentValue, double step, double radius, double totalRange)
        {
            int subIntervals = 4; // 每个主刻度间的次要刻度数量
            double subStep = Interval / (double)(subIntervals + 1);

            for (int j = 1; j <= subIntervals; j++)
            {
                double subValue = currentValue + j * subStep;
                if (subValue >= this.Maximun) break;

                double angle = (subValue - this.Minimun) * step - 45;
                double radian = angle * Math.PI / 180;

                int offset = 8; // 次要刻度长度

                Line subLine = new Line();
                subLine.X1 = radius - (radius - 5) * Math.Cos(radian);
                subLine.Y1 = radius - (radius - 5) * Math.Sin(radian);
                subLine.X2 = radius - (radius - offset) * Math.Cos(radian);
                subLine.Y2 = radius - (radius - offset) * Math.Sin(radian);
                subLine.Stroke = Brushes.White;
                subLine.StrokeThickness = 1;
                this.canvasPlate.Children.Add(subLine);
            }
        }
    }
}
