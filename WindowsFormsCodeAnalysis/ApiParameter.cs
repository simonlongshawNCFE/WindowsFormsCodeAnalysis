using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WindowsFormsCodeAnalysis
{
    public class ApiParameter
    {
        public string Name { get; set; }
        public string Type { get; set; }
        public bool IsOptional { get; set; }
        public string Source { get; set; } // [FromQuery], [FromBody], etc.
    }
}
