using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.Windows.Threading;
using 科腾方向盘和小车控制.Common;
using 科腾方向盘和小车控制.Models;

namespace 科腾方向盘和小车控制
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private SteeringWheelService _wheel;
        ObservableCollection<ControlLogRow> Logs = new();


        private readonly Dictionary<int, string> ButtonNames = new()
        {
            [0] = "雨刮快",
            [1] = "雾灯",
            [2] = "雨刮慢",
            [3] = "Y",
            [4] = "挡位后退",
            [5] = "挡位前进",
            [6] = "车门",
            [7] = "点火",
            [8] = "LS",
            [9] = "安全带",
            [10] = "挡位左",
            [13] = "手刹拉起",
            [15] = "双闪",
            [16] = "喇叭"
        };
        private readonly Dictionary<int, Border> ButtonBorders = new();
        Car _car = new Car("COM4");
        public MainWindow()
        {
            InitializeComponent();
            try
            {
                LogGrid.ItemsSource = Logs;
                this.Closing += MainWindow_Closing;
                _wheel = new SteeringWheelService();
                _wheel.Start();
                _car.Open();
                if (_car.IsOpen())
                {
                    _car.StartSendLoop();
                }
                // 初始化按钮UI
                foreach (var kv in ButtonNames)
                {
                    var border = new Border
                    {
                        BorderBrush = Brushes.Black,
                        BorderThickness = new Thickness(1),
                        Width = 80,
                        Height = 30,
                        Margin = new Thickness(5),
                        Child = new System.Windows.Controls.TextBlock
                        {
                            Text = kv.Value,
                            HorizontalAlignment = HorizontalAlignment.Center,
                            VerticalAlignment = VerticalAlignment.Center
                        },
                        Background = Brushes.LightGray
                    };
                    ButtonBorders[kv.Key] = border;
                    按钮面板.Children.Add(border);
                }

                _wheel.ButtonDown += i =>
                {
                    App.Current.Dispatcher.Invoke(() =>
                    {

                        if (ButtonBorders.TryGetValue(i, out var border))
                            border.Background = Brushes.LightGreen;
                    });
                };
                _wheel.ButtonUp += i =>
                {
                    App.Current.Dispatcher.Invoke(() =>
                    {
                        if (ButtonBorders.TryGetValue(i, out var border))
                            border.Background = Brushes.LightGray;
                    });
                };

                DispatcherTimer timer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(16)
                };
                timer.Tick +=  Timer_Tick;
                timer.Start();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }

        private void MainWindow_Closing(object? sender, System.ComponentModel.CancelEventArgs e)
        {
            _car.StopSendLoop();
        }

        private DateTime _lastSendTime = DateTime.MinValue;
        private sbyte _lastServo = 0;
        private byte _lastGear = 0;
        private DateTime _lastSend = DateTime.MinValue;

        public string GearText { get; private set; }

        private async void Timer_Tick(object sender, EventArgs e)
        {
            var state = _wheel.CurrentState;

            // 1. 更新UI
            方向盘仪表.Value = state.Angle;
            方向盘角度.Text = "方向盘角度:" + state.Angle.ToString("0.0") + "°";
            油门进度.Height = 150 * state.Throttle;
            刹车进度.Height = 150 * state.Brake;
            // POV显示
            方向帽状态.Text = state.POV ?? "未按";
            // 2. 每250ms发送一次串口
           if ((DateTime.Now - _lastSendTime).TotalMilliseconds < 220) return;
            _lastSendTime = DateTime.Now;

            // 3. 读取挡位按钮
            bool forwardBtn = state.Buttons[5]; // 挡位前进
            bool backwardBtn = state.Buttons[4]; // 挡位后退
            bool leftBtn= state.Buttons[10]; // 挡位左
            // 4. 发串口
            if (_car.IsOpen() || _car.Open())
            {
                try
                {
                    var servo = _car.MapSteeringToServo(state.Angle);
                    _car.UpdateGearByButton(forwardBtn, backwardBtn, leftBtn);
                    var gear = _car.DecideGearByte(
                                    state.Brake
                                 );
                 
                    当前挡位显示.Text = _car.CurrentGearText;

                    bool servoChanged = Math.Abs(servo - _lastServo) >= 1;
                    bool gearChanged = gear != _lastGear;
                    bool timeOk = (DateTime.Now - _lastSend).TotalMilliseconds >= 250;
                    if (state.Brake >= 0.5)
                    {
                        
                            await _car.SendBrakeAsync(0x01);
                       
              
                    }
                    // 只有“值得发”的时候才入队
                    if ((servoChanged || gearChanged) && timeOk)
                    {
                        _lastServo = servo;
                        _lastGear = gear;
                        _lastSend = DateTime.Now;
                        _car.EnqueueCarControl(
                            state: state,
                            carAddress: 0x01,
                             forwardBtn,
                             backwardBtn
                        );


                        // 日志也只记录“真实发出去的”
                        Logs.Add(new ControlLogRow
                        {
                            Time = DateTime.Now.ToString("HH:mm:ss:ff"),
                            Angle = state.Angle,
                            SteeringByte = unchecked((byte)servo),
                            Throttle = state.Throttle,
                            Brake = state.Brake,
                            Gear = gear.ToString(),
                            Forward = forwardBtn,
                            Backward = backwardBtn,
                            POV = 方向帽状态.Text,
                        });

                        if (Logs.Count > 30)
                            Logs.RemoveAt(0);
                    }
                }
                catch (Exception ex)
                {
                    Debug.WriteLine("串口发送异常: " + ex.Message);
                }
            }


        }




        //摄像头
        private void Camera()
        {

        }

    }
}