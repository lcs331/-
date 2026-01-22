using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace 科腾方向盘和小车控制.Models
{
    public class ControlLogRow
    {
        public string Time { get; set; }
        public double Angle { get; set; }
        public byte SteeringByte { get; set; }
        public double Throttle { get; set; }
        public double Brake { get; set; }
        public string Gear { get; set; }
        public bool Forward { get; set; }
        public bool Backward { get; set; }
        public string POV { get; set; }
        public string Hex { get; set; }
    }

}
