using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace 科腾方向盘和小车控制.Models
{
    public class SteeringState
    {
        public double Angle;        // -450 ~ +450
        public double Throttle;     // 0 ~ 1
        public double Brake;        // 0 ~ 1
        public bool[] Buttons;      // 按钮状态
        public string POV; // 当前方向帽状态
    }
}
