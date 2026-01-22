using SharpDX.DirectInput;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using 科腾方向盘和小车控制.Models;

namespace 科腾方向盘和小车控制.Common
{
    public class SteeringWheelService
    {
        private DirectInput _directInput;
        private Joystick _wheel;
        private bool[] _lastButtons;

        public SteeringState CurrentState { get; private set; } = new SteeringState();

        public event Action<int> ButtonDown;
        public event Action<int> ButtonUp;

        public bool IsConnected => _wheel != null;

        public void Start()
        {
            _directInput = new DirectInput();

            // 1️⃣ 枚举所有游戏控制器
            var device = _directInput
                .GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly)
                .FirstOrDefault(d => d.InstanceName.Contains("KETENG"));

            var devices = _directInput.GetDevices(DeviceClass.GameControl, DeviceEnumerationFlags.AttachedOnly);

            if (device == null)
                throw new Exception("未找到科腾方向盘");

            Debug.WriteLine($"连接设备: {device.InstanceName}");

            // 2️⃣ 初始化
            _wheel = new Joystick(_directInput, device.InstanceGuid);
            _wheel.Properties.BufferSize = 128;
            _wheel.Acquire();

            // 3️⃣ 启动采集线程
            Task.Run(ReadLoop);
        }

        private void ReadLoop()
        {
            while (true)
            {
                try
                {
                    _wheel.Poll();
                    var state = _wheel.GetCurrentState();
                    ParseState(state);
                }
                catch(Exception)
                {
                    try { _wheel.Acquire(); } catch { }
                }

                Thread.Sleep(5); // ~200Hz
            }
        }
        /*  
          第一个按钮：雨刮快
        第二个按钮：雾灯
        第三个按钮：雨刮慢
        第四个按钮：Y
        第五个按钮：挡位后退
        第六个按钮：挡位前进
         第七个按钮：车门
         第八个按钮：点火
         第九个按钮：LS
         第十个按钮：安全带
         第十四个按钮：手刹拉起
         第十六个按钮：双闪
         第十七个按钮：喇叭
             
         */
        private void ParseState(JoystickState s)
        {
            // ===== 方向盘角度 =====
            CurrentState.Angle = (s.X - 32767) / 32767.0 * 450.0;

            // ===== 踏板 =====
            int yRaw = s.Y; // 共享轴
            double yNormalized = yRaw / 65535.0;
            CurrentState.Throttle = 1.0 - yNormalized; // Y- 油门
            CurrentState.Brake = yNormalized;          // Y+ 刹车

            // ===== 按键 =====
            if (s.Buttons != null)
            {
                if (_lastButtons == null)
                    _lastButtons = new bool[s.Buttons.Length];

                CurrentState.Buttons = s.Buttons;

                for (int i = 0; i < s.Buttons.Length; i++)
                {
                    if (s.Buttons[i] && !_lastButtons[i])
                        ButtonDown?.Invoke(i);

                    if (!s.Buttons[i] && _lastButtons[i])
                        ButtonUp?.Invoke(i);

                    _lastButtons[i] = s.Buttons[i];
                }
            }

            // ===== POV =====
            if (s.PointOfViewControllers != null && s.PointOfViewControllers.Length > 0)
            {
                int pov = s.PointOfViewControllers[0]; // 只取第一个POV
                if (pov == -1)
                {
                    CurrentState.POV = "None";
                }
                else
                {
                    switch (pov)
                    {
                        case 0: CurrentState.POV = "远光灯"; break;   // 上
                        case 9000: CurrentState.POV = "右转灯"; break;
                        case 18000: CurrentState.POV = "近光灯"; break;
                        case 27000: CurrentState.POV = "左转灯"; break;
                        default: CurrentState.POV = "未知"; break;
                    }
                }
            }

        }



    }
}
