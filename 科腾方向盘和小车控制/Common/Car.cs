using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO.Ports;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Controls;
using 科腾方向盘和小车控制.Models;

namespace 科腾方向盘和小车控制.Common
{
    // 串口发送任务
    public class SerialSendTask
    {
        public byte[] Buffer { get; }

        public string Desc { get; }

        public SerialSendTask(byte[] buffer, string desc = "")
        {
            Buffer = buffer;
            Desc = desc;
        }
    }

    public class Car
    {
        private SerialPort sp;
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private DateTime _lastSendTime = DateTime.MinValue;

        private readonly ConcurrentQueue<SerialSendTask> _sendQueue = new();
        private CancellationTokenSource _cts;

        public Car(string portName)
        {
            sp = new SerialPort
            {
                PortName = portName,
                BaudRate = 115200,
                DataBits = 8,
                Parity = Parity.None,
                StopBits = StopBits.One,
                ReadTimeout = 2000,
                WriteTimeout = 2000
            };
            sp.DataReceived += Sp_DataReceived;
        }
        private void Sp_DataReceived(object sender, SerialDataReceivedEventArgs e)
        {
            try
            {
                int bytesToRead = sp.BytesToRead;
                if (bytesToRead > 0)
                {
                    byte[] buffer = new byte[bytesToRead];
                    sp.Read(buffer, 0, bytesToRead);

                    // 简单处理：假设每次收到都是一个完整回传帧
                    OnSerialAckReceived(buffer);
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("接收异常：" + ex.Message);
            }
        }
        public bool IsOpen() => sp?.IsOpen == true;

        public bool Open()
        {
            try
            {
                if (!sp.IsOpen) sp.Open();
                return sp.IsOpen;
            }
            catch { return false; }
        }

        public void Close()
        {
            if (sp.IsOpen) sp.Close();
        }

        #region 串口队列发送

        private bool _waitingAck = false;

        private readonly int AckTimeoutMs = 500; // ACK 超时
        private DateTime _waitingStartTime;
        string s = "";
        public void StartSendLoop()
        {
            _cts = new CancellationTokenSource();
            Task.Run(async () =>
            {
                while (!_cts.IsCancellationRequested)
                {
                    if (_sendQueue.TryPeek(out var task))
                    {
                        if (!_waitingAck)
                        {
                            try
                            {
                                await _sendLock.WaitAsync();
                                if (!sp.IsOpen) sp.Open();

                                sp.Write(task.Buffer, 0, task.Buffer.Length);
                                Debug.WriteLine("发送: " + BitConverter.ToString(task.Buffer) + "时间戳：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                                s = "发送: " + BitConverter.ToString(task.Buffer) + "时间戳：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                                _waitingAck = true;
                                _waitingStartTime = DateTime.Now; // 开始计时
                            }
                            catch (Exception ex)
                            {
                                Debug.WriteLine("发送异常: " + ex.Message);
                                _sendQueue.TryDequeue(out _); // 出队，跳过出错帧
                                _waitingAck = false;
                            }
                            finally
                            {
                                _sendLock.Release();
                            }
                        }
                        else
                        {
                            // 等待 ACK 超时处理
                            if ((DateTime.Now - _waitingStartTime).TotalMilliseconds > AckTimeoutMs)
                            {
                                Debug.WriteLine("ACK 超时，跳过当前帧: " + task.Desc);
                                _sendQueue.TryDequeue(out _);
                                _waitingAck = false;
                            }
                        }
                    }

                    await Task.Delay(5); // 避免 CPU 空转
                }
            });
        }

        // 收到回传 ACK 后调用
        public void OnSerialAckReceived(byte[] ackFrame)
        {
            if (_sendQueue.TryDequeue(out var task))
            {
                Debug.WriteLine("回传完成: " + task.Desc + "时间戳：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"));
                s = "回传完成: " + task.Desc + "时间戳：" + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff");
                _waitingAck = false;
            }
        }

        public string 返回信息()
        {
            if (string.IsNullOrEmpty(s))
                return "";

            return s;
        }


        // 刹车立即发送
        public async Task SendBrakeAsync(byte carAddress)
        {
            byte[] brakeFrame = BuildGearFrame(carAddress, 0x00);

            await _sendLock.WaitAsync();
            try
            {
                if (!sp.IsOpen) sp.Open();
                sp.Write(brakeFrame, 0, brakeFrame.Length);
                Debug.WriteLine("刹车帧: " + BitConverter.ToString(brakeFrame));
            }
            finally
            {
                _sendLock.Release();
            }
        }


        public void StopSendLoop()
        {
            Close();
            _cts?.Cancel();
        }

        #endregion

        #region 指令生成

        // 方向角度映射到舵机值
        public sbyte MapSteeringToServo(double angle)
        {
            angle = Math.Clamp(angle, -450, 450);
            return angle < 0
                ? (sbyte)(angle / 450.0 * 22) // 左转 22
                : (sbyte)(angle / 450.0 * 25); // 右转 25
        }
        private int _挡位 = 0;
        private bool _last前进;
        private bool _last后退;
        private bool _last减档;
        public int CurrentGear => _挡位;
        public string CurrentGearText => _挡位 switch
        {
            -1 => "R",
            0 => "N",
            1 => "1",
            2 => "2",
            3 => "3",
            4 => "4",
            5 => "5",
            _ => "?"
        };

        public void UpdateGearByButton(bool 前进, bool 后退, bool 挡位左)
        {
            // 后退优先级最高
            if (后退 && !_last后退)
            {
                _挡位 = -1; // 倒档
            }

            // 前进：上升沿
            if (前进 && !_last前进)
            {
                if (_挡位 < 5)
                    _挡位++;
            }
            // 前进：上升沿
            if (挡位左 && !_last减档)
            {
                _挡位 -= 1;
            }

            _last前进 = 前进;
            _last后退 = 后退;
            _last减档 = 挡位左;
        }

        /// <summary>
        /// 根据踏板 + 当前挡位，决定最终下发的挡位字节
        /// </summary>
        public byte DecideGearByte(double brake)
        {
            // 🚨 1️⃣ 刹车区（最高优先级）
            //if (brake >= 0.5)
            //{
            //    return 0x00; // 停车
            //}

            // 🚗 2️⃣ 油门区（允许动车）
            if (brake < 0.4)
            {
                return _挡位 switch
                {
                    -1 => 0x07, // 倒档
                    0 => 0x00, // 空挡（踩油门但在N，不走）
                    1 => 0x02, // 1档
                    2 => 0x03, // 2档
                    3 => 0x04, // 3档
                    4 => 0x05, // 4档
                    5 => 0x06, // 5档
                    _ => 0x00
                };
            }

            // 🅿️ 3️⃣ 松踏板 → 停止
            return 0x00;
        }

        //

        // 舵机帧
        private byte[] BuildSteeringFrame(byte carAddr, sbyte servo)
        {
            return new byte[]
            {
                0xAA,0x00,carAddr,0x55,0x00,carAddr,
                0x65,0x02,0x00,0x02,0x02,0x11, 0x8A
               ,unchecked((byte)servo),0x88,0x88
            };
        }

        // 挡位帧
        private byte[] BuildGearFrame(byte carAddr, byte gear)
        {
            byte[] buffer = new byte[16];
            buffer[0] = 0xAA;
            buffer[1] = 0x00;
            buffer[2] = carAddr;
            buffer[3] = 0x55;
            buffer[4] = 0x00;
            buffer[5] = carAddr;
            buffer[6] = 0x62;
            buffer[7] = gear;
            for (int i = 8; i < 16; i++) buffer[i] = 0x88;
            return buffer;
        }


        #endregion

        #region 控制接口

        /// <summary>
        /// 将方向和挡位加入发送队列
        /// </summary>
        public void EnqueueCarControl(SteeringState state, byte carAddress, bool 前进, bool 后退)
        {
            sbyte servo = MapSteeringToServo(state.Angle);

            byte gear = DecideGearByte(state.Brake);



            // 1️⃣ 先方向
            _sendQueue.Enqueue(new SerialSendTask(BuildSteeringFrame(carAddress, servo), "方向"));

            // 2️⃣ 再挡位
            _sendQueue.Enqueue(new SerialSendTask(BuildGearFrame(carAddress, gear), "挡位"));
        }

        #endregion
    }
}
